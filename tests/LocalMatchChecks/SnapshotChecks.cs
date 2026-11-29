#nullable enable

using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using MagicznyMiecz.Presentation;
using System.Text.Json;
using System.Text.Json.Nodes;
using MagicznyMiecz.Gameplay;

internal static class SnapshotChecks
{
    public static HashSet<string> Run()
    {
        var originalDice = new MatchRandom(12);
        _ = originalDice.Roll(6);
        var copiedDice = new MatchRandom(originalDice.CaptureState());
        var candidates = Enumerable.Range(0, 12).ToArray();
        var copiedCandidates = candidates.ToArray();
        originalDice.Shuffle(candidates);
        copiedDice.Shuffle(copiedCandidates);
        Require(candidates.SequenceEqual(copiedCandidates) &&
            Enumerable.Range(0, 40).All(index => originalDice.Roll(index + 2) == copiedDice.Roll(index + 2)),
            "The captured random state reproduces shuffles and mixed dice");

        var trade = new InventoryTradeEffect("item", "gold", 2);
        var item = new CardSetup("item", "Carried token", CanSell: true, Collect: true, InventoryTrades: [trade]);
        var a = new CardSetup("traveller", "Traveller");
        var b = new CardSetup("watcher", "Watcher");
        var spell = new CardSetup("opening", "Opening spell", HandTiming: HandTiming.OpeningSpell,
            Effects: [new ChangeStatEffect("gold", 1)]);
        var counter = new CardSetup("counter", "Counter spell", HandTiming: HandTiming.CounterSpell);
        var marker = new CardSetup("marker", "Marker");
        var firstEnemy = new CardSetup("enemy-a", "First enemy", RemainUnlessWon: true, ResolutionOrder: 1,
            Effects: [new ChallengeEffect("power", 1, IsCombat: true, Opponent: "enemy-a")]);
        var secondEnemy = new CardSetup("enemy-b", "Second enemy", RemainUnlessWon: true, ResolutionOrder: 1,
            Effects: [new ChallengeEffect("power", 2, IsCombat: true, Opponent: "enemy-b")]);
        var choice = new ChooseEffect([new EffectOption([
            new TimedStatusEffect(marker.Id, 2, ["targeted_spell"]),
            new RollTableEffect([new RollRange(2, 12, [
                new ConditionalEffect([new StatRequirement("gold", 3)], [new ChangeStatEffect("gold", 3)]),
                new ConditionalEffect([new StatRequirement("gold", 7)], [new ChangeStatEffect("gold", 100)])
            ])], Count: 2)
        ], Id: "apply")], Optional: true, Kind: DecisionKind.OptionalAction, Source: "field");
        var field = new BoardSpace("field", "Field", [new("field", "forward")], Draw: new("encounters", 2),
            Effects: [new ChangeStatEffect("gold", 2), choice, new ChangeStatEffect("gold", 4)]);
        var first = new LocalPlayer("A", field.Id, InitialCards: [item.Id], Alignment: "good",
            CharacterCard: a.Id, StartingSpells: 1, CombatRollRule: new CombatRollRule(null, 2, "chosen", false));
        var second = new LocalPlayer("B", field.Id, Alignment: "evil", CharacterCard: b.Id, StartingSpells: 1);
        var setup = new MatchSetup([], [field], 0, 1,
            Stats: [new("gold", "Gold", 1), new("power", "Power", 5)],
            Cards: [a, b, item, spell, counter, marker, firstEnemy, secondEnemy],
            Decks: [new("encounters", [firstEnemy.Id, secondEnemy.Id], Shuffle: true),
                new("spells", [spell.Id, counter.Id], IsPrivate: true)],
            CharacterPool: [first, second], SpellDeck: "spells");
        var json = Package(setup);
        var catalog = LocalMatchCatalog.Read(json);
        var seed = Enumerable.Range(0, 64).Select(value => (ulong)value).First(value => new MatchRandom(value).Next(2) == 0);
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        MatchSnapshot Save() => MatchSnapshot.Read(match.Capture().Write());

        LocalMatch Restore(MatchSnapshot snapshot)
        {
            var restored = catalog.Restore(snapshot);
            Require(snapshot.Write().SequenceEqual(restored.Capture().Write()), "Capture after restore is identical");
            return restored;
        }

        match.AcceptTurn();
        Require(match.AddPlan(0, match.ViewFor(0).PlanOffers.Single(offer => offer.Operation == PlanOperation.Trade)),
            "Queue a trade using the inventory instance");
        match.PlayHandCard(0);
        Require(match.Phase == TurnPhase.SpellReaction && match.Controller == 1, "Spell waits for the other player");
        var pendingReaction = Save();
        RejectChanged(catalog, pendingReaction, state => state["spells"]!["reactionPlayer"] = 0);
        RejectChanged(catalog, pendingReaction, state => state["spells"]!["deck"] = "encounters");
        RejectChanged(catalog, pendingReaction, state => state["plans"]!["queue"]![0]!["offer"]!["target"]!["player"] = 50);
        RejectChanged(catalog, pendingReaction, state => state["spells"]!["pending"]!["spell"] = ulong.MaxValue);
        var restored = Restore(pendingReaction);
        Require(restored.ViewFor(1).Players[0].Hand.All(card => card.Id is null), "Restore preserves private perspective");
        match.AcceptSpellReaction();
        restored.AcceptSpellReaction();
        match.ResolveSpellReaction(counter: true);
        restored.ResolveSpellReaction(counter: true);
        SameState(restored, match, "Counter spends the same original instances");

        match.RollForMovement();
        match.MoveTo(field.Id);
        match.ResolveSpace();
        Require(match.Decision is not null && match.ActivePlayer.Stats["gold"] == 3, "Field decision follows the first effect");
        var pendingField = Save();
        restored = Restore(pendingField);
        match.ChooseOption("apply");
        restored.ChooseOption("apply");
        Require(match.ActivePlayer.Stats["gold"] == 10 && match.ActivePlayer.StatusCardId == marker.Id &&
            match.EncounterCount == 2, "Field continuation applies status, roll, matching condition, tail and draw once");
        SameState(restored, match, "Field resumes with same next rolls and draw");
        var declined = Restore(pendingField);
        declined.SkipChoice();
        Require(declined.ActivePlayer.Stats["gold"] == 7 && declined.ActivePlayer.StatusCardId is null,
            "The saved field decision can take another branch after the original changes");

        match.ResolveEncounter();
        Require(match.Decision?.Kind == DecisionKind.CombatMode, "Combined combat waits for a mode");
        match.ChooseOption(match.Decision!.Options.Single().Id);
        Require(match.Decision?.Kind == DecisionKind.CombatRoll, "Combined combat waits for a rolled result");
        var pendingCombat = Save();
        RejectChanged(catalog, pendingCombat, state => state["encounters"]!["fields"]!.AsObject().Clear());
        RejectChanged(catalog, pendingCombat, state => state["effects"]!["decision"]!["target"]!["player"] = 50);
        restored = Restore(pendingCombat);
        match.ChooseOption(match.Decision!.Options[0].Id);
        restored.ChooseOption(restored.Decision!.Options[0].Id);
        Require(match.LastChallenge is { Target: 3, Outcome: ChallengeOutcome.Success } &&
            match.Decks.Single(deck => deck.Id == "encounters").Discarded == 2,
            "Combined strength and both defeated instances survive the combat continuation");
        SameState(restored, match, "Combat continuation resumes once");

        match.EndTurn();
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(field.Id);
        match.ResolveSpace();
        match.SkipChoice();
        match.EndTurn();
        match.AcceptTurn();
        Require(match.Round == 2 && match.Players[0].Inventory.Count == 0 && match.Players[0].Stats["gold"] == 12,
            "The plan executes using the restored inventory reference on the next turn");
        var complete = Save();
        Restore(complete);
        var earlierSave = JsonNode.Parse(complete.Write())!;
        earlierSave["state"]!["turn"]!.AsObject().Remove("runningOpeningPlans");
        SameState(catalog.Restore(MatchSnapshot.Read(JsonSerializer.SerializeToUtf8Bytes(earlierSave))), match,
            "An earlier save without the opening-plan continuation remains readable");
        var updatedJson = JsonNode.Parse(json)!;
        updatedJson["revision"] = 2;
        SameState(LocalMatchCatalog.Read(updatedJson.ToJsonString()).Restore(complete), match,
            "Publication revision alone preserves compatibility");
        updatedJson["setup"]!["spaces"]![0]!["progressReward"] = 1;
        Reject(() => LocalMatchCatalog.Read(updatedJson.ToJsonString()).Restore(complete));
        var invalidSnapshot = JsonNode.Parse(complete.Write())!;
        invalidSnapshot["state"]!.AsObject().Remove("participants");
        Reject(() => catalog.Restore(MatchSnapshot.Read(JsonSerializer.SerializeToUtf8Bytes(invalidSnapshot))));
        invalidSnapshot["version"] = 2;
        Reject(() => MatchSnapshot.Read(JsonSerializer.SerializeToUtf8Bytes(invalidSnapshot)));
        VerifyDevelopmentTools(catalog, seed);
        VerifyDevelopmentDependencies(setup, seed);
        VerifyPendingStartup(catalog);
        VerifyPendingRoll(catalog, seed);
        VerifySaveStore(complete);
        VerifyReactionHistory(setup);
        VerifyPlannedReactionHistory(setup, seed);
        VerifyHistory(catalog, seed);
        VerifyCollectionBeforeArrival(setup, seed);
        var coverage = VerifySpecializedContinuations(seed);
        coverage.Add($"draw/{CardSelectionOperation.FirstPlayer}");
        Console.WriteLine("MATCH_SNAPSHOT_CHECKS_OK");
        return coverage;
    }

