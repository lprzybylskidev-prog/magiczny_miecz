using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class OpponentGroupChecks
{
    public static void Run(string initial, string retired)
    {
        const string firstEnemy = "test.enemy_a";
        const string secondEnemy = "test.enemy_b";
        const string weapon = "test.weapon";
        const string amulet = "test.victory";
        const string destination = "podstawka.grod";
        var original = Setup(initial);
        var changed = Setup(retired);
        var group = (GroupEffect)original.Spaces.Single(space => space.Id == destination).Effects!.Single();
        var generated = (ChallengeEffect)group.Effects[0];
        var groups = generated.OpponentGroups!.ToArray();

        var drawn = Arrive(original, new[] { firstEnemy, secondEnemy }, weapon);
        drawn.ResolveEncounter();
        UseWeapon(drawn);
        Check(drawn.LastChallenge is { Total: 10, Target: 9, Outcome: ChallengeOutcome.Success },
            "group bonuses stack once per action, including a group shared by both enemy cards");

        var afterRetirement = Arrive(changed, new[] { secondEnemy }, weapon);
        afterRetirement.ResolveEncounter();
        UseWeapon(afterRetirement);
        Check(afterRetirement.LastChallenge is { Total: 7, Target: 5, Outcome: ChallengeOutcome.Success },
            "only the remaining enemy membership should grant a bonus");

        var cardVictory = Arrive(original, new[] { firstEnemy, secondEnemy }, amulet);
        cardVictory.ResolveEncounter();
        Check(cardVictory.EncounterCount == 1 && cardVictory.LastChallenge is null,
            "automatic victory must consume only the matching card");
        cardVictory.ResolveEncounter();
        Check(cardVictory.LastChallenge is { Roll: 1, OpponentRoll: 1 },
            "the nonmember must proceed to ordinary combat");

        var virtualOpponent = Arrive(original, null, weapon);
        UseWeapon(virtualOpponent);
        Check(virtualOpponent.LastChallenge is { Total: 10, Target: 5 } &&
            virtualOpponent.ActivePlayer.Stats["gold"] == 2,
            "a generated enemy must match both groups and resume the rest of the enclosing sequence");

        var virtualVictory = Arrive(changed, null, amulet);
        Check(virtualVictory.LastChallenge is { Automatic: true, Outcome: ChallengeOutcome.Success } &&
            virtualVictory.Decision is null && virtualVictory.ActivePlayer.Stats["gold"] == 2,
            "a group without card members can still match a generated enemy and win without a roll");

        Reject(() => Arrive(original with { OpponentGroups = new Dictionary<string, IReadOnlyList<string>>
        {
            [groups[0]] = new[] { firstEnemy, "missing_card" },
            [groups[1]] = Array.Empty<string>()
        } }, null, weapon), "group membership must reference a published enemy card");
        Reject(() => Arrive(original with { OpponentGroups = new Dictionary<string, IReadOnlyList<string>>
        {
            [groups[0]] = new[] { firstEnemy, secondEnemy }
        } }, null, weapon), "removing a used group must invalidate the setup");
        var field = original.Spaces.Single(space => space.Id == destination);
        var broken = group with { Effects = new[] { generated with { OpponentGroups = new[] { "group_missing" } } } };
        Reject(() => Arrive(original with
        {
            Spaces = original.Spaces.Select(space => space == field ? space with { Effects = new[] { broken } } : space).ToArray()
        }, null, weapon), "a nested generated enemy must reference published groups");

        Console.WriteLine("MATCH_OPPONENT_GROUPS_OK");

        static MatchSetup Setup(string path) => LocalMatchCatalog.Read(File.ReadAllText(path)).CreateDraft().Setup;

        static LocalMatch Arrive(MatchSetup setup, string[]? enemyCards, string item)
        {
            var origin = setup.Spaces.First(space => space.Links.Any(link => link.Destination == destination));
            var deck = enemyCards is null ? Array.Empty<DeckSetup>() : new[] { new DeckSetup("test_enemies", enemyCards) };
            var spaces = setup.Spaces.Select(space => space.Id == destination ? space with
            {
                Draw = enemyCards is null ? null : new FieldDraw("test_enemies", enemyCards.Length),
                Effects = enemyCards is null ? space.Effects : Array.Empty<MatchEffect>()
            } : space).ToArray();
            var match = new LocalMatch(setup with
            {
                Players = new[] {
                    new LocalPlayer("A", origin.Id, InitialStats: new Dictionary<string, int> { ["power"] = 4 },
                        InitialCards: new[] { item }),
                    new LocalPlayer("B", origin.Id)
                },
                Spaces = spaces,
                Decks = setup.Decks!.Concat(deck).ToArray()
            }, () => 1);
            match.AcceptTurn();
            match.RollForMovement();
            match.MoveTo(destination);
            match.ResolveSpace();
            return match;
        }

        static void UseWeapon(LocalMatch match)
        {
            Check(match.Decision is { Kind: DecisionKind.CombatMode }, "a combat mode decision must suspend combat");
            match.ChooseOption(match.Decision!.Options.Single(option => option.CombatMode?.Card == weapon).Id);
        }
    }

    private static void Reject(Action action, string message)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException(message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
