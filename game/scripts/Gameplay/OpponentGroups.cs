#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class OpponentGroups
{
    private const string Prefix = "group_";
    private readonly Dictionary<string, HashSet<string>> _members = new(StringComparer.Ordinal);

    public OpponentGroups(IReadOnlyDictionary<string, IReadOnlyList<string>>? definitions,
        IReadOnlyList<CardSetup>? cards)
    {
        if (definitions is null)
            return;
        if (definitions.Count > 100)
            throw new ArgumentException("Too many opponent groups.");
        var available = (cards ?? Array.Empty<CardSetup>()).Where(card => card is not null)
            .ToDictionary(card => card.Id, StringComparer.Ordinal);
        foreach (var (id, members) in definitions)
        {
            if (!IsGroup(id) || id.Length - Prefix.Length is < 1 or > 64 ||
                id[Prefix.Length..].Any(character => character is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '_')) ||
                available.ContainsKey(id) || members is null ||
                members.Any(card => card is null || !available.TryGetValue(card, out var entry) || !entry.RemainUnlessWon) ||
                members.Distinct(StringComparer.Ordinal).Count() != members.Count)
                throw new ArgumentException($"Invalid opponent group '{id}'.");
            _members.Add(id, members.ToHashSet(StringComparer.Ordinal));
        }
    }

    public void ValidateSelector(string? selector)
    {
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

    public bool MatchesCard(string selector, CardSetup card) =>
        selector == card.Id || selector == card.EncounterKind || Contains(selector, card.Id);

    public bool MatchesChallenge(string selector, ChallengeEffect challenge) =>
        selector == challenge.Opponent || challenge.AdditionalOpponents?.Contains(selector) == true ||
        challenge.OpponentGroups?.Contains(selector) == true || Contains(selector, challenge.Opponent) ||
        challenge.AdditionalOpponents?.Any(opponent => Contains(selector, opponent)) == true;

    public bool MatchesGeneratedOpponent(string selector, ChallengeEffect challenge) =>
        challenge.OpponentGroups?.Contains(selector) == true;

    private bool Contains(string selector, string? card) =>
        card is not null && _members.TryGetValue(selector, out var members) && members.Contains(card);

    private static bool IsGroup(string? value) => value?.StartsWith(Prefix, StringComparison.Ordinal) == true;
}