    private static HashSet<string> VerifySpecializedContinuations(ulong seed)
    {
        var coverage = new HashSet<string>(StringComparer.Ordinal);
        const string field = "field";
        const string next = "next";
        var a = new CardSetup("seat-a", "A");
        var b = new CardSetup("seat-b", "B");
        var lens = new CardSetup("lens", "Lens", Collect: true, SpellChoiceCount: 2, OptionalSpellSelection: true,
            FieldBonuses: [new(field, 1, null), new(field, 2, "gold")],
            CombatOptions: [new("use", "power", [new(2, null, Optional: true)])]);
        var item = new CardSetup("item", "Item", Collect: true);
        var heal = new CardSetup("heal", "Heal", HandTiming: HandTiming.RestorePlayer);
        var relocate = new CardSetup("relocate", "Relocate", HandTiming: HandTiming.ReplaceMovement);
        var spare = new CardSetup("spare", "Spare");
        var enemy = new CardSetup("enemy", "Enemy", RemainUnlessWon: true, Effects:
            [new ChallengeEffect("power", 2, IsCombat: true, Opponent: "enemy")]);
        var ward = new CardSetup("ward", "Ward", Collect: true, OptionalVictories: ["enemy"]);
        var reward = new ChangeStatEffect("gold", 1);
        var boardSpace = new BoardSpace(field, "Field", [new(field, "forward")], Area: "ring", Effects:
        [
            new RollTableEffect([new(1, 6, [reward])], Context: "prayer"),
            new RollTableEffect([new(1, 20, [reward])], AdjustmentStat: "gold", Context: "stat_check", ClampToRanges: true),
            new RollTableEffect([new(1, 6, [reward])]),
            new PlayerTargetsEffect("one", reward),
            new SkipTurnsEffect(1, Target: "one"),
            new DrawHandEffect("spells", 1),
            new InventoryLossEffect("item")
        ]);
        var players = new LocalPlayer[]
        {
            new("A", field, Alignment: "neutral", CharacterCard: a.Id, StartingSpells: 2,
                InitialCards: [lens.Id, item.Id], FieldRollRetry: new("prayer", 1),
                CombatRollRule: new(null, 2, "chosen", false)),
            new("B", field, Alignment: "neutral", CharacterCard: b.Id,
                SpellDefense: new(1, 6, [new DiceRange(6, 6)]))
        };
        var setup = new MatchSetup([], [boardSpace, new(next, "Next", [], Area: "ring")], 0, 1,
            Stats: [new("gold", "Gold", 1), new("power", "Power", 4), new("health", "Health", 4)],
            Cards: [a, b, lens, item, heal, relocate, spare, enemy, ward],
            Decks: [new("spells", [heal.Id, relocate.Id, spare.Id, spare.Id], IsPrivate: true),
                new("events", [enemy.Id])], CharacterPool: players, SpellDeck: "spells");
        var catalog = LocalMatchCatalog.Read(Package(setup));
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        var intercept = false;
        match.AcceptTurn();
        match.PlayHandCard(0);
        Choose(DecisionKind.SpellPlayer, option => option.Target?.Player == 1);
        match.AcceptSpellReaction();
        match.ConfigureRandom(intercept = true);
        match.TryResistSpell();
        Compare(current => current.ResolveRoll([1]), DiceOperation.SpellDefense);
        Compare(current => current.ResolveSpellReaction(counter: false));
        match.ConfigureRandom(intercept = false);
        match.PlayHandCard(0);
        Require(match.Decision?.Kind == DecisionKind.SpellRelocation, "Relocation spell offers a field");
        var relocated = catalog.Restore(match.Capture());
        relocated.ChooseOption(next);
        relocated.AcceptSpellReaction();
        relocated.ResolveSpellReaction(counter: false);
        Require(relocated.CurrentSpace.Id == next, "Accepted relocation after restore reaches the chosen field");
        Compare(current => current.SkipChoice());

        match.RollForMovement();
        match.MoveTo(field);
        match.ResolveSpace();
        Choose(DecisionKind.RollRetry, option => option.Id == "retry");
        var statTrial = match.Events.Count;
        Choose(DecisionKind.StatBonus, option => option.Id == "apply");
        Require(match.Events.Capture()[statTrial..].Single(entry => entry.Kind == MatchEventKind.TrialResolved).Value ==
            match.LastTableRoll, "A stat check publishes the resolved value exactly once");
        Choose(DecisionKind.RollBonus, option => option.Id == "keep");
        Choose(DecisionKind.EffectPlayerTarget, option => option.Target?.Player == 1);
        Choose(DecisionKind.SkipTurnsTarget, option => option.Target?.Player == 1);
        Choose(DecisionKind.SpellDraw, option => option.Id == "choose");
        Choose(DecisionKind.SpellKeep, _ => true);
        Choose(DecisionKind.InventoryLoss, option => option.Target?.Card == item.Id);
        Require(match.Phase == TurnPhase.End && match.ActivePlayer.Inventory.Single().Id == lens.Id &&
            match.Players[1].Stats["gold"] == 2, "All field continuations preserve their source, target and order");

        catalog = LocalMatchCatalog.Read(Package(setup with
        {
            Spaces = [boardSpace with { Effects = [], Draw = new("events", 1) }],
            CharacterPool = [players[0] with { InitialCards = [lens.Id, ward.Id] }, players[1]]
        }));
        match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(field);
        match.ResolveSpace();
        match.ResolveEncounter();
        Require(match.Decision?.Kind == DecisionKind.AutomaticVictory, "Equipment opens an optional victory");
        var victory = catalog.Restore(match.Capture());
        victory.ChooseOption(victory.Decision!.Options[0].Id);
        Require(victory.EncounterCount == 0, "Restored automatic victory removes the intended instance");
        Compare(current => current.SkipChoice());
        Choose(DecisionKind.CombatMode, option => option.CombatMode?.Card == lens.Id);
        Require(match.Decision?.Kind == DecisionKind.CombatBonus, "The weapon asks about its optional bonus");
        Compare(current => current.SkipChoice());
        Choose(DecisionKind.CombatRoll, _ => true);
        Require(match.EncounterCount == 0, "Combat finishes after restored mode, bonus and roll decisions");
        Console.WriteLine("MATCH_SNAPSHOT_SPECIALIZED_OK");
        return coverage;

        void Choose(DecisionKind kind, Func<MatchDecisionOption, bool> predicate)
        {
            Require(match.Decision?.Kind == kind, $"Expected {kind}, got {match.Decision?.Kind}");
            var option = match.Decision!.Options.First(predicate).Id;
            Compare(current => current.ChooseOption(option));
        }

        void Compare(Action<LocalMatch> action, DiceOperation? roll = null)
        {
            if (roll is not null)
            {
                Require(match.PendingRoll?.Operation == roll, $"Expected pending {roll}");
                coverage.Add($"dice/{roll}");
            }
            if (match.Decision is { } decision)
                coverage.Add($"decision/{decision.Kind}");
            var restored = catalog.Restore(MatchSnapshot.Read(match.Capture().Write()));
            restored.ConfigureRandom(intercept);
            var beginning = match.Events.Count;
            var checkpoints = new Dictionary<int, MatchSnapshot>();
            match.JournalCheckpoint += Record;
            action(match);
            match.JournalCheckpoint -= Record;
            action(restored);
            SameState(match, restored, "A specialized continuation resumes with the same state and journal");
            foreach (var entry in match.Events.Capture()[beginning..])
            {
                Require(checkpoints.Remove(entry.Position, out var snapshot), $"Specialized checkpoint for {entry.Kind}");
                var rewound = catalog.Restore(snapshot!);
                rewound.ConfigureRandom(intercept);
                rewound.Events.Restore(match.Events.Prefix(entry.Position + 1));
                rewound.ResumeCheckpoint();
                rewound.AdvanceAutomatic();
                restored.AdvanceAutomatic();
                SameState(restored, rewound, $"A specialized checkpoint resumes {entry.Kind}");
            }
            Require(checkpoints.Count == 0, "Specialized checkpoints belong to the current operation");

            void Record(int position, bool resume) =>
                checkpoints.Add(position, match.Capture(withJournal: false, resumeEffects: resume));
        }
    }

