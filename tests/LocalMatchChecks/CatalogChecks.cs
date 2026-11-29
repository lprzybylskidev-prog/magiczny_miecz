using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.Json;
using MagicznyMiecz.Gameplay;

internal static class CatalogChecks
{
    private const string Gold = "podstawka.zdarzenia_5.r01_c05";

    public static void VerifySnapshotCompatibility(string directory)
    {
        var original = Load(Path.Combine(directory, "initial.json"));
        var match = original.CreateMatch(original.CharacterIds.Take(2).ToArray(), new MatchRandom(106UL));
        match.ConfigureRandom(true);
        match.AcceptTurn();
        match.RollForMovement();
        var snapshot = MatchSnapshot.Read(match.Capture().Write());
        foreach (var version in new[] { "copied", "republished" })
        {
            var catalog = Load(Path.Combine(directory, version + ".json"));
            var restored = catalog.Restore(snapshot);
            Check(restored.Capture().Write().SequenceEqual(snapshot.Write()), $"The {version} publication accepts the same save");
        }

        foreach (var version in new[] { "edited", "retired" })
        {
            var catalog = Load(Path.Combine(directory, version + ".json"));
            Reject(() => catalog.Restore(snapshot), "innej publikacji", json: true);
        }

        match.ResolveRoll(null);
        Check(match.PendingRoll is null && match.LastRoll is >= 1 and <= 6,
            "The existing match resumes after changed publications have been loaded");
        Console.WriteLine("MATCH_SNAPSHOT_PUBLICATION_OK");
    }

