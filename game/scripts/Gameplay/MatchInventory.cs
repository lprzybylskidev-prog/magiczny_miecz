#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchInventory(MatchPlayers _participants, IReadOnlyDictionary<string, CardSetup> _cards,
    IReadOnlyDictionary<string, MatchDeck> _decks, IReadOnlyList<LocalPlayer> _playerDefinitions, MatchCardInstances instances)
{
    public bool LossPending { get; private set; }
    private bool _inventoryLossCancelled;

    public InventoryState Capture() => new(LossPending, _inventoryLossCancelled);

    public void Restore(InventoryState state)
    {
        LossPending = state.LossPending;
        _inventoryLossCancelled = state.LossCancelled;
    }

    public EffectStep Execute(EffectFrame frame, EffectSequence effects, int active, string space,
        string lossOrigin, FieldEncounters encounters)
    {
        var target = frame.Target;
        switch (frame.Effect)
        {
            case TradeEffect trade:
                if (_participants.TradeStats(active, trade) is not { } stats)
                    effects.Push(trade.OnUnavailable!, target);
                else if (trade.Repeat)
                {
                    effects.Offer(new ChooseEffect(
                        new[] { EffectSequence.Option(new ExecuteTradeEffect(trade), "exchange") },
                        Optional: !trade.RequireFirstExchange, Kind: DecisionKind.StatExchange), target);
                    return EffectStep.Suspend;
                }
                else
                    _participants.SetStats(active, stats);
                break;
            case ExecuteTradeEffect purchase:
                _participants.SetStats(active, _participants.TradeStats(active, purchase.Trade)!);
                effects.Push(purchase.Trade with { RequireFirstExchange = false }, target);
                break;
            case ShopEffect shop:
                if (_participants.PaidStats(active, _participants.States[active].Stats, "gold", shop.Price) is { } paid &&
                    _decks[shop.Deck].Take(shop.Card))
                {
                    using var transaction = _participants.BeginTransaction();
                    _participants.SetStats(active, paid);
                    _participants.Collect(active, _cards[shop.Card], shop.Deck);
                }
                break;
            case InventoryTradeEffect sale:
                var saleOptions = TradeOptions(active, sale).Select(card =>
                    EffectSequence.Option(new ExchangeInventoryEffect(card.Index, sale), target:
                        new DecisionTarget(Card: _participants.States[active].Inventory[card.Index].Id, Player: active, Slot: card.Index))).ToArray();
                if (saleOptions.Length > 0)
                {
                    effects.Offer(new ChooseEffect(saleOptions, Optional: sale.Optional, Kind: DecisionKind.InventoryExchange), target);
                    return EffectStep.Suspend;
                }
                break;
            case ExchangeInventoryEffect item:
                ApplyInventoryTrade(active, item.Index, item.Sale);
                if (item.Sale.Repeat)
                    effects.Push(item.Sale with { Optional = true }, target);
                break;
            case MoveInventoryEffect move:
                MoveInventory(active, space, encounters, move);
                break;
            case DropStatEffect drop:
                var amount = _participants.States[active].Stats[drop.Stat];
                _participants.ChangeStat(active, drop.Stat, -amount);
                for (var unit = 0; unit < amount; unit++)
                    encounters.Drop(space, instances.Draw(null, _cards[drop.Card]));
                break;
            case InventoryLossEffect { Resource: "selected" }:
                if (target.Card is null)
                    throw new InvalidOperationException("Selected card loss requires an inventory iteration.");
                for (var slot = 0; slot < _participants.States[active].Inventory.Count; slot++)
                    if (ReferenceEquals(_participants.States[active].Inventory[slot], target.Card))
                    {
                        var resource = _cards[target.Card.Id].IsCompanion ? "companion" : "item";
                        StartInventoryLoss(effects, target, active, lossOrigin, new InventoryLossEffect(resource), slot);
                        break;
                    }
                break;
            case InventoryLossEffect loss:
                StartInventoryLoss(effects, target, active, lossOrigin, loss);
                break;
            case ContinueInventoryLossEffect nextLoss:
                if (ContinueInventoryLoss(effects, target, active, nextLoss))
                    return EffectStep.Suspend;
                break;
            case CancelInventoryLossEffect:
                if (!LossPending)
                    throw new InvalidOperationException("There is no pending inventory loss to cancel.");
                _inventoryLossCancelled = true;
                break;
            case LeaveInventoryEffect leave:
                DiscardInventory(_participants.RemoveInventory(leave.Player, leave.Index));
                break;
        }
        return EffectStep.Continue;
    }

    public IEnumerable<InventoryTradeEffect> AvailableTrades(int active, bool includeEquipment)
    {
        var trades = _playerDefinitions[active].InventoryTrades!;
        return (includeEquipment ? trades.Concat(
            _participants.States[active].Inventory.SelectMany(card => _cards[card.Id].InventoryTrades!)) : trades)
            .Distinct().Where(trade => TradeOptions(active, trade).Any());
    }

    public bool CanApplySequence(int player, IReadOnlyList<MatchEffect> sequence, bool preventHealthLoss,
        Func<EffectPredicate, IReadOnlyDictionary<string, int>, bool> matches)
    {
        var stats = _participants.States[player].Stats;
        var purchases = new Dictionary<(string Deck, string Card), int>();
        var predictable = true;
        return Visit(sequence);

        bool Visit(IReadOnlyList<MatchEffect> children)
        {
            foreach (var effect in children)
            {
                switch (effect)
                {
                    case GroupEffect { Scope: "once" } group:
                        if (!Visit(group.Effects))
                            return false;
                        break;
                    case ConditionalEffect condition:
                        if (InventoryMayHaveChanged(condition.Predicate))
                        {
                            predictable = false;
                            break;
                        }
                        if (!Visit(matches(condition.Predicate, stats) ? condition.OnMatch : condition.Otherwise!))
                            return false;
                        break;
                    case ConditionSetEffect conditions:
                        if (conditions.Tests.Any(InventoryMayHaveChanged))
                        {
                            predictable = false;
                            break;
                        }
                        if ((conditions.Any ? conditions.Tests.Any(Matches) : conditions.Tests.All(Matches)) &&
                            !Visit(conditions.Effects))
                            return false;
                        break;
                    case ChangeStatEffect { OtherPlayer: false } change:
                        if (!preventHealthLoss || change is not { Stat: "health", Amount: < 0 })
                            stats = _participants.ChangedStats(player, stats, change.Stat, change.Amount);
                        break;
                    case HealEffect heal:
                        var missing = (long)_participants.InitialStats(player)["health"] - stats["health"];
                        stats = _participants.ChangedStats(player, stats, "health", Math.Clamp(missing, 0, heal.Amount));
                        break;
                    case TradeEffect { Repeat: false, OnUnavailable.Count: 0 } trade:
                        if (_participants.TradeStats(player, stats, trade) is not { } traded)
                            return false;
                        stats = traded;
                        break;
                    case TradeEffect { Repeat: true, RequireFirstExchange: true, OnUnavailable.Count: 0 } repeat:
                        if (_participants.TradeStats(player, stats, repeat) is null)
                            return false;
                        predictable = false;
                        break;
                    case InventoryTradeEffect { Optional: false } sale:
                        if (!_participants.EligibleCards(player, sale.Resource)
                            .Any(card => InventoryTradeStats(player, card.Index, sale, stats) is not null))
                            return false;
                        predictable = false;
                        break;
                    case ShopEffect shop:
                        var key = (shop.Deck, shop.Card);
                        var purchased = purchases.GetValueOrDefault(key);
                        if (_participants.PaidStats(player, stats, "gold", shop.Price) is not { } paid ||
                            _decks[shop.Deck].AvailableCount(shop.Card) <= purchased)
                            return false;
                        stats = paid;
                        foreach (var (stat, bonus) in _cards[shop.Card].OwnedBonuses!)
                            stats = _participants.ChangedStats(player, stats, stat, bonus);
                        purchases[key] = purchased + 1;
                        break;
                    default:
                        // Decisions, random outcomes and other state changes are evaluated when they resolve.
                        predictable = false;
                        break;
                }
                if (!predictable)
                    return true;
            }
            return true;
        }

        bool InventoryMayHaveChanged(EffectPredicate condition) =>
            purchases.Count > 0 && (condition.MinimumInventory > 0 ||
                condition.CardResource is { Resource: "companion" or "item" });
        bool Matches(EffectPredicate condition) => matches(condition, stats);
    }

    public IEnumerable<CardOption> TradeOptions(int player, InventoryTradeEffect trade) =>
        _participants.EligibleCards(player, trade.Resource).Where(card => InventoryTradeStats(player, card.Index, trade) is not null);

    private IReadOnlyDictionary<string, int>? InventoryTradeStats(int player, int index, InventoryTradeEffect trade,
        IReadOnlyDictionary<string, int>? current = null)
    {
        var state = _participants.States[player];
        var stats = current ?? state.Stats;
        foreach (var (stat, bonus) in _cards[state.Inventory[index].Id].OwnedBonuses!)
            stats = _participants.ChangedStats(player, stats, stat, -(long)bonus);
        var received = _participants.ChangedStats(player, stats, trade.Stat, trade.Amount);
        return (long)received[trade.Stat] - stats[trade.Stat] == trade.Amount ? received : null;
    }

    public void ApplyInventoryTrade(int active, int index, InventoryTradeEffect trade)
    {
        var stats = InventoryTradeStats(active, index, trade) ?? throw new InvalidOperationException("The inventory reward is unavailable.");
        using var transaction = _participants.BeginTransaction();
        DiscardInventory(_participants.RemoveInventory(active, index));
        _participants.SetStats(active, stats);
    }

    public IEnumerable<CardOption> RecoveryOptions(int active, string space) =>
        _playerDefinitions[active].EquipmentRecovery is { } rules
            ? rules.Select((rule, index) => (rule, index)).Where(entry => entry.rule.Field == space &&
                _participants.States[active].Inventory.All(item => item.Id != entry.rule.Card) &&
                SourceDeck(_cards[entry.rule.Card])!.HasAvailable(entry.rule.Card))
                .Select(entry => new CardOption(entry.index, entry.rule.Card))
            : Enumerable.Empty<CardOption>();

    public void Recover(int active, int index)
    {
        var card = _cards[_playerDefinitions[active].EquipmentRecovery![index].Card];
        var deck = SourceDeck(card)!;
        deck.Take(card.Id);
        _participants.Collect(active, card, deck.Id);
    }

    public bool CanGive(int player, CardSetup card) => (card.Collect || card.IsCompanion) &&
        (!card.IsCompanion || !_participants.Restricted(player, "own_companions"));

    public void Give(int player, CardSetup card, MatchDeck deck) => _participants.Collect(player, card, deck.Id);

    public bool Remove(int player, long instance)
    {
        var cards = _participants.States[player].Inventory;
        var index = Enumerable.Range(0, cards.Count).FirstOrDefault(slot => cards[slot].Instance == instance, -1);
        if (index < 0)
            return false;
        DiscardInventory(_participants.RemoveInventory(player, index));
        return true;
    }

    private MatchDeck? SourceDeck(CardSetup card) => MatchDeck.SourceOf(_decks.Values, card);
    private MatchDeck? SourceDeck(CardView item) => item.SourceDeck is { } id ? _decks[id] : SourceDeck(_cards[item.Id]);
    private void DiscardInventory(CardView item) => SourceDeck(item)?.Discard(_cards[item.Id]);

    private void MoveInventory(int active, string space, FieldEncounters encounters, MoveInventoryEffect move)
    {
        using var transaction = _participants.BeginTransaction();
        for (var slot = _participants.States[active].Inventory.Count - 1; slot >= 0; slot--)
        {
            if (_cards[_participants.States[active].Inventory[slot].Id].IsCompanion != (move.Resource == "companion"))
                continue;
            var card = _participants.RemoveInventory(active, slot);
            if (move.Drop)
                encounters.Drop(space, new DrawnCard(card.Instance!.Value, SourceDeck(card), _cards[card.Id]));
            else
                DiscardInventory(card);
        }
    }

    private IEnumerable<CardOption> LossCandidates(int active, InventoryLossEffect loss) => _participants.States[active].Inventory
        .Select((card, index) => new CardOption(index, card.Id))
        .Where(option => loss.Resource == "item_or_companion" ||
            _cards[_participants.States[active].Inventory[option.Index].Id].IsCompanion == (loss.Resource == "companion"));

    public bool CanLoseInventory(int player, InventoryLossEffect loss, CardView? selected) =>
        loss.Resource == "selected"
            ? selected is not null && _participants.States[player].Inventory.Any(card => ReferenceEquals(card, selected))
            : LossCandidates(player, loss).Any();

    private void StartInventoryLoss(EffectSequence effects, EffectTarget target, int active, string lossOrigin, InventoryLossEffect loss, int? selected = null)
    {
        if (LossPending)
            throw new InvalidOperationException("An inventory loss reaction cannot start another inventory loss.");
        if (!LossCandidates(active, loss).Any())
            return;
        var ownedRules = _participants.States[active].Inventory.SelectMany(card => _cards[card.Id].CardLossRules!);
        var rules = ownedRules.Concat(_playerDefinitions[active].CardLossRules!)
            .Where(rule => (rule.Fields.Count == 0 || rule.Fields.Contains(lossOrigin)) &&
                _participants.States[active].Inventory.Count >= rule.MinimumInventory &&
                (rule.LossResource is null || rule.LossResource == loss.Resource)).ToArray();
        LossPending = true;
        _inventoryLossCancelled = false;
        var selectedCard = selected is int index ? _participants.States[active].Inventory[index] : null;
        effects.Push(new[] { new ContinueInventoryLossEffect(loss, rules, 0, selectedCard) }, target);
    }

    private bool ContinueInventoryLoss(EffectSequence effects, EffectTarget target, int active, ContinueInventoryLossEffect next)
    {
        if (!_inventoryLossCancelled && next.NextRule < next.Rules.Count)
        {
            effects.Push(new[] { next with { NextRule = next.NextRule + 1 } }, target);
            effects.Push(next.Rules[next.NextRule].Effects, target);
            return false;
        }
        LossPending = false;
        if (_inventoryLossCancelled)
            return false;
        if (next.Selected is { } selected)
        {
            var inventory = _participants.States[active].Inventory;
            for (var index = 0; index < inventory.Count; index++)
                if (ReferenceEquals(inventory[index], selected))
                {
                    DiscardInventory(_participants.RemoveInventory(active, index));
                    break;
                }
            return false;
        }
        var candidates = LossCandidates(active, next.Loss)
            .Select(card => EffectSequence.Option(new LeaveInventoryEffect(active, card.Index), target:
                new DecisionTarget(Card: card.CardId, Player: active, Slot: card.Index))).ToArray();
        if (candidates.Length == 0)
            return false;
        effects.Offer(new ChooseEffect(candidates, Kind: DecisionKind.InventoryLoss), target);
        return true;
    }
}
