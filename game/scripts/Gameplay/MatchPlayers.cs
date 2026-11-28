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
    private readonly Dictionary<string, TimedStatusEffect>[] _statuses;
    private readonly HashSet<string> _activatedThisTurn = new();

    public MatchPlayers(IReadOnlyList<LocalPlayer> players, IReadOnlyDictionary<string, int>[] initialStats,
        IReadOnlyDictionary<string, CardSetup> cards, MatchRules rules)
    {
        _initialStats = initialStats;
        _cards = cards;
        _rules = rules;
        _statuses = players.Select(_ => new Dictionary<string, TimedStatusEffect>()).ToArray();
        _players = players.Select((player, index) =>
            new PlayerState(player.Name, player.StartSpace, 0, _initialStats[index],
                Array.AsReadOnly(player.InitialCards!.Select(id => ToCardView(_cards[id])).ToArray()),
                player.Alignment)).ToArray();
        for (var player = 0; player < _players.Length; player++)
            foreach (var card in _players[player].Inventory)
                ApplyOwnedBonuses(player, _cards[card.Id], 1);
        States = Array.AsReadOnly(_players);
    }

    public IReadOnlyList<PlayerState> States { get; }
    public IReadOnlyDictionary<string, int> InitialStats(int player) => _initialStats[player];

    public void Place(int player, string space) => _players[player] = _players[player] with { SpaceId = space };
    public void SetProgress(int player, int progress) => _players[player] = _players[player] with { Progress = progress };
    public void SetAlignment(int player, string alignment) => _players[player] = _players[player] with { Alignment = alignment };
    public void SetStats(int player, IReadOnlyDictionary<string, int> stats) => _players[player] = _players[player] with { Stats = stats };

    public void Collect(int player, CardSetup card)
    {
        _players[player] = _players[player] with
        {
            Inventory = Array.AsReadOnly(_players[player].Inventory.Append(ToCardView(card)).ToArray())
        };
        ApplyOwnedBonuses(player, card, 1);
    }

    public IEnumerable<ChoiceOption> EligibleCards(int player, string resource) =>
        _players[player].Inventory.Select((card, index) => (Card: _cards[card.Id], Index: index))
            .Where(entry => resource == "companion" ? entry.Card.IsCompanion : entry.Card.CanSell)
            .Select(entry => new ChoiceOption(entry.Index, entry.Card.Name));

    public void ActivateStatus(int player, TimedStatusEffect status)
    {
        _statuses[player][status.Marker] = status;
        _activatedThisTurn.Add(status.Marker);
        _players[player] = _players[player] with { Marker = _cards[status.Marker].Name };
    }

    public void EndStatusActivationWindow() => _activatedThisTurn.Clear();

    public IReadOnlyDictionary<string, int>? TradeStats(int player, TradeEffect trade) =>
        _rules.Trade(_players[player].Stats, _initialStats[player], trade);

    public void ChangeStat(int player, string stat, int amount)
    {
        if (stat == "health" && amount < 0 && Restricted(player, "owner_health_loss"))
            return;
        _players[player] = _players[player] with
        {
            Stats = _rules.ChangeStat(_players[player].Stats, _initialStats[player], new ChangeStatEffect(stat, amount))
        };
    }

    public int HealPlayer(int player, int amount)
    {
        var missing = _initialStats[player]["health"] - _players[player].Stats["health"];
        var restored = Math.Max(0, Math.Min(amount, missing));
        ChangeStat(player, "health", restored);
        return restored;
    }

    private void ApplyOwnedBonuses(int player, CardSetup card, int sign)
    {
        foreach (var (stat, bonus) in card.OwnedBonuses!)
            ChangeStat(player, stat, checked(sign * bonus));
    }

    public CardSetup RemoveInventory(int playerIndex, int index)
    {
        var player = _players[playerIndex];
        var item = _cards[player.Inventory[index].Id];
        _players[playerIndex] = player with
        {
            Inventory = Array.AsReadOnly(player.Inventory.Where((_, slot) => slot != index).ToArray())
        };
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
            if (_activatedThisTurn.Contains(status.Marker))
                continue;
            if (status.Turns == 1)
                statuses.Remove(status.Marker);
            else
                statuses[status.Marker] = status with { Turns = status.Turns - 1 };
        }
        _players[player] = _players[player] with { Marker = statuses.Keys.LastOrDefault() is { } marker ? _cards[marker].Name : null };
    }

    public static CardView ToCardView(CardSetup card) => new(card.Id, card.Name, card.Description);
}
