#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchPlayers
{
    private readonly PlayerState[] _players;
    private readonly IReadOnlyDictionary<string, int>[] _initialStats;
    private readonly IReadOnlyDictionary<string, CardSetup> _cards;
    private readonly MatchRules _rules;
    private readonly IReadOnlyDictionary<string, TimedStatusEffect> _knownStatuses;
    private readonly MatchEvents? _events;
    private readonly Dictionary<string, TimedStatusEffect>[] _statuses;
    private readonly HashSet<(int Player, string Marker)> _activatedThisTurn = new();
    private readonly MatchCardInstances _instances;

    public MatchPlayers(IReadOnlyList<LocalPlayer> players, IReadOnlyDictionary<string, int>[] initialStats,
        IReadOnlyDictionary<string, CardSetup> cards, MatchRules rules, MatchCardInstances instances, IReadOnlyDictionary<string, TimedStatusEffect> knownStatuses, MatchEvents? events = null)
    {
        _initialStats = initialStats;
        _cards = cards;
        _rules = rules;
        _instances = instances;
        _knownStatuses = knownStatuses;
        _statuses = players.Select(_ => new Dictionary<string, TimedStatusEffect>()).ToArray();
        _players = players.Select((player, index) =>
            new PlayerState(player.Name, player.StartSpace, 0, _initialStats[index],
                Array.AsReadOnly(player.InitialCards!.Select(id => InventoryCard(_cards[id])).ToArray()),
                player.Alignment)).ToArray();
        for (var player = 0; player < _players.Length; player++)
            foreach (var card in _players[player].Inventory)
                ApplyOwnedBonuses(player, _cards[card.Id], 1);
        States = Array.AsReadOnly(_players);
        _events = events;
    }

    public ParticipantState Capture() => new(_players.ToArray(),
        _statuses.Select(statuses => statuses.Values.ToArray()).ToArray(),
        _activatedThisTurn.Select(activation => new StatusActivation(activation.Player, activation.Marker)).ToArray());

    public void Restore(ParticipantState state, IReadOnlyDictionary<string, BoardSpace> fields)
    {
        if (state.Players.Length != _players.Length || state.Statuses.Length != _players.Length)
            throw new ArgumentException("The saved participant count is invalid.");
        for (var index = 0; index < _players.Length; index++)
        {
            var saved = state.Players[index];
            if (saved.Name != _players[index].Name || !fields.ContainsKey(saved.SpaceId) ||
                !_rules.ValidStats(saved.Stats, _initialStats[index]) || saved.Progress < 0 ||
                saved.Alignment is not (null or "good" or "neutral" or "evil"))
                throw new ArgumentException("The saved participant is invalid.");
            var stats = new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(
                new Dictionary<string, int>(saved.Stats, StringComparer.Ordinal));
            _players[index] = saved with { Stats = stats, Inventory = Array.AsReadOnly(saved.Inventory.ToArray()) };

            _statuses[index].Clear();
            foreach (var status in state.Statuses[index])
            {
                if (!_cards.ContainsKey(status.Marker) || status.Turns < 1)
                    throw new ArgumentException("The saved status is invalid.");
                _statuses[index].Add(status.Marker, status);
            }
        }
        _activatedThisTurn.Clear();
        foreach (var activation in state.Activated)
        {
            if (!_statuses[activation.Player].ContainsKey(activation.Marker))
                throw new ArgumentException("The saved status activation is invalid.");
            _activatedThisTurn.Add((activation.Player, activation.Marker));
        }
    }

    public MatchEvents.TransactionScope? BeginTransaction() => _events?.BeginTransaction();

    public IReadOnlyList<PlayerState> States { get; }
    public IReadOnlyDictionary<string, int> InitialStats(int player) => _initialStats[player];

    public void Place(int player, string space, IReadOnlyList<string>? path = null)
    {
        var previous = _players[player].SpaceId;
        _players[player] = _players[player] with { SpaceId = space };
        if (previous != space || path is { Count: > 1 })
            _events?.Add(new(MatchEventKind.Moved, player, space, PreviousField: previous, Route: path));
    }
    public void SetProgress(int player, int progress) => _players[player] = _players[player] with { Progress = progress };
    public void SetAlignment(int player, string alignment) => _players[player] = _players[player] with { Alignment = alignment };
    public void SetStats(int player, IReadOnlyDictionary<string, int> stats)
    {
        using var transaction = BeginTransaction();
        foreach (var (key, value) in stats)
        {
            var change = (long)value - _players[player].Stats[key];
            if (change != 0)
                _events?.Add(new(MatchEventKind.StatChanged, player, Stat: key, Value: change));
        }
        _players[player] = _players[player] with { Stats = stats };
    }

    public void Collect(int player, CardSetup card, string? deck = null) =>
        Collect(player, InventoryCard(card) with { SourceDeck = deck });

    public void Collect(int player, DrawnCard card) =>
        Collect(player, ToCardView(card.Card) with { Instance = card.Instance, SourceDeck = card.Deck?.Id });

    public void Collect(int player, CardView item)
    {
        using var transaction = BeginTransaction();
        _players[player] = _players[player] with
        {
            Inventory = Array.AsReadOnly(_players[player].Inventory.Append(item).ToArray())
        };
        _events?.Add(new(MatchEventKind.Collected, player, Cards: [InventoryFace(item)]));
        ApplyOwnedBonuses(player, _cards[item.Id], 1);
    }

    public IEnumerable<CardOption> EligibleCards(int player, string resource) =>
        _players[player].Inventory.Select((card, index) => (Card: _cards[card.Id], Index: index))
            .Where(entry => resource == "companion" ? entry.Card.IsCompanion : entry.Card.CanSell)
            .Select(entry => new CardOption(entry.Index, entry.Card.Id));

    public int CountInventory(int player, string resource) =>
        _players[player].Inventory.Count(card => _cards[card.Id].IsCompanion == (resource == "companion"));

    public void ActivateStatus(int player, TimedStatusEffect status)
    {
        _statuses[player][status.Marker] = status;
        _activatedThisTurn.Add((player, status.Marker));
        _players[player] = _players[player] with { StatusCardId = status.Marker, Status = status.Status };
    }

    public void EndStatusActivationWindow() => _activatedThisTurn.Clear();

    public IReadOnlyDictionary<string, int>? TradeStats(int player, TradeEffect trade) =>
        TradeStats(player, _players[player].Stats, trade);

    public IReadOnlyDictionary<string, int>? TradeStats(int player, IReadOnlyDictionary<string, int> stats, TradeEffect trade) =>
        _rules.Trade(stats, _initialStats[player], trade);

    public IReadOnlyDictionary<string, int>? PaidStats(int player, IReadOnlyDictionary<string, int> stats, string stat, int price)
    {
        var paid = _rules.ChangeStat(stats, _initialStats[player], stat, -price);
        return (long)stats[stat] - paid[stat] == price ? paid : null;
    }

    public IReadOnlyDictionary<string, int> ChangedStats(int player, IReadOnlyDictionary<string, int> stats, string stat, long amount) =>
        stat == "health" && amount < 0 && Restricted(player, "owner_health_loss")
            ? stats
            : _rules.ChangeStat(stats, _initialStats[player], stat, amount);

    public IEnumerable<(string Marker, string Name, int Turns, bool Active)> DevelopmentStatuses(int player) =>
        _knownStatuses.Values.Select(status => _statuses[player].TryGetValue(status.Marker, out var current)
            ? (current.Marker, _cards[current.Marker].Name, current.Turns, true)
            : (status.Marker, _cards[status.Marker].Name, status.Turns, false));

    public bool EditForDevelopment(int player, IReadOnlyDictionary<string, int> requested, string? alignment,
        IReadOnlyDictionary<string, int>? statuses, Func<bool> decisionsStillAvailable)
    {
        var previous = _players[player];
        if (requested.Count != previous.Stats.Count || requested.Keys.Any(stat => !previous.Stats.ContainsKey(stat)) ||
            alignment is not (null or "good" or "neutral" or "evil"))
            return false;

        IReadOnlyDictionary<string, int> stats = previous.Stats;
        foreach (var (id, value) in requested)
        {
            stats = _rules.ChangeStat(stats, _initialStats[player], id, (long)value - stats[id]);
            if (stats[id] != value)
                return false;
        }
        var previousStatuses = _statuses[player];
        var nextStatuses = previousStatuses;
        if (statuses is not null)
        {
            if (statuses.Any(entry => entry.Value < 1 || !_knownStatuses.ContainsKey(entry.Key)))
                return false;
            nextStatuses = statuses.ToDictionary(entry => entry.Key, entry =>
                (previousStatuses.GetValueOrDefault(entry.Key) ?? _knownStatuses[entry.Key]) with { Turns = entry.Value },
                StringComparer.Ordinal);
        }
        try
        {
            _statuses[player] = nextStatuses;
            _players[player] = previous with { Stats = stats, Alignment = alignment };
            if (!decisionsStillAvailable())
                return false;
        }
        finally
        {
            _players[player] = previous;
            _statuses[player] = previousStatuses;
        }
        using var transaction = BeginTransaction();
        SetStats(player, stats);
        if (alignment != previous.Alignment)
        {
            _players[player] = _players[player] with { Alignment = alignment };
            _events?.Add(new(MatchEventKind.DevelopmentAlignment, player, Stat: alignment));
        }
        _statuses[player] = nextStatuses;
        RefreshVisibleStatus(player);
        foreach (var marker in previousStatuses.Keys.Except(nextStatuses.Keys))
        {
            _activatedThisTurn.Remove((player, marker));
            ReportStatus(marker, 0);
        }
        foreach (var (marker, status) in nextStatuses)
        {
            if (!previousStatuses.TryGetValue(marker, out var old))
                _activatedThisTurn.Add((player, marker));
            if (old is null || old.Turns != status.Turns)
                ReportStatus(marker, status.Turns);
        }
        return true;

        void ReportStatus(string marker, int turns) => _events?.Add(new(MatchEventKind.DevelopmentStatus, player,
            Value: turns, Cards: [MatchCardFace.Front(_cards[marker])]));
    }

    public void ChangeStat(int player, string stat, long amount) =>
        SetStats(player, ChangedStats(player, _players[player].Stats, stat, amount));

    public int HealPlayer(int player, int amount)
    {
        var missing = (long)_initialStats[player]["health"] - _players[player].Stats["health"];
        var restored = (int)Math.Clamp(missing, 0, amount);
        ChangeStat(player, "health", restored);
        return restored;
    }

    private void ApplyOwnedBonuses(int player, CardSetup card, int sign)
    {
        foreach (var (stat, bonus) in card.OwnedBonuses!)
            ChangeStat(player, stat, (long)sign * bonus);
    }

    public CardView RemoveInventory(int playerIndex, int index)
    {
        using var transaction = BeginTransaction();
        var player = _players[playerIndex];
        var entry = player.Inventory[index];
        var item = _cards[entry.Id];
        _players[playerIndex] = player with
        {
            Inventory = Array.AsReadOnly(player.Inventory.Where((_, slot) => slot != index).ToArray())
        };
        _events?.Add(new(MatchEventKind.Lost, playerIndex, Cards: [InventoryFace(entry)]));
        ApplyOwnedBonuses(playerIndex, item, -1);
        return entry;
    }

    public bool Restricted(int player, string restriction) =>
        _statuses[player].Values.Any(status => status.Restrictions.Contains(restriction));

    public void TickStatuses(int player)
    {
        var statuses = _statuses[player];
        foreach (var status in statuses.Values.ToArray())
        {
            if (_activatedThisTurn.Contains((player, status.Marker)))
                continue;
            if (status.Turns == 1)
                statuses.Remove(status.Marker);
            else
                statuses[status.Marker] = status with { Turns = status.Turns - 1 };
        }
        RefreshVisibleStatus(player);
    }

    private void RefreshVisibleStatus(int player)
    {
        var statuses = _statuses[player];
        var current = _players[player].StatusCardId is { } marker && statuses.TryGetValue(marker, out var visible)
            ? visible : statuses.Values.LastOrDefault();
        _players[player] = _players[player] with { StatusCardId = current?.Marker, Status = current?.Status };
    }

    public MatchCardFace InventoryFace(CardView entry) =>
        MatchCardFace.Front(_cards[entry.Id]) with { Instance = entry.Instance };

    private CardView InventoryCard(CardSetup card) => ToCardView(card) with { Instance = _instances.Next() };

    public static CardView ToCardView(CardSetup card) => new(card.Id, card.Name, card.Description);
}