    private static void VerifyDevelopmentTools(LocalMatchCatalog catalog, ulong seed)
    {
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        match.AcceptTurn();
        var edits = new Dictionary<int, MatchSnapshot>();
        var editStart = match.Events.Count;
        match.JournalCheckpoint += (position, resume) =>
            edits.Add(position, match.Capture(withJournal: false, resumeEffects: resume));
        Require(match.DevelopmentStatuses(1).Single().Marker == "marker",
            "Developer controls use an already-published status");
        var initial = match.Players[1].Stats;
        Require(match.EditDevelopmentPlayer(1, initial, "good", new Dictionary<string, int> { ["marker"] = 3 }) &&
            match.DevelopmentStatuses(1).Single() is { Active: true, Turns: 3 } &&
            match.EditDevelopmentPlayer(1, initial, "evil", new Dictionary<string, int>()) &&
            match.Players[1].StatusCardId is null, "Status application, duration and removal update the ordinary player state");
        var originalGold = match.Players[1].Stats["gold"];
        var invalid = match.Players[1].Stats.ToDictionary();
        invalid["gold"] = -1;
        Require(!match.EditDevelopmentPlayer(1, invalid, "neutral") && match.Players[1].Stats["gold"] == originalGold,
            "An out-of-bounds development change leaves the target unchanged");
        invalid["gold"] = 8;
        Require(match.EditDevelopmentPlayer(1, invalid, "neutral") && match.Players[1].Stats["gold"] == 8 &&
            match.Players[1].Alignment == "neutral", "Development can edit a non-active character");
        var target = new DevelopmentCardTarget(Field: "field");
        var deck = "encounters";
        var card = match.DevelopmentCards(target, copy: false).First().Id!;
        Require(match.AddDevelopmentCard(target, card, copy: false) &&
            match.Decks.Single(entry => entry.Id == deck).Remaining == 1, "Adding to an empty field takes real stock");
        Require(match.AddDevelopmentCard(target, card, copy: true) &&
            match.Decks.Single(entry => entry.Id == deck).Remaining == 1, "Adding an extra copy preserves stock");
        var field = match.ViewFor(match.Controller).Stacks["field"];
        Require(field.Count == 2 && field[0].Instance != field[1].Instance &&
            match.RemoveDevelopmentCard(target, field[0].Instance!.Value, isSpell: false) &&
            match.ViewFor(match.Controller).Stacks["field"].Single().Instance == field[1].Instance,
            "Removing a field card uses the selected instance");
        var journal = match.Events.Capture()[editStart..];
        Require(journal[0].Steps is [{ Kind: MatchEventKind.DevelopmentAlignment }, { Kind: MatchEventKind.DevelopmentStatus }] &&
            journal.Select(entry => entry.Position).SequenceEqual(edits.Keys),
            "Each DEV edit has a checkpoint, with a multi-property edit recorded atomically");
        foreach (var entry in journal)
        {
            var checkpoint = edits[entry.Position];
            var rewound = catalog.Restore(checkpoint);
            Require(checkpoint.Write().SequenceEqual(rewound.Capture(withJournal: false).Write()),
                $"The DEV journal can restore {entry.Kind}");
        }
        match.MarkDevelopmentUsed();
        var restored = catalog.Restore(match.Capture());
        SameState(match, restored, "Development mutations survive the shared save");

        var testMatch = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        testMatch.AcceptTurn();
        Require(testMatch.DevelopmentMove(1, "field", explore: true) &&
            testMatch.Controller == 1 && testMatch.Decision?.Kind == DecisionKind.OptionalAction &&
            testMatch.Players[0].Stats["gold"] == 1, "Off-turn exploration gives the field decision to the moved player");
        var resumed = catalog.Restore(testMatch.Capture());
        foreach (var current in new[] { testMatch, resumed })
        {
            current.Execute(current.ViewFor(1).Actions.Single(action => action.Kind == MatchIntent.Skip));
            while (current.ActivePlayerIndex == 1)
            {
                var actions = current.ViewFor(current.Controller).Actions;
                current.Execute(actions.First(action => action.Kind is MatchIntent.Choose or MatchIntent.Encounter));
            }
            Require(current.Phase == TurnPhase.Roll && current.Players[1].Stats["gold"] == 7 &&
                current.Players[0].Stats["gold"] == 1 && current.Events.CompletedTurns == 0,
                "The field effects persist and the suspended ordinary turn returns without ending a turn");
        }
        SameState(testMatch, resumed, "A save restores the original turn after an off-turn field decision");

        Require(match.DevelopmentMove(1, "field", explore: false) && match.Phase == TurnPhase.Roll,
            "Repositioning a non-active player leaves turn authority intact");
        Require(match.DevelopmentMove(match.ActivePlayerIndex, "field", explore: true) &&
            match.Decision?.Kind == DecisionKind.OptionalAction && match.ActivePlayer.Stats["gold"] == 3,
            "Moving and exploring runs the ordinary field once");
    }

