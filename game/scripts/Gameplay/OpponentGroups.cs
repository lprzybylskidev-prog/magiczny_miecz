#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class OpponentGroups
{
    private const string Prefix = "group_";
    private readonly IReadOnlyDictionary<string, CardSetup> _cards;
    private readonly Dictionary<string, HashSet<string>> _members = new(StringComparer.Ordinal);

    public OpponentGroups(IReadOnlyDictionary<string, IReadOnlyList<string>>? definitions,
        IReadOnlyList<CardSetup>? cards)
    {
        _cards = (cards ?? Array.Empty<CardSetup>()).Where(card => card is not null)
            .ToDictionary(card => card.Id, StringComparer.Ordinal);
        if (definitions is null)
            return;
        if (definitions.Count > 100)
            throw new ArgumentException("Too many opponent groups.");
        foreach (var (id, members) in definitions)
        {
            if (!IsGroup(id) || id.Length - Prefix.Length is < 1 or > 64 ||
                id[Prefix.Length..].Any(character => character is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '_')) ||
                _cards.ContainsKey(id) || members is null ||
                members.Any(card => card is null || !_cards.TryGetValue(card, out var entry) || !entry.RemainUnlessWon) ||
                members.Distinct(StringComparer.Ordinal).Count() != members.Count)
                throw new ArgumentException($"Invalid opponent group '{id}'.");
            _members.Add(id, members.ToHashSet(StringComparer.Ordinal));
        }
    }

    public void ValidateSelector(string? selector)
    {
        if (selector is not null && (string.IsNullOrWhiteSpace(selector) || selector == "unresolved"))
            throw new ArgumentException("An opponent selector must be resolved.");
        if (IsGroup(selector) && !_members.ContainsKey(selector!))
            throw new ArgumentException($"Unknown opponent group '{selector}'.");
    }

    public IReadOnlyList<string>? FreezeMembership(IReadOnlyList<string>? groups)
    {
        if (groups is null)
            return null;
        if (groups.Any(group => group is null || !_members.ContainsKey(group)) ||
            groups.Distinct(StringComparer.Ordinal).Count() != groups.Count)
            throw new ArgumentException("A generated opponent must reference distinct published opponent groups.");
        return Array.AsReadOnly(groups.ToArray());
    }

    public bool MatchesCard(string? selector, CardSetup card) =>
        Matches(selector, card.Id, card.EncounterKind, null,
            card.RemainUnlessWon && card.Effects is [ChallengeEffect challenge] ? challenge.Stat : null);

    public bool MatchesChallenge(string? selector, ChallengeEffect challenge)
    {
        if (!challenge.IsCombat || challenge.PlayerOpponent)
            return selector is null;
        return Matches(selector, challenge.Opponent, KindOf(challenge.Opponent), challenge.OpponentGroups, challenge.Stat) ||
            challenge.AdditionalOpponents?.Any(opponent => Matches(selector, opponent, KindOf(opponent), null, challenge.Stat)) == true;
    }

    private string? KindOf(string? opponent) =>
        opponent is not null && _cards.TryGetValue(opponent, out var card) ? card.EncounterKind : opponent;

    private bool Matches(string? selector, string? opponent, string? kind, IReadOnlyList<string>? groups, string? stat) =>
        selector switch
        {
            null => true,
            "any_enemy" => stat is not null,
            "non_demon" => stat is not null && kind != "demons",
            "power_enemy" => stat == "power",
            "magic_enemy" => stat == "magic",
            _ => selector == opponent || selector == kind || groups?.Contains(selector) == true || Contains(selector, opponent)
        };

    private bool Contains(string selector, string? card) =>
        card is not null && _members.TryGetValue(selector, out var members) && members.Contains(card);

    private static bool IsGroup(string? value) => value?.StartsWith(Prefix, StringComparison.Ordinal) == true;
}
