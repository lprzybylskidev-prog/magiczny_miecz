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
        const string optionalAmulet = "test.optional_victory";
        const string destination = "podstawka.grod";
        var original = Setup(initial);
        var changed = Setup(retired);
        var group = (GroupEffect)original.Spaces.Single(space => space.Id == destination).Effects!.Single();
        var generated = (ChallengeEffect)group.Effects[0];
        var groups = generated.OpponentGroups!.ToArray();
        var selectors = new OpponentGroups(original.OpponentGroups, original.Cards);
        var enemyCard = original.Cards!.Single(card => card.Id == firstEnemy);
        Check(selectors.MatchesCard(firstEnemy, enemyCard) && !selectors.MatchesCard(secondEnemy, enemyCard) &&
                selectors.MatchesCard("power_enemy", enemyCard) && !selectors.MatchesCard("magic_enemy", enemyCard),
            "exact cards and combat stats use the same opponent matcher");
        var demon = generated with { Opponent = "demons" };
        Check(selectors.MatchesChallenge("demons", demon) && !selectors.MatchesChallenge("non_demon", demon) &&
                selectors.MatchesChallenge("non_demon", generated) &&
                !selectors.MatchesChallenge("any_enemy", generated with { PlayerOpponent = true }),
            "generated enemy kinds match the printed categories and an opponent card filter excludes player fights");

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

        var character = original.CharacterPool!.Single(character => character.CharacterCard == "test.character");
        Check(character is { OptionalSpellDefense: false, SpellDefense.Success: [{ Minimum: 1, Maximum: 2 }] },
            "the approved spell defense is published as a compulsory trial with the configured outcome");
        var choiceRoll = character.CombatRollRule!;
        Check(choiceRoll.Opponent == groups[1], "the published character must use the configured group selector");
        var matchWithRoll = Arrive(original, new[] { firstEnemy }, weapon, choiceRoll);
        matchWithRoll.ResolveEncounter();
        Check(matchWithRoll.Decision!.Options.Any(option => option.CombatMode?.UseRollAbility == true),
            "the character may choose an additional roll against a qualifying opponent");
        var matchWithoutRoll = Arrive(original, new[] { secondEnemy }, weapon, choiceRoll);
        matchWithoutRoll.ResolveEncounter();
        Check(matchWithoutRoll.Decision!.Options.All(option => option.CombatMode?.UseRollAbility == false),
            "the same character receives no extra roll against an opponent outside the group");

        var trial = character.EncounterAbilities!.Single();
        var attempt = Arrive(original, new[] { firstEnemy }, weapon, abilities: new[]
        {
            new EncounterAbility("power_enemy", Optional: true), trial
        });
        attempt.ResolveEncounter();
        Check(attempt.Decision?.Options.Single().Encounter == EncounterResponse.Ignore, "the first matching response is offered");
        attempt.SkipChoice();
        Check(attempt.Decision?.Options.Single().Encounter == EncounterResponse.RollForVictory, "declining offers the next response");
        attempt.ChooseOption("apply");
        Check(attempt.LastTableRoll == 1 && attempt.LastChallenge is null && attempt.EncounterCount == 0,
            "the selected outcome wins against its own matching group");
        var otherAttempt = Arrive(original, new[] { secondEnemy }, weapon, abilities: new[] { trial });
        otherAttempt.ResolveEncounter();
        otherAttempt.ChooseOption("apply");
        Check(otherAttempt.LastTableRoll == 1 && otherAttempt.LastChallenge is null &&
                otherAttempt.Decision is { Kind: DecisionKind.CombatMode } && otherAttempt.EncounterCount == 1,
            "the same die result proceeds to ordinary combat against an enemy outside that outcome's group");
        foreach (var accept in new[] { false, true })
        {
            var generatedTrial = Arrive(original, null, weapon, abilities: new[] { trial });
            Check(generatedTrial.Decision is { Kind: DecisionKind.EncounterAbility, Optional: true } &&
                    generatedTrial.LastTableRoll is null, "a generated combat can offer the same optional trial");
            if (accept)
                generatedTrial.ChooseOption("apply");
            else
            {
                generatedTrial.SkipChoice();
                UseWeapon(generatedTrial);
            }
            Check(generatedTrial.LastTableRoll == (accept ? 1 : null) && generatedTrial.LastChallenge?.Automatic == accept &&
                    generatedTrial.ActivePlayer.Stats["gold"] == 2,
                "acceptance or refusal resolves the same generated combat and runs the next action once");
        }
        var required = Arrive(original, null, weapon, abilities: new[] { trial with { Optional = false } });
        Check(required.Decision is null && required.LastChallenge?.Automatic == true && required.LastTableRoll == 1,
            "a required victory trial resolves before weapon selection");
        var differentGroup = generated with { OpponentGroups = new[] { groups[0] } };
        var failedTrial = Arrive(original with
        {
            Spaces = original.Spaces.Select(space => space.Id == destination
                ? space with { Effects = new[] { group with { Effects = new[] { differentGroup, group.Effects[1] } } } }
                : space).ToArray()
        }, null, weapon, abilities: new[] { trial });
        failedTrial.ChooseOption("apply");
        Check(failedTrial.LastTableRoll == 1 && failedTrial.Decision is { Kind: DecisionKind.CombatMode },
            "a generated opponent matched by a different range proceeds to ordinary combat after an unsuccessful roll");
        UseWeapon(failedTrial);
        Check(failedTrial.LastChallenge is { Automatic: false } && failedTrial.ActivePlayer.Stats["gold"] == 2,
            "ordinary combat and the next effect each execute once after a failed trial");

        var belowBonusThreshold = Arrive(original, null, weapon, power: 3);
        UseWeapon(belowBonusThreshold);
        Check(belowBonusThreshold.LastChallenge?.Total == 7, "a failed child condition omits only its own bonus");
        var failedModeCondition = Arrive(original, null, weapon, gold: 2);
        Check(failedModeCondition.Decision is null && failedModeCondition.LastChallenge?.Total == 5,
            "a failed mode condition does not offer an empty combat menu");
        var noMatchingBonuses = Arrive(original with
        {
            Spaces = original.Spaces.Select(space => space.Id == destination ?
                space with { Effects = new[] { generated with { OpponentGroups = Array.Empty<string>() } } } : space).ToArray()
        }, null, weapon);
        Check(noMatchingBonuses.Decision is null && noMatchingBonuses.LastChallenge?.Total == 5,
            "a mode with no matching bonus leaves ordinary combat available");

        var optionalWeapon = original.Cards!.Single(card => card.Id == weapon);
        var optionalMode = optionalWeapon.CombatOptions!.Single();
        var optionalSetup = original with
        {
            Cards = original.Cards!.Select(card => card != optionalWeapon ? card : card with
            {
                CombatOptions = new[] { optionalMode with
                {
                    Bonuses = optionalMode.Bonuses.Select(bonus => bonus with { Optional = bonus.Amount == 3 }).ToArray()
                } }
            }).ToArray()
        };
        foreach (var accept in new[] { false, true })
        {
            var match = Arrive(optionalSetup, null, weapon);
            UseWeapon(match);
            Check(match.LastChallenge is null && match.Decision is { Kind: DecisionKind.CombatBonus, Optional: true,
                Options: [{ Value: 3 }] }, "a nested bonus is offered before rolling and before applying any combat result");
            if (accept)
                match.ChooseOption("apply");
            else
                match.SkipChoice();
            Check(match.LastChallenge?.Total == (accept ? 10 : 7) && match.ActivePlayer.Stats["gold"] == 2,
                "accepting or declining the bonus resumes the same combat and executes subsequent actions once");
        }

        var protectedWeapon = optionalWeapon with
        {
            CombatOptions = Array.Empty<CombatOption>()
        };
        var nestedLoss = group with
        {
            Effects = new[] { generated with
            {
                Target = 9,
                OnFailure = new MatchEffect[] { new GroupEffect("once", new MatchEffect[]
                {
                    new ChangeStatEffect("health", -2), new ChangeStatEffect("gold", 3)
                }) }
            }, group.Effects[1] }
        };
        var protection = original with
        {
            Cards = original.Cards!.Select(card => card.Id == weapon ? protectedWeapon : card).ToArray(),
            Spaces = original.Spaces.Select(space => space.Id == destination ?
                space with { Effects = new[] { nestedLoss } } : space).ToArray()
        };
        foreach (var accept in new[] { false, true })
        {
            var match = Arrive(protection, null, weapon);
            Check(match.Decision is { Kind: DecisionKind.OptionalAction, Optional: true } &&
                match.ActivePlayer.Stats["health"] == 4, "the matching group protects a pending nested health loss");
            if (accept)
                match.ChooseOption("apply");
            else
                match.SkipChoice();
            Check(match.ActivePlayer.Stats["health"] == (accept ? 4 : 2) &&
                match.ActivePlayer.Stats["gold"] == 5 && match.Decision is null,
                "the reaction cancels only that health loss and preserves the other effects of the failure");
        }
        foreach (var unavailable in new[]
        {
            (ChallengeEffect)nestedLoss.Effects[0] with { Stat = "magic" },
            (ChallengeEffect)nestedLoss.Effects[0] with { OpponentGroups = new[] { groups[0] } }
        })
        {
            var noReaction = Arrive(protection with
            {
                Spaces = protection.Spaces.Select(space => space.Id == destination
                    ? space with { Effects = new[] { nestedLoss with { Effects = new MatchEffect[] { unavailable, group.Effects[1] } } } }
                    : space).ToArray()
            }, null, weapon);
            Check(noReaction.Decision is null && noReaction.ActivePlayer.Stats["health"] == 2 &&
                    noReaction.ActivePlayer.Stats["gold"] == 5,
                "the nested reaction does not suspend the failure when either its group or all its alternative conditions fail");
        }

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

        foreach (var accept in new[] { false, true })
        {
            var fieldVictory = Arrive(original, new[] { secondEnemy, firstEnemy }, optionalAmulet);
            fieldVictory.ResolveEncounter();
            Check(fieldVictory.Decision is { Kind: DecisionKind.AutomaticVictory, Optional: true,
                    Options: [{ Target.Card: firstEnemy, Source: optionalAmulet }] } && fieldVictory.LastChallenge is null,
                "the optional choice targets only the matching member even when it is the second drawn enemy");
            if (accept)
                fieldVictory.ChooseOption(fieldVictory.Decision!.Options.Single().Id);
            else
                fieldVictory.SkipChoice();
            Check(fieldVictory.Decision is null && fieldVictory.LastChallenge?.Roll == (accept ? null : 1) &&
                    fieldVictory.ActivePlayer.Stats["health"] == (accept ? 4 : 3),
                "a refusal resumes the combined fight, while acceptance consumes no dice");
            if (accept)
                Check(fieldVictory.EncounterCount == 1 && fieldVictory.NextEncounter?.Id == secondEnemy,
                    "automatic victory removes the selected enemy only");

            var generatedVictory = Arrive(changed, null, optionalAmulet);
            Check(generatedVictory.Decision is { Kind: DecisionKind.AutomaticVictory, Optional: true, Source: optionalAmulet } &&
                    generatedVictory.LastChallenge is null && generatedVictory.ActivePlayer.Stats["gold"] == 1,
                "the generated enemy offers the equipment before rolling or continuing its enclosing sequence");
            if (accept)
                generatedVictory.ChooseOption("apply");
            else
                generatedVictory.SkipChoice();
            Check(generatedVictory.LastChallenge?.Automatic == accept && generatedVictory.ActivePlayer.Stats["gold"] == 2,
                "both outcomes resume the generated challenge and execute its following effect once");
        }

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

        VerifyStatusTarget(original.Spaces.Single(space => space.Id == "podstawka.osada").Effects!.Single(),
            original.Cards!.Single(card => card.Id == "test.status_b"));
        Console.WriteLine("MATCH_OPPONENT_GROUPS_OK");

        static MatchSetup Setup(string path) => LocalMatchCatalog.Read(File.ReadAllText(path)).CreateDraft().Setup;

        static LocalMatch Arrive(MatchSetup setup, string[]? enemyCards, string item, CombatRollRule? roll = null,
            IReadOnlyList<EncounterAbility>? abilities = null, int power = 4, int gold = 1)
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
                    new LocalPlayer("A", origin.Id, InitialStats: new Dictionary<string, int> { ["power"] = power, ["gold"] = gold },
                        InitialCards: new[] { item }, CombatRollRule: roll, EncounterAbilities: abilities),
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

    private static void VerifyStatusTarget(MatchEffect status, CardSetup marker)
    {
        var route = new[] { new BoardLink("field", "forward") };
        var match = new LocalMatch(new MatchSetup(
            new[] { new LocalPlayer("A", "start"), new LocalPlayer("B", "start") },
            new[] { new BoardSpace("start", "Start", route), new BoardSpace("field", "Field", route, Effects: new[] { status }) },
            FirstPlayer: 0, ProgressGoal: 1, Cards: new[] { marker }), () => 1);
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo("field");
        match.ResolveSpace();
        Check(match.Decision is { Kind: DecisionKind.EffectPlayerTarget, Optional: false, Player: 0 },
            "the published status requires the intended player's choice");
        match.ChooseOption(match.Decision!.Options.Single(option => option.Target?.Player == 1).Id);
        Check(match.Players[0].Status is null && match.Players[1].StatusCardId == marker.Id &&
                match.Players[1].Status == "outlaw",
            "the published status value belongs to the chosen player");
        match.EndTurn();
        Check(match.Players[1].Status == "outlaw", "the status counts turns of the affected player");
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo("field");
        match.ResolveSpace();
        match.ChooseOption(match.Decision!.Options.Single(option => option.Target?.Player == 0).Id);
        match.EndTurn();
        Check(match.Players[0].Status == "outlaw" && match.Players[1] is { Status: null, StatusCardId: null },
            "applying the same marker to another player does not prolong an existing status");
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