    private static void VerifyDevelopmentDependencies(MatchSetup setup, ulong seed)
    {
        var field = setup.Spaces.Single();
        var catalog = LocalMatchCatalog.Read(Package(setup with
        {
            Cards = setup.Cards!.Select(card => card.Id == "item" ? card with
                { OwnedBonuses = new Dictionary<string, int> { ["power"] = 2 } } : card).ToArray(),
            Spaces =
            [
                field with
                {
                    Links = [new("field", "forward"), new("next", "direct", RequiredCards: ["item"], Roll: 1)],
                    Effects = [new TradeEffect("gold", 1, "power", 1, Repeat: true, RequireFirstExchange: true)]
                },
                new("next", "Next", [])
            ]
        }));
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        match.AcceptTurn();
        Require(match.ActivePlayer.Stats["power"] == 7, "Equipment applies its owned bonus");
        match.ConfigureRandom(true);
        match.RollForMovement();
        match.ResolveRoll([1]);
        Require(match.Destinations.Any(space => space.Id == "next"), "The item permits its dependent route");
        var target = new DevelopmentCardTarget(Player: 0);
        var item = match.ViewFor(0).Players[0].Inventory.Single();
        Require(match.RemoveDevelopmentCard(target, item.Instance!.Value, isSpell: false) &&
            match.ActivePlayer.Stats["power"] == 5 && match.Destinations.All(space => space.Id != "next"),
            "Removing the exact item removes the bonus and invalidates the already offered route");
        Require(match.Events.Capture().Any(entry => entry.Kind == MatchEventKind.Lost ||
            entry.Steps?.Any(step => step.Kind == MatchEventKind.Lost) == true), "Equipment removal is journalled");
        SameState(match, catalog.Restore(MatchSnapshot.Read(match.Capture().Write())), "Edited routes survive saving");
        match.MoveTo("field");
        match.ResolveSpace();
        Require(match.Decision is { Kind: DecisionKind.StatExchange, Optional: false }, "The mandatory exchange is pending");
        var invalid = match.ActivePlayer.Stats.ToDictionary();
        invalid["gold"] = 0;
        var before = match.Capture().Write();
        var journalStart = match.Events.Count;
        var exchangeCheckpoints = new Dictionary<int, byte[]>();
        match.JournalCheckpoint += (position, resume) => exchangeCheckpoints.Add(position,
            match.Capture(withJournal: false, resumeEffects: resume).Write());
        Require(!match.EditDevelopmentPlayer(0, invalid, "good") && before.SequenceEqual(match.Capture().Write()),
            "An edit cannot leave a mandatory exchange without legal answers");
        Require(exchangeCheckpoints.Count == 0, "A rejected edit leaves no history checkpoint");
        match.ChooseOption("exchange");
        Require(match.ActivePlayer.Stats["gold"] == 0 && match.ActivePlayer.Stats["power"] == 6,
            "The original exchange remains valid after the rejected edit");
        var exchange = match.Events.Capture()[journalStart..].Single();
        Require(exchange.Kind == MatchEventKind.Transaction && exchange.Steps is
            [{ Kind: MatchEventKind.StatChanged, Stat: "gold", Value: -1 },
             { Kind: MatchEventKind.StatChanged, Stat: "power", Value: 1 }] &&
            exchangeCheckpoints.Keys.SequenceEqual([exchange.Position]),
            "Payment and reward share a single journal entry and checkpoint");
        var restoredExchange = catalog.Restore(MatchSnapshot.Read(exchangeCheckpoints[exchange.Position]));
        restoredExchange.ConfigureRandom(true);
        Require(restoredExchange.ActivePlayer.Stats["gold"] == 0 && restoredExchange.ActivePlayer.Stats["power"] == 6,
            "The exchange checkpoint contains both changes");
        restoredExchange.Events.Restore(match.Events.Prefix(exchange.Position + 1));
        restoredExchange.ResumeCheckpoint();
        restoredExchange.AdvanceAutomatic();
        match.AdvanceAutomatic();
        SameState(match, restoredExchange, "Restoring the exchange does not charge or grant the reward again");

        catalog = LocalMatchCatalog.Read(Package(setup with
        {
            Spaces = [field with
            {
                Effects = [new TimedStatusEffect("marker", 2, ["use_spells"])]
            }]
        }));
        match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        match.AcceptTurn();
        match.PlayHandCard(0);
        match.AcceptSpellReaction();
        var reaction = new DevelopmentCardTarget(Player: 1);
        var counter = match.ViewFor(1).Players[1].Hand.Single();
        Require(!match.RemoveDevelopmentCard(reaction, counter.Instance!.Value, isSpell: true) &&
            match.ViewFor(1).Actions.Any(action => action.Kind == MatchIntent.Counter),
            "The reacting hand stays intact while the counter is pending");
        Require(match.EditDevelopmentPlayer(1, match.Players[1].Stats, "evil", new Dictionary<string, int> { ["marker"] = 2 }) &&
            match.ViewFor(1).Actions.All(action => action.Kind != MatchIntent.Counter) &&
            match.Controller == 1, "A live restriction changes the reaction options without changing the responder");
        var restored = catalog.Restore(MatchSnapshot.Read(match.Capture().Write()));
        foreach (var current in new[] { match, restored })
        {
            Require(current.EditDevelopmentPlayer(1, current.Players[1].Stats, "evil", new Dictionary<string, int>()) &&
                current.ViewFor(1).Actions.Any(action => action.Kind == MatchIntent.Counter),
                "Removing the restriction restores the original counter");
            current.ResolveSpellReaction(counter: true);
        }
        SameState(match, restored, "A reaction edited in DEV continues identically after a save");
        Console.WriteLine("MATCH_DEV_DEPENDENCIES_OK");
    }

    private static void VerifyPendingStartup(LocalMatchCatalog catalog)
    {
        var draft = catalog.CreateDraft();
        for (var i = 0; i < draft.Slots.Count; i++)
            draft.SelectCharacter(draft.Slots[i].Id, draft.Characters[i]);

        var match = catalog.CreateMatch(draft, deferStarting: true);
        match.ConfigureRandom(true);
        match.StartInitialization();
        Require(match.Starting && match.PendingDraw is { Operation: CardSelectionOperation.FirstPlayer } &&
            match.DrawOptions.Count == 2, "The startup choice uses the configured seats");
        var restored = catalog.Restore(match.Capture());
        restored.ConfigureRandom(true);
        restored.ResolveDraw([1]);
        Require(restored.Starting && restored.ActivePlayerIndex == 1 &&
            restored.PendingDraw is { Operation: CardSelectionOperation.Deck, Player: 0, Count: 1 },
            "The ordinary initial deal follows the chosen starting player");
        var pendingDeal = catalog.Restore(restored.Capture());
        var chosen = pendingDeal.DrawOptions.Single(option => option.Face.Id == "counter");
        pendingDeal.ResolveDraw([chosen.Id]);
        Require(!pendingDeal.Starting && pendingDeal.Phase == TurnPhase.Handoff && pendingDeal.Controller == 1 &&
            pendingDeal.ViewFor(1, reveal: true).Players[0].Hand.Single().Id == "counter" &&
            pendingDeal.ViewFor(1, reveal: true).Players[1].Hand.Single().Id == "opening",
            "A restored initial deal consumes real cards and reaches the ordinary handoff");
    }