    public static void Run(string path, string? editedPath, string? retiredPath, string? unsupportedPath)
    {
        var catalog = Load(path);
        var draft = catalog.CreateDraft();
        var roster = draft.Characters;
        Check(roster.Count == 8 && draft.Capacity == 6 && !draft.Ready &&
            roster.All(player => player.CharacterCard!.StartsWith("podstawka.", StringComparison.Ordinal)),
            "eight published base-game characters, with six seats");
        Check(draft.Setup.Spaces.Count == 14 && draft.Setup.Spaces.All(space => space.Links.Count == 2 &&
            space.Pawn is not null && space.AreaName == "Dolny Krąg"), "fourteen fields form the published ring");
        Check(draft.Setup.Spaces.SelectMany(space => space.Links).Count() == 28 &&
            draft.Setup.Spaces.All(space => !space.IsFinish && space.FixedMovement == null), "use catalog routes and no test goals");
        Check(draft.Setup.Cards!.Where(card => roster.Any(player => player.CharacterCard == card.Id))
            .All(card => card.Image is not null && card.PawnImage is not null && card.PawnBackImage is not null),
            "character art uses published resources");

        var ids = catalog.CharacterIds.Take(2).ToArray();
        var first = draft.Slots[0].Id;
        var second = draft.Slots[1].Id;
        draft.SelectCharacter(first, roster[0]);
        draft.SelectCharacter(second, roster[1]);
        var drawn = draft.DrawCharacter(first, roster[0]);
        Check(drawn is not null && drawn != roster[0] && drawn != roster[1],
            "a draw excludes the highlighted and occupied characters");
        Check(draft.Rename(first, "  Łucja  ") is null && draft.Rename(second, "Marek") is null &&
            catalog.CreateMatch(draft).Players.Select(player => player.Name).SequenceEqual(new[] { "Łucja", "Marek" }),
            "catalog initialization passes configured names into the engine");
        var live = catalog.CreateMatch(ids);
        Check(live.Players[0].SpaceId == roster[0].StartSpace && live.Players[0].Stats["power"] == 3 &&
            live.Players[0].Stats["magic"] == 3 && live.Players[0].Stats["health"] == 4 &&
            live.Players[0].Stats["gold"] == 1 && live.Players[0].Alignment == "neutral", "MGR and initial stats");
        Check(live.Players.All(player => player.Inventory.Count == 0), "no granted demonstration equipment");
        Check(live.Decks.Single(deck => deck.Id == "equipment").Remaining == 13 &&
            live.Decks.Single(deck => deck.Id == "spells").Remaining == 5 &&
            draft.Setup.Decks!.Single(deck => deck.Id == "encounters").Cards.Count(id => id == "podstawka.zdarzenia_4.r02_c05") == 15,
            "stock and decks use physical copies; marker and pawn assets do not enter decks");

        Reject(() => catalog.CreateMatch(new[] { ids[0], ids[0] }), "inną postać");
        Reject(() => catalog.CreateMatch(new[] { ids[0], "unknown" }), "unknown");
        Reject(() => catalog.CreateMatch(new[] { ids[0] }), "dwóch");
        Reject(() => LocalMatchCatalog.Read("""{"formatVersion":1}"""), "", json: true);
        var invalidPawn = JsonNode.Parse(File.ReadAllText(path))!;
        invalidPawn["setup"]!["spaces"]![0]!["pawn"]!["x"] = 1.01;
        Reject(() => LocalMatchCatalog.Read(invalidPawn.ToJsonString()), "Invalid pawn coordinates", json: true);
        var invalidCharacter = JsonNode.Parse(File.ReadAllText(path))!;
        invalidCharacter["setup"]!["characterPool"]![0]!["encounterAbilities"] = JsonNode.Parse("""
            [{"subject":"any_enemy","victoryRoll":{"count":1,"sides":6,
              "success":[{"minimum":1,"maximum":3},{"minimum":3,"maximum":6}]}}]
            """);
        Reject(() => LocalMatchCatalog.Read(invalidCharacter.ToJsonString()), "Invalid encounter ability", json: true);
        var invalidDeck = JsonNode.Parse(File.ReadAllText(path))!;
        invalidDeck["setup"]!["spellDeck"] = "equipment";
        Reject(() => LocalMatchCatalog.Read(invalidDeck.ToJsonString()), "private spell deck", json: true);
        var invalidRoute = JsonNode.Parse(File.ReadAllText(path))!;
        var links = invalidRoute["setup"]!["spaces"]!.AsArray()
            .Select(space => space!["links"]!.AsArray()).First(routes => routes.Count > 0);
        links.Add(links[0]!.DeepClone());
        Reject(() => LocalMatchCatalog.Read(invalidRoute.ToJsonString()), "Duplicate route", json: true);
        var invalidBonus = JsonNode.Parse(File.ReadAllText(path))!;
        invalidBonus["setup"]!["cards"]![0]!["fieldBonuses"] = JsonNode.Parse("""
            [{"field":"unknown_field","amount":1,"stat":"power"}]
            """);
        Reject(() => LocalMatchCatalog.Read(invalidBonus.ToJsonString()), "must reference a known field", json: true);
        Check(catalog.Diagnostics.Any(report => report.Record == "podstawka.uroczysko" && !report.Blocking),
            "unavailable crossing has a diagnostic");

        var initial = Play(catalog);
        Check(initial.GoldGained == 2 && initial.Fought && initial.Turns >= 3, "real playable turns, draw and combat");
        if (editedPath is not null)
        {
            var edited = Load(editedPath);
            Check(edited.Revision > catalog.Revision && edited.CharacterIds.SequenceEqual(catalog.CharacterIds),
                "ordinary export makes a new revision of the same roster");
            Check(Play(edited).GoldGained == 3 && Play(catalog).GoldGained == 2,
                "new matches use the edit while an earlier snapshot stays intact");
            Check(live.Decks.Single(deck => deck.Id == "encounters").Remaining == draft.Setup.Decks![0].Cards.Count,
                "the already-started match keeps its decks");
        }
        if (retiredPath is not null)
        {
            var retired = Load(retiredPath);
            Check(!retired.CreateDraft().Setup.Decks!.SelectMany(deck => deck.Cards).Contains("podstawka.zdarzenia_2.r01_c01"),
                "retracted card is absent from the game");
        }

        if (unsupportedPath is not null)
        {
            var unsupported = Load(unsupportedPath);
            const string helmet = "podstawka.wyposazenie.r01_c01";
            Reject(() => unsupported.CreateDraft(), helmet);
            Reject(() => unsupported.CreateMatch(ids), "1 (roll_dice)");
        }

        new LowerRingChecks(MagicznyMiecz.Presentation.DecisionText.ReadCaptions(File.ReadAllText(path))).VerifyFields(draft.Setup with { Players = roster.Take(2).ToArray() });
        RosterChecks.Run(draft.Setup, catalog.CreateMatch);
        VerifyPublishedEncounter(draft.Setup);
        VerifyIndependentRoutes();
        VerifyFieldConditionsAndSpellSelection();
        Console.WriteLine("MATCH_CATALOG_CHECKS_OK");
    }

