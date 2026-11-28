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
    private readonly MatchEvents? _events;
    private readonly Dictionary<string, TimedStatusEffect>[] _statuses;
    private readonly HashSet<(int Player, string Marker)> _activatedThisTurn = new();
    private long _nextInventoryInstance;

    public MatchPlayers(IReadOnlyList<LocalPlayer> players, IReadOnlyDictionary<string, int>[] initialStats,
        IReadOnlyDictionary<string, CardSetup> cards, MatchRules rules, MatchEvents? events = null)
    {
        _initialStats = initialStats;
        _cards = cards;
        _rules = rules;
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
        foreach (var (key, value) in stats)
        {
            var change = (long)value - _players[player].Stats[key];
            if (change != 0)
                _events?.Add(new(MatchEventKind.StatChanged, player, Stat: key, Value: change));
        }
        _players[player] = _players[player] with { Stats = stats };
    }

    public void Collect(int player, CardSetup card)
    {
        var item = InventoryCard(card);
        _players[player] = _players[player] with
        {
            Inventory = Array.AsReadOnly(_players[player].Inventory.Append(item).ToArray())
        };
        _events?.Add(new(MatchEventKind.Collected, player, Cards: [InventoryFace(item)]));
        ApplyOwnedBonuses(player, card, 1);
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

    public CardSetup RemoveInventory(int playerIndex, int index)
    {
        var player = _players[playerIndex];
        var entry = player.Inventory[index];
        var item = _cards[entry.Id];
        _players[playerIndex] = player with
        {
            Inventory = Array.AsReadOnly(player.Inventory.Where((_, slot) => slot != index).ToArray())
        };
        _events?.Add(new(MatchEventKind.Lost, playerIndex, Cards: [InventoryFace(entry)]));
        ApplyOwnedBonuses(playerIndex, item, -1);
        return item;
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
        var current = _players[player].StatusCardId is { } marker && statuses.TryGetValue(marker, out var visible)
            ? visible : statuses.Values.LastOrDefault();
        _players[player] = _players[player] with { StatusCardId = current?.Marker, Status = current?.Status };
    }

    public MatchCardFace InventoryFace(CardView entry) =>
        MatchCardFace.Front(_cards[entry.Id]) with { Instance = entry.Instance };

    private CardView InventoryCard(CardSetup card) => ToCardView(card) with { Instance = ++_nextInventoryInstance };

    public static CardView ToCardView(CardSetup card) => new(card.Id, card.Name, card.Description);
}