    private static void VerifyPendingRoll(LocalMatchCatalog catalog, ulong seed)
    {
        var normal = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        var controlled = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        normal.AcceptTurn();
        normal.RollForMovement();
        controlled.AcceptTurn();
        controlled.ConfigureRandom(true);
        controlled.RollForMovement();
        Require(controlled.PendingRoll is { Count: 1, Sides: 6, Operation: DiceOperation.Movement } &&
            controlled.Phase == TurnPhase.Roll && controlled.LastRoll is null, "Movement waits before consuming a result");

        var snapshot = MatchSnapshot.Read(controlled.Capture().Write());
        RejectChanged(catalog, snapshot, state => state["dice"]!["pending"]!["sides"] = 8);
        RejectChanged(catalog, snapshot, state => state["dice"]!["pending"]!["source"] = "unknown-field");
        RejectChanged(catalog, snapshot, state => state["effects"]!["pending"]![0]!["effect"]!["type"] = "advanceTurn");
        var resumed = catalog.Restore(snapshot);
        resumed.ResolveRoll(null);
        SameState(normal, resumed, "Normal option consumes the original random stream once");
        controlled.ResolveRoll([2]);
        Require(controlled.LastRoll == 2, "Manual movement result uses the ordinary movement logic");
        controlled.MoveTo("field");
        controlled.ResolveSpace();
        controlled.ChooseOption("apply");
        Require(controlled.PendingRoll is { Operation: DiceOperation.Table, Count: 2 } &&
            controlled.ActivePlayer.Stats["gold"] == 3, "Table waits for both dice after its preceding effect");
        resumed = catalog.Restore(MatchSnapshot.Read(controlled.Capture().Write()));
        resumed.ResolveRoll([1, 6]);
        Require(resumed.LastTableRoll == 7 && resumed.ActivePlayer.Stats["gold"] == 10 &&
            resumed.EncounterCount == 2, "The restored table resumes its remaining effects once");

        controlled.ResolveRoll([1, 6]);
        Require(controlled.PendingDraw is { Count: 2 } && controlled.EncounterCount == 0 &&
            controlled.Decks.Single(deck => deck.Id == "encounters").Remaining == 2,
            "The field waits for both cards before changing the deck");
        var selectedCards = controlled.DrawOptions.Reverse().Select(option => option.Id).ToArray();
        var firstCard = controlled.DrawOptions.Last().Face.Id;
        var beforeDraw = MatchSnapshot.Read(controlled.Capture().Write());
        RejectChanged(catalog, beforeDraw, state => state["pendingDraw"]!["count"] = 1);
        RejectChanged(catalog, beforeDraw, state => state["pendingDraw"]!["player"] = 1);
        var chosen = catalog.Restore(beforeDraw);
        chosen.ResolveDraw(selectedCards);
        Require(chosen.NextEncounter?.Id == firstCard && chosen.EncounterCount == 2 &&
            chosen.Decks.Single(deck => deck.Id == "encounters").Remaining == 0,
            "The selected order consumes the two available cards without making copies");
        controlled.ResolveDraw(null);
        SameState(resumed, controlled, "Normal draw from a pending selection uses the original deck order");
    }

    private static void VerifySaveStore(MatchSnapshot snapshot)
    {
        var directory = Directory.CreateTempSubdirectory("mm-save-test-");
        var store = new MatchSaveStore(directory.FullName);
        var match = Guid.NewGuid();
        var otherMatch = Guid.NewGuid();
        var manual = Guid.NewGuid();
        var time = DateTimeOffset.UtcNow;
        MatchSave SaveAs(Guid id, SaveKind kind, int second = 0) => new(new(
            id, match, "Próba", "Partia próbna", time.AddSeconds(second), TimeSpan.FromSeconds(30), 2,
            snapshot.Players.ToArray(), ["Traveller", "Watcher"], [], kind, false, null, "", 1, [0, 3], 0, ""), snapshot);

        store.Write(SaveAs(manual, SaveKind.Manual));
        store.Write(SaveAs(match, SaveKind.Quick));
        var otherSave = SaveAs(Guid.NewGuid(), SaveKind.Automatic);
        store.Write(otherSave with { Info = otherSave.Info with { MatchId = otherMatch } }, 5);
        for (var turn = 1; turn <= 7; turn++)
            store.Write(SaveAs(Guid.NewGuid(), SaveKind.Automatic, turn), 5);
        Require(store.List().Count == 8 && store.List().First().Info?.SavedAt == time.AddSeconds(7) &&
            store.Read(otherSave.Info.Id).Info.MatchId == otherMatch,
            "Auto-save rotation retains five for the match and leaves other matches, manual, and quick entries");
        var reopened = new MatchSaveStore(directory.FullName);
        reopened.Rename(manual, "Zmieniona nazwa");
        Require(reopened.Read(manual).Info.Name == "Zmieniona nazwa" &&
            reopened.Read(manual).Snapshot.Write().SequenceEqual(snapshot.Write()), "Rename preserves the past state");
        var manualFile = Path.Combine(directory.FullName, manual.ToString("N") + ".mmsave");
        var savedBytes = File.ReadAllBytes(manualFile);
        var overwrite = SaveAs(manual, SaveKind.Manual, 8);
        try
        {
            reopened.Write(overwrite with { Info = overwrite.Info with { AddOns = [new string('a', 262144)] } });
            throw new InvalidOperationException("An oversized header was written.");
        }
        catch (InvalidDataException)
        {
        }
        Require(File.ReadAllBytes(manualFile).SequenceEqual(savedBytes) && !directory.EnumerateFiles("*.tmp").Any(),
            "A rejected write preserves the previous file byte for byte and removes its temporary file");

        if (!OperatingSystem.IsWindows() && Environment.UserName != "root")
        {
            var mode = File.GetUnixFileMode(directory.FullName);
            var failed = false;
            try
            {
                File.SetUnixFileMode(directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                reopened.Write(overwrite);
            }
            catch (UnauthorizedAccessException)
            {
                failed = true;
            }
            finally
            {
                File.SetUnixFileMode(directory.FullName, mode);
            }
            Require(failed && File.ReadAllBytes(manualFile).SequenceEqual(savedBytes),
                "An I/O failure during overwrite preserves the previous file");
        }

        var quickFile = Path.Combine(directory.FullName, match.ToString("N") + ".mmsave");
        var original = File.ReadAllBytes(quickFile);
        var unsupported = original.ToArray();
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(unsupported.AsSpan(4, 4), int.MaxValue);
        File.WriteAllBytes(quickFile, unsupported);
        var listing = reopened.List().Single(entry => entry.Id == match);
        Require(listing.Info is null && listing.Error == "Nieobsługiwana wersja pliku zapisu.",
            "The metadata reader rejects an unsupported container version");
        RequireInvalidSave("Nieobsługiwana wersja pliku zapisu.");

        var length = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(8, 4));
        var header = JsonNode.Parse(original.AsSpan(12, length))!.AsObject();
        header["stateVersion"] = int.MaxValue;
        var revisedHeader = JsonSerializer.SerializeToUtf8Bytes(header);
        using (var stream = File.Create(quickFile))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(original, 0, 8);
            writer.Write(revisedHeader.Length);
            writer.Write(revisedHeader);
            writer.Write(original.AsSpan(12 + length));
        }
        RequireInvalidSave("Nieobsługiwana wersja stanu rozgrywki.");
        original[^1] ^= 255;
        File.WriteAllBytes(quickFile, original);
        RequireInvalidSave("Zawartość zapisu jest uszkodzona.");
        reopened.Delete(match);
        Require(reopened.List().All(item => item.Id != match), "Delete removes only the selected save");
        directory.Delete(recursive: true);