    private static void VerifyPublishedEncounter(MatchSetup setup)
    {
        var witch = setup.Cards!.Single(card => card.Name == "Urocza Diablica");
        var shield = setup.Cards!.Single(card => card.Name == "Tarcza");
        var destination = setup.Spaces.First(space => space.Draw is not null);
        var origin = setup.Spaces.First(space => space.Links.Any(link => link.Destination == destination.Id));
        var player = setup.CharacterPool!.First(character => character.EncounterAbilities?.Any(ability => ability.Subject == witch.Id) == true);
        var opponent = setup.CharacterPool![0];
        Check(shield.CombatLossRules!.Single().Effects.Single() is RollTableEffect shieldTable &&
            shieldTable.Ranges.Any(row => row.Minimum == 1 && row.Maximum == 2 && row.Effects is [CancelCombatLossEffect]), "published shield blocks one life on rolls one and two");
        var decks = setup.Decks!.Select(deck => deck.Id == "encounters" ?
            deck with { Cards = new[] { witch.Id } } : deck).ToArray();

        foreach (var roll in Enumerable.Range(1, 6))
        {
            var dice = new Queue<int>(new[] { 1, roll });
            var match = new LocalMatch(setup with
            {
                Players = new[] { player with { StartSpace = origin.Id, StartingSpells = 0, SpellReserve = 0,
                    InitialCards = new[] { shield.Id } }, opponent },
                Decks = decks,
                FirstPlayer = 0
            }, dice.Dequeue);
            match.AcceptTurn();
            match.RollForMovement();
            match.MoveTo(destination.Id);
            match.ResolveSpace();
            match.ResolveEncounter();
            Check(match.Decision?.Options.Any(option => option.Encounter == EncounterResponse.Ignore) == true,
                "the published character can ignore the published encounter");
            Check(match.Decision?.Optional == true, "the character can decline the encounter ability");
            match.SkipChoice();
            while (match.Decision is not null)
                match.ChooseOption(match.Decision!.Options[0].Id);
            Check(match.LastTableRoll == roll &&
                match.VisibleHand.Count == (roll == 1 ? 1 : 0) &&
                match.ActivePlayer.Stats["magic"] == (roll == 2 ? 5 : 4) &&
                match.ActivePlayer.Stats["power"] == (roll == 3 ? 3 : 2) &&
                match.ActivePlayer.Inventory.Count == (roll is 4 or 6 ? 0 : 1) &&
                match.ActivePlayer.Stats["health"] == (roll == 5 ? 3 : 4) &&
                (match.ActivePlayer.StatusCardId is not null) == (roll == 6),
                $"published encounter result {roll} is applied");
        }
    }

