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

    public IEnumerable<StatSetup> Statistics => _stats.Values;
    public IEnumerable<DeckSetup> Decks => _decks.Values;
    public string StatName(string id) => _stats[id].Name;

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
        IReadOnlyDictionary<string, int> current, IReadOnlyDictionary<string, int> initial, string id, long amount)
    {
        var stat = _stats[id];
        var minimum = stat.UseInitialAsMinimum ? initial[id] : stat.Minimum;
        var next = new Dictionary<string, int>(current, StringComparer.Ordinal)
        {
            [id] = (int)Math.Clamp(current[id] + amount, minimum, stat.Maximum)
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

    public bool ContainsStat(string id) => _stats.ContainsKey(id);

    public bool ValidStats(IReadOnlyDictionary<string, int> stats, IReadOnlyDictionary<string, int> initial) =>
        stats.Count == _stats.Count && stats.All(pair => _stats.TryGetValue(pair.Key, out var definition) &&
            pair.Value >= (definition.UseInitialAsMinimum ? initial[pair.Key] : definition.Minimum) &&
            pair.Value <= definition.Maximum);

    public bool TryGetDeck(string id, out DeckSetup deck) => _decks.TryGetValue(id, out deck!);

    public void ValidateDraw(string id, int count, bool isPrivate)
    {
        if (string.IsNullOrWhiteSpace(id) || !_decks.TryGetValue(id, out var deck) ||
            deck.IsPrivate != isPrivate || count < 0)
            throw new ArgumentException($"Invalid deck reference or draw count for '{id}'.");
    }

    public StatSetup RequireStat(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !_stats.TryGetValue(id, out var stat))
            throw new ArgumentException($"Unknown stat '{id}'.");

        return stat;
    }
}
