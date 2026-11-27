#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchRules
{
    private readonly Dictionary<string, StatSetup> _stats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DeckSetup> _decks = new(StringComparer.Ordinal);
    private readonly HandLimitSetup? _handLimit;

    public MatchRules(MatchSetup setup)
    {
        foreach (var stat in setup.Stats ?? Array.Empty<StatSetup>())
        {
            if (stat is null || string.IsNullOrWhiteSpace(stat.Id) || string.IsNullOrWhiteSpace(stat.Name) ||
                stat.Minimum > stat.Initial || stat.Initial > stat.Maximum)
                throw new ArgumentException("Each stat needs an ID, a name and an initial value within its bounds.");

            _stats.Add(stat.Id, stat);
        }

        foreach (var deck in setup.Decks ?? Array.Empty<DeckSetup>())
        {
            if (deck is null || string.IsNullOrWhiteSpace(deck.Id) || deck.Cards is null)
                throw new ArgumentException("Each deck needs an ID and a list of card IDs.");

            _decks.Add(deck.Id, deck);
        }

        if (setup.HandLimit is { } limit)
        {
            RequireStat(limit.Stat);
            if (limit.Bands is null || limit.Bands.Any(band => band is null || band.Capacity < 0) ||
                limit.Bands.Select(band => band.Minimum).Distinct().Count() != limit.Bands.Count)
                throw new ArgumentException("Hand limits need unique thresholds and nonnegative capacities.");

            _handLimit = limit with { Bands = limit.Bands.OrderByDescending(band => band.Minimum).ToArray() };
        }
    }

    public IEnumerable<DeckSetup> Decks => _decks.Values;
    public static bool IsLossResource(string value) => value is "item" or "companion" or "item_or_companion";
    public string StatName(string id) => _stats[id].Name;

    public PlayerContestSetup? FreezePlayerContest(PlayerContestSetup? contest)
    {
        if (contest is null)
            return null;

        RequireStat(contest.Stat);
        return contest with
        {
            OnSuccess = FreezeEffects(contest.OnSuccess),
            OnFailure = FreezeEffects(contest.OnFailure),
            OnTie = FreezeEffects(contest.OnTie)
        };
    }

    public IReadOnlyDictionary<string, int> GetInitialStats(IReadOnlyDictionary<string, int>? overrides)
    {
        var stats = _stats.ToDictionary(pair => pair.Key, pair => pair.Value.Initial, StringComparer.Ordinal);
        foreach (var (id, value) in overrides ?? new Dictionary<string, int>())
        {
            var stat = RequireStat(id);
            if (value < stat.Minimum || value > stat.Maximum)
                throw new ArgumentException($"Initial value for '{id}' is outside its bounds.");

            stats[id] = value;
        }
        return new ReadOnlyDictionary<string, int>(stats);
    }

    public IReadOnlyDictionary<string, int> ChangeStat(
        IReadOnlyDictionary<string, int> current, IReadOnlyDictionary<string, int> initial, ChangeStatEffect effect)
    {
        var stat = _stats[effect.Stat];
        var minimum = stat.UseInitialAsMinimum ? initial[effect.Stat] : stat.Minimum;
        var next = new Dictionary<string, int>(current, StringComparer.Ordinal)
        {
            [effect.Stat] = (int)Math.Clamp((long)current[effect.Stat] + effect.Amount, minimum, stat.Maximum)
        };
        return new ReadOnlyDictionary<string, int>(next);
    }

    public IReadOnlyDictionary<string, int>? Trade(
        IReadOnlyDictionary<string, int> current, IReadOnlyDictionary<string, int> initial, TradeEffect effect)
    {
        var give = _stats[effect.Give];
        var receive = _stats[effect.Receive];
        var minimum = give.UseInitialAsMinimum ? initial[effect.Give] : give.Minimum;
        var remaining = (long)current[effect.Give] - effect.GiveAmount;
        var received = (long)current[effect.Receive] + effect.ReceiveAmount;
        var maximum = effect.LimitReceiveToInitial ? initial[effect.Receive] : receive.Maximum;
        if (remaining < minimum || received > maximum)
            return null;

        return new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(current, StringComparer.Ordinal)
        {
            [effect.Give] = (int)remaining,
            [effect.Receive] = (int)received
        });
    }

    public int? HandCapacity(IReadOnlyDictionary<string, int> stats)
    {
        if (_handLimit is not { } limit)
            return null;

        return limit.Bands.FirstOrDefault(band => stats[limit.Stat] >= band.Minimum)?.Capacity ?? 0;
    }

    public IReadOnlyList<StatRequirement> FreezeRequirements(IReadOnlyList<StatRequirement>? requirements)
    {
        var copy = requirements?.ToArray() ?? Array.Empty<StatRequirement>();
        foreach (var requirement in copy)
        {
            if (requirement is null)
                throw new ArgumentException("A stat requirement cannot be empty.");

            RequireStat(requirement.Stat);
        }

        return Array.AsReadOnly(copy);
    }

    public IReadOnlyList<MatchEffect> FreezeEffects(IReadOnlyList<MatchEffect>? effects) =>
        Array.AsReadOnly(effects?.Select(FreezeEffect).ToArray() ?? Array.Empty<MatchEffect>());

    private MatchEffect FreezeEffect(MatchEffect effect)
    {
        switch (effect)
        {
            case ChangeStatEffect change:
                RequireStat(change.Stat);
                return change;
            case DrawHandEffect draw:
                ValidateDraw(draw.Deck, draw.Count, isPrivate: true);
                return draw;
            case ChallengeEffect challenge:
                RequireStat(challenge.Stat);
                if (challenge.RollCount is < 1 or > 20)
                    throw new ArgumentException("A challenge must have between one and twenty rolls.");
                return challenge with
                {
                    OnSuccess = FreezeEffects(challenge.OnSuccess),
                    OnFailure = FreezeEffects(challenge.OnFailure),
                    OnTie = FreezeEffects(challenge.OnTie)
                };
            case ChooseEffect choice:
                if (string.IsNullOrWhiteSpace(choice.Prompt) || choice.Options is not { Count: > 0 } ||
                    (choice.Repeat && !choice.Optional) ||
                    choice.Options.Any(option => option is null || string.IsNullOrWhiteSpace(option.Label) || option.Effects is null))
                    throw new ArgumentException("A choice needs a prompt and labeled options with effects.");

                return choice with
                {
                    Options = Array.AsReadOnly(choice.Options.Select(option => option with
                    {
                        Effects = FreezeEffects(option.Effects),
                        Requirements = FreezeRequirements(option.Requirements)
                    }).ToArray())
                };
            case TradeEffect trade:
                RequireStat(trade.Give);
                RequireStat(trade.Receive);
                if (trade.Give == trade.Receive || trade.GiveAmount <= 0 || trade.ReceiveAmount <= 0)
                    throw new ArgumentException("A trade needs two distinct stats and positive quantities.");

                return trade with { OnUnavailable = FreezeEffects(trade.OnUnavailable) };
            case RollTableEffect table:
                if (table.Count is < 1 or > 100 || table.Sides is < 2 or > 1000 ||
                    table.Ranges is not { Count: > 0 } ||
                    table.Ranges.Any(range => range is null ||
                        (table.AdjustmentStat is null && (range.Minimum < table.Count || range.Maximum > table.Count * table.Sides)) ||
                        range.Minimum > range.Maximum || range.Effects is null))
                    throw new ArgumentException("A roll table needs valid dice and reachable ranges.");

                if (table.AdjustmentStat is { } adjustmentStat)
                    RequireStat(adjustmentStat);
                var ranges = table.Ranges.OrderBy(range => range.Minimum).ToArray();
                for (var index = 1; index < ranges.Length; index++)
                {
                    if (ranges[index - 1].Maximum >= ranges[index].Minimum)
                        throw new ArgumentException("Roll table ranges must not overlap.");
                }
                return table with
                {
                    Ranges = Array.AsReadOnly(ranges.Select(range => range with
                        { Effects = FreezeEffects(range.Effects) }).ToArray())
                };
            case ConditionalEffect condition:
                if (condition.OnMatch is null || condition.Requirements is null ||
                    (condition.Requirements.Count == 0 && condition.Alignments is not { Count: > 0 }) ||
                    condition.Alignments?.Any(alignment => alignment is not ("good" or "neutral" or "evil")) == true)
                    throw new ArgumentException("A conditional effect needs requirements and a matching branch.");

                return condition with
                {
                    Requirements = FreezeRequirements(condition.Requirements),
                    OnMatch = FreezeEffects(condition.OnMatch),
                    Otherwise = FreezeEffects(condition.Otherwise),
                    Alignments = Array.AsReadOnly(condition.Alignments?.ToArray() ?? Array.Empty<string>())
                };
            case WinMatchEffect:
                return effect;
            case SkipTurnsEffect skip when skip.Turns is > 0 and <= 100 && skip.Target is "self" or "all" or "ring":
                return skip;
            case TaxEffect tax when tax.Gold > 0 && tax.Health > 0 && (tax.Alignment is null) != (tax.Area is null):
                RequireStat("gold");
                RequireStat("health");
                return tax;
            case HealEffect { Amount: > 0 }:
            case TakeSourceHealthEffect { Amount: > 0 }:
                RequireStat("health");
                return effect;
            case RecruitSourceEffect recruit when recruit.HealthCost > 0:
                RequireStat("health");
                return recruit;
            case OfferSpellEffect offer:
                ValidateDraw(offer.Deck, 1, isPrivate: true);
                return offer;
            case PetrifyEffect petrify when petrify.Turns is > 0 and <= 100:
                RequireStat("gold");
                ValidateDraw(petrify.Deck, 1, isPrivate: false);
                return petrify;
            case FortuneNatureEffect or SwampEffect or IgnoreFieldEffect:
                return effect;
            case InventoryLossEffect loss when IsLossResource(loss.Resource):
                return loss;
            case CancelInventoryLossEffect:
                return effect;
            case CliffEffect:
                RequireStat("health");
                return effect;
            case RavineEffect:
                RequireStat("power");
                RequireStat("health");
                return effect;
            case BridgeTrapEffect trap when trap.Destinations is { Count: 6 }:
                RequireStat(trap.Stat);
                return trap with { Destinations = Array.AsReadOnly(trap.Destinations.ToArray()) };
            case ExtraMoveEffect { Count: > 0 and <= 100 }:
            case RelocateEffect { Destination.Length: > 0 }:
                return effect;
            case SellEquipmentEffect { Gold: > 0 }:
                RequireStat("gold");
                return effect;
            case ShopEffect shop when shop.Price >= 0 && _decks.TryGetValue(shop.Deck, out var stock) &&
                stock.ReturnDiscarded && !stock.IsPrivate && stock.Cards.Contains(shop.Card):
                RequireStat("gold");
                return shop;
            default:
                throw new ArgumentException("The match contains an unsupported effect.");
        }
    }

    public void ValidateDraw(string id, int count, bool isPrivate)
    {
        if (string.IsNullOrWhiteSpace(id) || !_decks.TryGetValue(id, out var deck) ||
            deck.IsPrivate != isPrivate || count < 0)
            throw new ArgumentException($"Invalid deck reference or draw count for '{id}'.");
    }

    private StatSetup RequireStat(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !_stats.TryGetValue(id, out var stat))
            throw new ArgumentException($"Unknown stat '{id}'.");

        return stat;
    }
}