    private static (int? GoldGained, bool Fought, int Turns) Play(LocalMatchCatalog catalog)
    {
        int? gold = null;
        var fought = false;
        var die = 0;
        var match = catalog.CreateMatch(catalog.CharacterIds.Take(2).ToArray(), new Random(473), sides => die++ % sides + 1);
        for (var turn = 0; turn < 50; turn++)
        {
            match.AcceptTurn();
            if (match.Phase == TurnPhase.Roll)
                match.RollForMovement();
            if (match.Phase == TurnPhase.Move)
            {
                var position = match.ActivePlayer.SpaceId;
                Reject(() => match.MoveTo("unpublished"), "outside");
                Check(match.ActivePlayer.SpaceId == position, "invalid move never changes position");
                match.MoveTo(match.Destinations.First().Id);
                match.ResolveSpace();
            }
            for (var step = 0; match.Phase != TurnPhase.End && step < 30; step++)
            {
                if (match.MustDiscard)
                    match.DiscardExcessCard(0);
                else if (match.Decision?.Optional == true)
                    match.SkipChoice();
                else if (match.Decision?.Options.FirstOrDefault() is { } option)
                    match.ChooseOption(option.Id);
                else if (match.NextEncounter is { } encounter)
                {
                    var previous = match.ActivePlayer.Stats["gold"];
                    match.ResolveEncounter();
                    if (encounter.Id == Gold)
                        gold = match.ActivePlayer.Stats["gold"] - previous;
                }
                else if (match.Phase == TurnPhase.Resolve)
                    match.ResolveSpace();
                else if (match.Phase == TurnPhase.Roll)
                    match.RollForMovement();
                else if (match.Phase == TurnPhase.Move)
                {
                    if (match.Destinations.FirstOrDefault() is { } target)
                        match.MoveTo(target.Id);
                }
                else
                    throw new InvalidOperationException($"Unexpected phase {match.Phase}.");
                fought |= match.LastChallenge is not null;
            }
            Check(match.Phase == TurnPhase.End, "the turn ends after its effects");
            match.EndTurn();
            if (turn >= 2 && gold is not null && fought)
                return (gold, fought, turn + 1);
        }
        return (gold, fought, 50);
    }

    private static void VerifyIndependentRoutes()
    {
        var players = new[] { new LocalPlayer("A", "origin"), new LocalPlayer("B", "north") };
        var spaces = new[]
        {
            new BoardSpace("origin", "Origin", new[] {
                new BoardLink("north", "north", Roll: 1), new BoardLink("west", "west", Roll: 2, Kind: "wrap"),
                new BoardLink("locked", "east", Requirements: new[] { new StatRequirement("key", 1) }, Roll: 4)
            }, Effects: new MatchEffect[] { new RelocateEffect("unpublished", true), new ExtraMoveEffect(1) },
                StayRoll: 5, ChoiceRoll: 6),
            new BoardSpace("north", "North", new[] { new BoardLink("origin", "south", Roll: 3) }),
            new BoardSpace("west", "West", Array.Empty<BoardLink>()),
            new BoardSpace("locked", "Locked", Array.Empty<BoardLink>())
        };
        var setup = new MatchSetup(players, spaces, 0, 1, Stats: new[] { new StatSetup("key", "Key", 0) });
        var dice = new Queue<int>(new[] { 5, 6 });
        var stay = new LocalMatch(setup, dice.Dequeue);
        stay.AcceptTurn();
        stay.RollForMovement();
        Check(stay.Destinations.Single().Id == "origin", "roll five re-examines the field");
        stay.MoveTo("origin");
        stay.ResolveSpace();
        Check(stay.ActivePlayer.SpaceId == "origin" && stay.Phase == TurnPhase.Roll,
            "unavailable relocation leaves the player in place and allows the extra move");
        stay.RollForMovement();
        Check(stay.Destinations.Select(space => space.Id).SequenceEqual(new[] { "north", "west" }),
            "roll six offers available routes including wrap, with requirements enforced");

        var returnTrip = new LocalMatch(setup with { FirstPlayer = 1 }, () => 3);
        returnTrip.AcceptTurn();
        returnTrip.RollForMovement();
        Check(returnTrip.Destinations.Single().Id == "origin", "return route takes one step");

        var oneWay = new LocalMatch(setup with { Players = new[] { players[0], players[1] with { StartSpace = "west" } },
            FirstPlayer = 1 }, () => 6);
        oneWay.AcceptTurn();
        oneWay.RollForMovement();
        Check(oneWay.Phase == TurnPhase.End && !oneWay.Destinations.Any(), "one-way route does not generate a return");
    }

