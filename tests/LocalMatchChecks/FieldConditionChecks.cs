using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class FieldConditionChecks
{
    private const string Destination = "podstawka.grod";

    public static void Run(string availablePath, string unavailablePath)
    {
        var available = ReadSetup(availablePath);
        var unavailable = ReadSetup(unavailablePath);

        var match = Create(available);
        var gold = Arrive(match);
        Check(match.Decision is { Kind: DecisionKind.OptionalAction, Source: Destination } &&
            match.ActivePlayer.Stats["gold"] == gold, "both guards must be evaluated before offering a choice");
        match.ChooseOption("apply");
        Check(match.Phase == TurnPhase.End && match.ActivePlayer.Stats["gold"] == gold + 5,
            "the nested reward must run before the following conditional effect");

        match = Create(unavailable);
        gold = Arrive(match);
        Check(match.Decision is null && match.Phase == TurnPhase.End && match.ActivePlayer.Stats["gold"] == gold + 3,
            "a withdrawn board must fail the conjunction and allow the next disjunct to match");

        VerifyOccupiedField(available, expectedReward: 3, offerOnFirstVisit: true);
        VerifyOccupiedField(unavailable, expectedReward: 0, offerOnFirstVisit: false);
        VerifyCardResources(available);
        VerifyPlayerTargets(available);
        foreach (var id in new[] { "", " ", "unresolved" })
        {
            var invalid = ReplaceField(available, field => field with
            {
                Effects = new MatchEffect[] { new ConditionalEffect(Array.Empty<StatRequirement>(),
                    field.Effects!, AvailableBoard: id) }
            });
            try { Create(invalid); }
            catch (ArgumentException) { continue; }
            throw new InvalidOperationException("A loaded guard must reject an invalid board selector.");
        }

        Console.WriteLine("MATCH_FIELD_CONDITIONS_OK");
    }

    private static MatchSetup ReadSetup(string path)
    {
        var catalog = LocalMatchCatalog.Read(File.ReadAllText(path));
        _ = catalog.CreateMatch(catalog.CharacterIds.Take(2).ToArray(), new Random(7), _ => 1);
        return catalog.CreateDraft().Setup;
    }

    private static void VerifyOccupiedField(MatchSetup setup, int expectedReward, bool offerOnFirstVisit)
    {
        const string card = "test_persistent_card";
        const string deck = "test_single_card";
        var withDraw = ReplaceField(setup, field => field with { Draw = new FieldDraw(deck, 1) }) with
        {
            Cards = setup.Cards!.Append(new CardSetup(card, card, RemainOnField: true)).ToArray(),
            Decks = setup.Decks!.Append(new DeckSetup(deck, new[] { card })).ToArray(),
        };
        var match = Create(withDraw);
        var gold = Arrive(match);
        if (offerOnFirstVisit)
        {
            Check(match.Decision is { Optional: true }, "an empty field must offer the guarded group");
            match.SkipChoice();
        }
        Check(match.ActivePlayer.Stats["gold"] == gold + 3 && match.NextEncounter?.Id == card,
            "the field instructions must precede the first draw and skipping must preserve the next effect");
        match.ResolveEncounter();
        match.EndTurn();

        gold = Arrive(match);
        Check(match.Decision is null && match.NextEncounter?.Id == card &&
            match.ActivePlayer.Stats["gold"] == gold + expectedReward,
            "a card left on the field must make the emptiness guard false");
        match.ResolveEncounter();
        Check(match.Phase == TurnPhase.End, "resolving the card must finish the visit");
    }

    private static LocalMatch Create(MatchSetup setup)
    {
        var origin = setup.Spaces.First(space => space.Links.Any(link => link.Destination == Destination));
        return new LocalMatch(setup with
        {
            Players = new[] { new LocalPlayer("A", origin.Id), new LocalPlayer("B", origin.Id) }
        }, () => 1, new Random(7));
    }

    private static void VerifyPlayerTargets(MatchSetup setup)
    {
        const string targetId = "jaskinia.sciana_ognia";
        const string gateway = "test_gateway";
        const string gatewayBoard = "test_board";
        var field = setup.Spaces.Single(space => space.Id == targetId);
        var sourceBoard = setup.Boards!.Single(board => board.Id == field.Board);
        foreach (var accept in new[] { false, true })
        {
            var initial = new Dictionary<string, int> { ["magic"] = 2 };
            var match = new LocalMatch(setup with
            {
                Players = new[]
                {
                    new LocalPlayer("A", gateway, InitialStats: initial),
                    new LocalPlayer("B", targetId, InitialStats: initial),
                    new LocalPlayer("C", gateway, InitialStats: initial)
                },
                Spaces = setup.Spaces.Append(new BoardSpace(gateway, "Gateway",
                    new[] { new BoardLink(targetId, "forward") }, Board: gatewayBoard, Area: field.Area,
                    Polygon: field.Polygon, Pawn: field.Pawn)).ToArray(),
                Boards = setup.Boards!.Append(sourceBoard with { Id = gatewayBoard, Name = "Gateway board", Rings = [] }).ToArray()
            }, () => 1);
            match.AcceptTurn();
            match.RollForMovement();
            match.MoveTo(targetId);
            match.ResolveSpace();
            Check(match.Players.Select(player => player.Stats["power"]).SequenceEqual(new[] { 2, 2, 0 }) &&
                    match.Players.All(player => player.Stats["gold"] == 0),
                "the area target uses the source board while the all-player target crosses board boundaries");
            Check(match.Players.Select(player => player.Stats["health"]).SequenceEqual(new[] { 4, 4, 2 }),
                "area healing uses the addressed player, including a player who did not start the turn");
            Check(match.Decision is { Kind: DecisionKind.OptionalAction, Optional: true }, "the reward offers refusal before targeting");
            if (accept)
            {
                match.ChooseOption("apply");
                Check(match.Decision is { Kind: DecisionKind.EffectPlayerTarget, Player: 0, Options.Count: 3 },
                    "the effect exposes all legal player IDs");
                match.ChooseOption(match.Decision!.Options.Single(option => option.Target?.Player == 1).Id);
            }
            else
                match.SkipChoice();
            Check(match.VisibleHand.Count == 0 && match.Phase == TurnPhase.End, "the active player's hand remains empty");
            match.EndTurn();
            match.AcceptTurn();
            Check(match.VisibleHand.Count == (accept ? 1 : 0), "only acceptance grants a spell to the selected player's private hand");
        }
    }

    private static void VerifyCardResources(MatchSetup setup)
    {
        var companion = new CardSetup("test.companion", "Companion", Collect: true, IsCompanion: true);
        var item = new CardSetup("test.item", "Item", Collect: true);
        var spell = new CardSetup("test.spell", "Spell");
        var origin = setup.Spaces.First(space => space.Links.Any(link => link.Destination == Destination));
        var match = new LocalMatch(setup with
        {
            Players = new[]
            {
                new LocalPlayer("A", origin.Id, InitialCards: new[] { companion.Id }),
                new LocalPlayer("B", origin.Id, InitialCards: new[] { item.Id },
                    InitialStats: new Dictionary<string, int> { ["magic"] = 2 }, StartingSpells: 1)
            },
            Cards = setup.Cards!.Concat(new[] { item, companion, spell }).ToArray(),
            Decks = setup.Decks!.Append(new DeckSetup("guard_spells", new[] { spell.Id }, IsPrivate: true)).ToArray(),
            SpellDeck = "guard_spells"
        }, () => 1);
        var gold = Arrive(match);
        match.SkipChoice();
        Check(match.ActivePlayer.Stats["gold"] == gold + 3 + 20 && match.Players[1].Stats["gold"] == gold + 10 + 40,
            "card requirements use each participant's own belongings and private hand");
    }

    private static MatchSetup ReplaceField(MatchSetup setup, Func<BoardSpace, BoardSpace> change) =>
        setup with { Spaces = setup.Spaces.Select(space => space.Id == Destination ? change(space) : space).ToArray() };

    private static int Arrive(LocalMatch match)
    {
        match.AcceptTurn();
        var gold = match.ActivePlayer.Stats["gold"];
        match.RollForMovement();
        match.MoveTo(Destination);
        match.ResolveSpace();
        return gold;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