        void RequireInvalidSave(string message)
        {
            try
            {
                reopened.Read(match);
                throw new InvalidOperationException("An invalid save was accepted.");
            }
            catch (InvalidDataException error) when (error.Message == message)
            {
            }
        }
    }

    private static void VerifyReactionHistory(MatchSetup setup)
    {
        var third = new CardSetup("third-character", "Third character");
        var players = setup.CharacterPool!;
        var catalog = LocalMatchCatalog.Read(Package(setup with
        {
            Cards = [.. setup.Cards!, third],
            CharacterPool = [.. players, players[1] with { Name = "C", CharacterCard = third.Id, StartingSpells = 0 }]
        }));
        var seed = Enumerable.Range(0, 64).Select(value => (ulong)value).First(value => new MatchRandom(value).Next(3) == 0);
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        match.AcceptTurn();
        var caster = match.ActivePlayerIndex;
        var first = (caster + 1) % 3;
        var last = (caster + 2) % 3;
        var history = new MatchHistory(32 * 1024);
        match.JournalCheckpoint += (position, resume) =>
            history.Add(position, match.Capture(withJournal: false, resumeEffects: resume), TimeSpan.Zero, match.Controller);

        match.PlayHandCard(0);
        match.AcceptSpellReaction();
        Pass(match);
        var firstPass = match.Events.Capture()[^1];
        Require(firstPass is { Kind: MatchEventKind.SpellPassed } && firstPass.Player == first &&
            match.Controller == last && !match.HasAcceptedReaction && history.Contains(firstPass.Position),
            "Passing records who reacted and transfers control before taking the checkpoint");
        var repeated = RestoreStep(firstPass.Position);
        SameState(repeated, match, "The first pass restores the next player's pending reaction");
        Require(repeated.ViewFor(first).Actions.Count == 0, "The previous player cannot answer again");

        match.AcceptSpellReaction();
        Pass(match);
        var lastPass = match.Events.Capture().Single(entry => entry.Kind == MatchEventKind.SpellPassed && entry.Player == last);
        Require(history.Contains(lastPass.Position), "The final pass has its own checkpoint before the spell effect");
        var beforeOutcome = RestoreStep(lastPass.Position);
        Require(beforeOutcome.Phase == TurnPhase.Roll && beforeOutcome.Controller == caster &&
            beforeOutcome.ActivePlayer.Stats["gold"] == 1, "The final pass saves the pending outcome");
        beforeOutcome.ResumeCheckpoint();
        SameState(beforeOutcome, match, "Resuming the final pass executes the spell once");

        repeated.AcceptSpellReaction();
        Pass(repeated);
        SameState(repeated, match, "Replaying the next reaction produces the same events and state");

        LocalMatch RestoreStep(int position)
        {
            var candidate = catalog.Restore(history.Read(position).Snapshot);
            candidate.Events.Restore(match.Events.Prefix(position + 1));
            return candidate;
        }

        static void Pass(LocalMatch current) =>
            current.Execute(current.ViewFor(current.Controller).Actions.Single(action => action.Kind == MatchIntent.PassReaction));
    }

    private static void VerifyPlannedReactionHistory(MatchSetup setup, ulong seed)
    {
        var catalog = LocalMatchCatalog.Read(Package(setup with
        {
            Spaces = [setup.Spaces[0] with { Effects = [], Draw = null }]
        }));
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        match.AcceptTurn();
        var caster = match.ActivePlayerIndex;
        var defender = 1 - caster;
        var opening = match.ViewFor(caster).PlanOffers;
        Require(match.AddPlan(caster, opening.Single(offer => offer.Operation == PlanOperation.PlaySpell)) &&
            match.AddPlan(caster, opening.Single(offer => offer.Operation == PlanOperation.Trade)),
            "Queue a spell followed by a trade during the next opening window");
        EndTurn();
        match.AcceptTurn();
        Require(match.AddPlan(defender, match.ViewFor(defender).PlanOffers.Single(offer => offer.Operation == PlanOperation.Counter)),
            "Queue a counter that refers to the defender's hand instance");
        EndTurn();

        var history = new MatchHistory(32 * 1024);
        match.JournalCheckpoint += (position, resume) =>
            history.Add(position, match.Capture(withJournal: false, resumeEffects: resume), TimeSpan.Zero, match.Controller);
        var openingStart = match.Events.Count;
        match.AcceptTurn();
        var reaction = match.Capture();
        var openingEvents = match.Events.Capture()[openingStart..];
        Require(openingEvents.Select(entry => entry.Kind).SequenceEqual(
            [MatchEventKind.TurnStarted, MatchEventKind.PlanExecuted, MatchEventKind.Played, MatchEventKind.PlanCancelled]) &&
            openingEvents[^1].Value == (long)PlanCancellation.WindowPassed &&
            match.Phase == TurnPhase.SpellReaction && match.Controller == defender,
            "A planned spell enters the reaction and closes the opening trade window");
        Require(match.Events.Since(defender, openingStart).All(entry =>
            entry.Kind is not (MatchEventKind.PlanExecuted or MatchEventKind.PlanCancelled)),
            "The reacting player cannot see the caster's plans");

        match.AcceptSpellReaction();
        Require(match.Phase == TurnPhase.Roll && match.Controller == caster &&
            match.Players[caster].Inventory.Count == 1 && match.Players[caster].Stats["gold"] == 1 &&
            match.Decks.Single(deck => deck.Id == "spells").Discarded == 2,
            "The planned counter spends both spells and the cancelled trade leaves the item intact");
        foreach (var entry in openingEvents)
        {
            var resumed = Resume(entry);
            Require(resumed.Capture().Write().SequenceEqual(reaction.Write()),
                $"Resuming {entry.Kind} reproduces the pending reaction and opening journal");
            resumed.AcceptSpellReaction();
            SameState(resumed, match, $"The counter after resuming {entry.Kind} executes once");
        }

        foreach (var entry in match.Events.Capture().Skip(openingStart + openingEvents.Length))
            SameState(Resume(entry), match, $"Resuming the defender's {entry.Kind} reproduces the counter");

        LocalMatch Resume(MatchEvent entry)
        {
            var restored = catalog.Restore(history.Read(entry.Position).Snapshot);
            restored.Events.Restore(match.Events.Prefix(entry.Position + 1));
            restored.ResumeCheckpoint();
            return restored;
        }

        void EndTurn()
        {
            match.RollForMovement();
            match.MoveTo(setup.Spaces[0].Id);
            match.ResolveSpace();
            match.EndTurn();
        }
    }

    private static void VerifyHistory(LocalMatchCatalog catalog, ulong seed)
    {
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        var history = new MatchHistory(16 * 1024);
        var board = "field";
        match.JournalCheckpoint += (position, resume) =>
            history.Add(position, match.Capture(withJournal: false, resumeEffects: resume), TimeSpan.Zero, 0);
        match.AcceptTurn();
        match.RollForMovement();
        var rollIndex = match.Events.Count - 1;
        match.MoveTo(board);
        var moveIndex = match.Events.Count - 1;
        match.ResolveSpace();
        var firstStatIndex = match.Events.Count - 1;
        match.ChooseOption("apply");
        Require(history.Contains(rollIndex) && history.Contains(moveIndex) && history.Contains(firstStatIndex),
            "Roll, move and the intermediate statistic change have distinct checkpoints");
        var onRoll = catalog.Restore(history.Read(rollIndex).Snapshot);
        var onMove = catalog.Restore(history.Read(moveIndex).Snapshot);
        var onStat = catalog.Restore(history.Read(firstStatIndex).Snapshot);
        Require(onRoll.Phase == TurnPhase.Move && onMove.Phase == TurnPhase.Resolve &&
            onStat.ActivePlayer.Stats["gold"] == 3 && onStat.Events.Count == 0,
            "History states are distinct and share the journal externally");
        onStat.Events.Restore(match.Events.Prefix(firstStatIndex + 1));
        onStat.ResumeCheckpoint();
        Require(onStat.Decision is not null, "Restoring inside an effect reaches the next decision");
        onStat.SkipChoice();
        Require(onStat.ActivePlayer.Stats["gold"] == 7, "The new branch does not repeat earlier effects");
        history.Truncate(firstStatIndex);
        Require(!history.Contains(match.Events.Count - 1) && history.Contains(firstStatIndex), "Truncate only the future");
        var small = new MatchHistory(1);
        small.Add(0, match.Capture(withJournal: false), TimeSpan.Zero, 0);
        Require(small.RetainedBytes == 0, "An oversized snapshot is dropped");

        var snapshot = match.Capture(withJournal: false);
        var bounded = new MatchHistory(128 * 1024);
        var heapBefore = GC.GetTotalMemory(forceFullCollection: true);
        var timer = Stopwatch.StartNew();
        for (var index = 0; index < 512; index++)
            bounded.Add(index, snapshot, TimeSpan.Zero, 0);
        var creation = timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        for (var index = 0; index < 32; index++)
            _ = catalog.Restore(bounded.Read(511).Snapshot);
        var restoration = timer.Elapsed.TotalMilliseconds;
        var heapRetained = GC.GetTotalMemory(forceFullCollection: true) - heapBefore;
        Require(bounded.RetainedBytes <= 128 * 1024 && !bounded.Contains(0) && bounded.Contains(511),
            "Oldest snapshots are evicted by cost");
        var accounted = bounded.RetainedBytes;
        bounded.Clear();
        var heapCleared = GC.GetTotalMemory(forceFullCollection: true) - heapBefore;
        Require(bounded.RetainedBytes == 0 && !bounded.Contains(511), "Disabling releases history");
        Console.WriteLine($"MATCH_HISTORY_MEASURE add512_ms={creation:F1} restore32_ms={restoration:F1} " +
            $"accounted_bytes={accounted} heap_delta_bytes={heapRetained} cleared_delta_bytes={heapCleared}");
    }

    private static void VerifyCollectionBeforeArrival(MatchSetup setup, ulong seed)
    {
        const string destination = "destination";
        var card = new CardSetup("relocating-item", "Relocating item", Collect: true, Effects:
            [new RelocateEffect(destination, false, OnArrival: [new ChangeStatEffect("gold", 2)])]);
        var catalog = LocalMatchCatalog.Read(Package(setup with
        {
            Spaces = [setup.Spaces[0] with { Draw = new("encounters", 1), Effects = [] },
                new BoardSpace(destination, "Destination", [])],
            Cards = [.. setup.Cards!, card],
            Decks = setup.Decks!.Select(deck => deck.Id == "encounters" ? deck with { Cards = [card.Id] } : deck).ToArray()
        }));
        var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(seed));
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(match.CurrentSpace.Id);
        match.ResolveSpace();

        var checkpoints = new Dictionary<int, MatchSnapshot>();
        match.JournalCheckpoint += (position, resume) => checkpoints.Add(position,
            match.Capture(withJournal: false, resumeEffects: resume));
        var start = match.Events.Count;
        match.ResolveEncounter();
        var steps = match.Events.Capture()[start..];
        Require(steps.Select(entry => entry.Kind).SequenceEqual(
            [MatchEventKind.Collected, MatchEventKind.Moved, MatchEventKind.StatChanged]),
            "Collecting a relocating card, arriving and applying its reward are separate journal steps");
        var originalSpace = setup.Spaces[0].Id;
        var player = match.ActivePlayerIndex;
        var originalGold = match.ActivePlayer.Stats["gold"] - 2;
        foreach (var entry in steps)
        {
            Require(checkpoints.ContainsKey(entry.Position), $"{entry.Kind} has its own checkpoint");
            var restored = catalog.Restore(checkpoints[entry.Position]);
            Require(restored.Players[player].Inventory.Any(item => item.Id == card.Id) &&
                restored.CurrentSpace.Id == (entry.Kind == MatchEventKind.Collected ? originalSpace : destination) &&
                restored.ActivePlayer.Stats["gold"] == originalGold + (entry.Kind == MatchEventKind.StatChanged ? 2 : 0),
                $"The checkpoint state ends exactly after {entry.Kind}");
            restored.Events.Restore(match.Events.Prefix(entry.Position + 1));
            restored.ResumeCheckpoint();
            SameState(match, restored, $"Restoring {entry.Kind} finishes the relocation once");
        }
    }

    public static void VerifyPublishedJournal(string path)
    {
        var catalog = LocalMatchCatalog.Read(File.ReadAllText(path));
        var match = catalog.CreateMatch(catalog.CharacterIds.Take(6).ToArray(), new MatchRandom(1834));
        var recorded = new Dictionary<int, byte[]>();
        var checkpoints = 0;
        var beginning = match.Events.Count;
        match.JournalCheckpoint += (position, resume) =>
            recorded.Add(position, match.Capture(withJournal: false, resumeEffects: resume).Write());

        for (var step = 0; step < 600; step++)
        {
            var start = match.Events.Count;
            if (match.Phase == TurnPhase.Handoff)
            {
                match.AcceptTurn();
                match.AdvanceAutomatic();
            }
            else if (match.Phase == TurnPhase.Finished)
                break;
            else if (match.Phase == TurnPhase.SpellReaction && !match.HasAcceptedReaction)
                match.AcceptSpellReaction();
            else
            {
                var actions = match.ViewFor(match.Controller).Actions;
                var next = actions.FirstOrDefault(action => action.Kind is MatchIntent.Play or MatchIntent.Counter or MatchIntent.Explore)
                    ?? actions.First();
                match.Execute(next);
            }
            foreach (var entry in match.Events.Capture()[start..])
            {
                Require(recorded.Remove(entry.Position, out var snapshot),
                    $"Missing checkpoint {entry.Position} ({entry.Kind})");
                var restored = catalog.Restore(MatchSnapshot.Read(snapshot!));
                Require(snapshot!.SequenceEqual(restored.Capture(withJournal: false).Write()),
                    $"Checkpoint {entry.Position} of the published game round-trips");
                restored.Events.Restore(match.Events.Prefix(entry.Position + 1));
                restored.ResumeCheckpoint();
                restored.AdvanceAutomatic();
                SameState(match, restored, $"Natural play resumes checkpoint {entry.Position} ({entry.Kind})");
                checkpoints++;
            }
            Require(recorded.Count == 0, "Checkpoints belong to the current operation");
        }

        Console.WriteLine($"PUBLISHED_JOURNAL_OK steps={match.Events.Count - beginning} captures={checkpoints}");
    }

    private static string Package(MatchSetup setup) => JsonSerializer.Serialize(new
    {
        formatVersion = 2, catalogVersion = 1, revision = 1, setup, diagnostics = Array.Empty<object>()
    }, MatchSetupJson.Options);

    public static void VerifyProcessRestart(string directory, bool resume)
    {
        var players = new[] { new CardSetup("seat-a", "Seat A"), new CardSetup("seat-b", "Seat B") };
        var spells = Enumerable.Range(0, 4).Select(index => new CardSetup($"spell-{index}", $"Spell {index}",
            Effects: [new ChangeStatEffect("gold", index + 1)])).ToArray();
        var field = new BoardSpace("field", "Field", [new("field", "forward")],
            Effects: [new DrawHandEffect("spells", 2), new RollTableEffect(
                [new(1, 3, [new ChangeStatEffect("gold", 1)]), new(4, 6, [new ChangeStatEffect("gold", 2)])])]);
        var setup = new MatchSetup([], [field], 0, 1, Stats: [new("gold", "Gold", 1)],
            Cards: [.. players, .. spells],
            Decks: [new("spells", spells.Select(card => card.Id).ToArray(), Shuffle: true, IsPrivate: true, RecycleDiscarded: true)],
            CharacterPool: players.Select(player => new LocalPlayer(player.Name, field.Id,
                Alignment: "neutral", CharacterCard: player.Id, StartingSpells: 2)).ToArray(), SpellDeck: "spells");
        var catalog = LocalMatchCatalog.Read(Package(setup));
        var initialPath = Path.Combine(directory, "before-recycle.json");
        var resultPath = Path.Combine(directory, "after-recycle.json");

        LocalMatch match;
        if (resume)
            match = catalog.Restore(MatchSnapshot.Read(File.ReadAllBytes(initialPath)));
        else
        {
            Directory.CreateDirectory(directory);
            match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(868UL));
            match.AcceptTurn();
            match.PlayHandCard(0);
            match.PlayHandCard(0);
            Require(match.Decks.Single() is { Remaining: 0, Discarded: 2 },
                "Both available spells are ready to be recycled");
            var initial = match.Capture();
            File.WriteAllBytes(initialPath, initial.Write());
            var intercepted = catalog.Restore(initial);
            intercepted.RollForMovement();
            intercepted.MoveTo(field.Id);
            intercepted.ConfigureRandom(true);
            intercepted.ResolveSpace();
            Require(intercepted.PendingDraw is { Count: 2 } && intercepted.DrawOptions.Count == 2 &&
                intercepted.DrawOptions.All(option => option.Recycled), "DEV offers the recycled cards as a two-card draw");
            SnapshotMatrixChecks.CompareRandomResult(intercepted, intercepted.Capture().Write(), catalog, "recycled spells");
            Console.WriteLine("MATCH_DEV_RECYCLED_DRAW_OK");
        }

        var initialPlayer = match.ActivePlayerIndex;
        match.RollForMovement();
        match.MoveTo(field.Id);
        match.ResolveSpace();
        Require(match.Decks.Single() is { Remaining: 0, Discarded: 0 } &&
            match.ViewFor(initialPlayer, reveal: true).Players[initialPlayer].Hand.Count == 2,
            "A recycle shuffles and deals the discarded cards");
        match.EndTurn();
        match.AcceptTurn();
        match.PlayHandCard(0);
        match.RollForMovement();
        match.MoveTo(field.Id);
        match.ResolveSpace();
        var result = match.Capture().Write();
        if (resume)
            Require(File.ReadAllBytes(resultPath).SequenceEqual(result),
                "The new process reproduces the order, dice, statistics and journal after recycling");
        else
            File.WriteAllBytes(resultPath, result);
        Console.WriteLine(resume ? "MATCH_SNAPSHOT_PROCESS_RESTART_OK" : "MATCH_SNAPSHOT_PROCESS_REFERENCE_OK");
    }

    public static void MeasureLongHistory()
    {
        const int turns = 360;
        const long budget = 128L * 1024 * 1024;
        var roster = Enumerable.Range(0, 6).Select(index => new CardSetup($"seat-{index}", $"Seat {index}")).ToArray();
        var spells = Enumerable.Range(0, 32).Select(index => new CardSetup($"spell-for-history-{index}",
            $"Spell {index}", HandTiming: HandTiming.AfterEncounter)).ToArray();
        var events = Enumerable.Range(0, 200).Select(index => new CardSetup($"event-for-history-{index}",
            $"Event {index}", Effects: [new ChangeStatEffect("gold", 2)])).ToArray();
        var catalog = LocalMatchCatalog.Read(Package(new MatchSetup([],
            [new BoardSpace("loop", "Loop", [new("loop", "forward")], Draw: new("events", 1))],
            0, 1, Stats: [new("gold", "Gold", 1)],
            Cards: [.. roster, .. spells, .. events], SpellDeck: "spells",
            Decks: [new("events", Enumerable.Repeat(events.Select(card => card.Id), 3).SelectMany(ids => ids).ToArray(),
                Shuffle: true, RecycleDiscarded: true),
                new("spells", Enumerable.Repeat(spells.Select(card => card.Id), 6).SelectMany(ids => ids).ToArray(),
                    IsPrivate: true, Shuffle: true, RecycleDiscarded: true)],
            CharacterPool: roster.Select(card => new LocalPlayer(card.Name, "loop", Alignment: "neutral",
                CharacterCard: card.Id, StartingSpells: 24)).ToArray())));
        var warmup = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(804));
        var warmupHistory = new MatchHistory(budget);
        warmup.JournalCheckpoint += (position, resume) =>
            warmupHistory.Add(position, warmup.Capture(withJournal: false, resumeEffects: resume), TimeSpan.Zero, warmup.Controller);
        for (var i = 0; i < 6; i++)
            RunTurn(warmup);
        var checkpoint = warmup.Events.Count - 1;
        Restore(warmup, warmupHistory, checkpoint);
        warmupHistory.Clear();

        using var process = Process.GetCurrentProcess();
        var plain = Measure("off", budget);
        SameState(plain, Measure("recorded", budget), "History capture preserves the ordinary match");
        SameState(plain, Measure("evicting", 1024 * 1024), "History eviction preserves the ordinary match");
        Console.WriteLine("MATCH_LONG_HISTORY_OK");

        LocalMatch Measure(string mode, long limit)
        {
            var match = catalog.CreateMatch(catalog.CharacterIds, new MatchRandom(804));
            var history = new MatchHistory(limit);
            for (var i = 0; i < 6; i++)
                RunTurn(match);
            var first = match.Events.Count;
            if (mode != "off")
                match.JournalCheckpoint += Record;

            var before = ReadMemory();
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var elapsed = Stopwatch.StartNew();
            for (var i = 0; i < turns; i++)
                RunTurn(match);
            elapsed.Stop();
            var recordAllocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            var after = ReadMemory();
            var steps = match.Events.Count - first;
            var retained = Enumerable.Range(first, steps).Count(history.Contains);
            var accounted = history.RetainedBytes;
            Require(retained == 0 && accounted == 0 || retained > 0 && accounted > 0 && accounted <= limit,
                "The accounted history stays within the configured limit");
            Require(mode switch
            {
                "off" => retained == 0,
                "recorded" => retained == steps,
                _ => retained >= 16 && retained < steps && !history.Contains(first) && history.Contains(match.Events.Count - 1)
            }, $"Unexpected retention in {mode}");

            var restoreElapsed = Stopwatch.StartNew();
            var restoreAllocated = GC.GetAllocatedBytesForCurrentThread();
            var restoreCount = Math.Min(16, retained);
            for (var i = 0; i < restoreCount; i++)
                Restore(match, history, match.Events.Count - 1 - i);
            restoreAllocated = GC.GetAllocatedBytesForCurrentThread() - restoreAllocated;
            restoreElapsed.Stop();

            match.JournalCheckpoint -= Record;
            history.Clear();
            var cleared = ReadMemory();
            Require(history.RetainedBytes == 0 && !history.Contains(match.Events.Count - 1),
                "Disabling history releases all checkpoints");
            Console.WriteLine($"MATCH_HISTORY_MEASURE mode={mode} turns={turns} steps={steps} retained={retained} " +
                $"limit_bytes={limit} accounted_bytes={accounted} record_ms={elapsed.Elapsed.TotalMilliseconds:F1} " +
                $"record_allocated_bytes={recordAllocated} restore_count={restoreCount} " +
                $"restore_ms={restoreElapsed.Elapsed.TotalMilliseconds:F1} restore_allocated_bytes={restoreAllocated} " +
                $"heap_before_bytes={before.Heap} heap_after_bytes={after.Heap} heap_cleared_bytes={cleared.Heap} " +
                $"rss_before_bytes={before.Rss} rss_after_bytes={after.Rss} rss_cleared_bytes={cleared.Rss}");
            return match;

            void Record(int position, bool resume) =>
                history.Add(position, match.Capture(withJournal: false, resumeEffects: resume), TimeSpan.Zero, match.Controller);
        }

        (long Heap, long Rss) ReadMemory()
        {
            var heap = GC.GetTotalMemory(forceFullCollection: true);
            process.Refresh();
            return (heap, process.WorkingSet64);
        }

        void Restore(LocalMatch match, MatchHistory history, int position)
        {
            var candidate = catalog.Restore(history.Read(position).Snapshot);
            candidate.Events.Restore(match.Events.Prefix(position + 1));
            candidate.ResumeCheckpoint();
        }

        static void RunTurn(LocalMatch match)
        {
            match.AcceptTurn();
            match.RollForMovement();
            match.MoveTo("loop");
            match.ResolveSpace();
            match.ResolveEncounter();
            match.EndTurn();
        }
    }

    private static void SameState(LocalMatch first, LocalMatch second, string message) =>
        Require(first.Capture().Write().SequenceEqual(second.Capture().Write()), message);

    private static void RejectChanged(LocalMatchCatalog catalog, MatchSnapshot snapshot, Action<JsonNode> change)
    {
        var document = JsonNode.Parse(snapshot.Write())!;
        change(document["state"]!);
        Reject(() => catalog.Restore(MatchSnapshot.Read(JsonSerializer.SerializeToUtf8Bytes(document))));
    }

    private static void Reject(Action action)
    {
        try
        {
            action();
        }
        catch (JsonException)
        {
            return;
        }
        throw new InvalidOperationException("An invalid or incompatible snapshot was accepted.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