    private static void VerifyFieldConditionsAndSpellSelection()
    {
        var owner = new CardSetup("guide", "Guide", Collect: true, SpellChoiceCount: 2, OptionalSpellSelection: true);
        var player = new LocalPlayer("A", "field", Alignment: "good", InitialCards: new[] { owner.Id });
        var table = new RollTableEffect(new[]
        {
            new RollRange(-1, 0, new MatchEffect[] { new ChangeStatEffect("gold", 2) }),
            new RollRange(1, 6, Array.Empty<MatchEffect>())
        }, AdjustmentStat: "magic", SubtractStat: true, ClampToRanges: true);
        var field = new BoardSpace("field", "Field", new[] { new BoardLink("field", "forward") },
            Effects: new MatchEffect[]
            {
                new ConditionalEffect(Array.Empty<StatRequirement>(), new MatchEffect[] { table },
                    Alignments: new[] { "good", "neutral" }),
                new OfferSpellEffect("spells", "any", 1)
            });
        var stats = new[] { new StatSetup("gold", "Gold", 0), new StatSetup("magic", "Magic", 4) };
        var spells = new[] { new CardSetup("first", "First"), new CardSetup("second", "Second") };
        var setup = new MatchSetup(new[] { player, player with { Name = "B", Alignment = "evil" } },
            new[] { field }, 0, 1, Stats: stats, Cards: new[] { owner }.Concat(spells).ToArray(),
            Decks: new[] { new DeckSetup("spells", spells.Select(card => card.Id).ToArray(), IsPrivate: true) });
        var normal = Arrive(setup);
        Check(normal.ActivePlayer.Stats["gold"] == 2 && normal.LastTableRoll == 1, "clamp adjusted dice into the low range");
        Check(normal.VisibleHand.Count == 0 && normal.Decision!.Options.Count == 2,
            "the draw ability prompts before touching the deck");
        normal.ChooseOption(normal.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(normal.VisibleHand.Single().Name == "First" && normal.Decks.Single().Remaining == 1,
            "declining the ability draws one card");
        var selective = Arrive(setup with { FirstPlayer = 1 });
        Check(selective.LastTableRoll is null && selective.ActivePlayer.Stats["gold"] == 0, "nature filters the field rule");
        selective.ChooseOption(selective.Decision!.Options.Single(option => option.Index == 1).Id);
        selective.ChooseOption(selective.Decision!.Options.Single(option => option.Index == 1).Id);
        Check(selective.VisibleHand.Single().Name == "Second" && selective.Decks.Single().Remaining == 1,
            "the unselected spell returns to the deck");

        static LocalMatch Arrive(MatchSetup setup)
        {
            var match = new LocalMatch(setup, () => 1);
            match.AcceptTurn();
            match.RollForMovement();
            match.MoveTo("field");
            match.ResolveSpace();
            return match;
        }
    }

    private static LocalMatchCatalog Load(string path) => LocalMatchCatalog.Read(File.ReadAllText(path));

    private static void Reject(Action action, string text, bool json = false)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error.Message.Contains(text) && (json ? error is JsonException : error is ArgumentException))
        {
            return;
        }
        throw new InvalidOperationException($"Expected an error containing '{text}'.");
    }

    private static void Check(bool passed, string message)
    {
        if (!passed)
            throw new InvalidOperationException(message);
    }
}
