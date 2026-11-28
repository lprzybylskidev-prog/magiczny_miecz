using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;
using MagicznyMiecz.Presentation;

internal static class DecisionChecks
{
    public static void Run(string path)
    {
        var json = File.ReadAllText(path);
        var catalog = LocalMatchCatalog.Read(json);
        var setup = catalog.CreateDraft().Setup;
        const string destination = "podstawka.grod";
        const string unavailable = "00000000000000000000000000000001";
        const string nested = "00000000000000000000000000000002";
        var origin = setup.Spaces.First(space => space.Links.Any(link => link.Destination == destination));
        var match = Create(setup);
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(destination);
        match.ResolveSpace();
        var initial = match.ActivePlayer.Stats["gold"];
        var decision = match.Decision!;
        Check(decision.Kind == DecisionKind.Action && decision.Source == destination && decision.Player == 0 &&
            decision.Optional && decision.Options.Select(option => option.Index).SequenceEqual(new[] { 1, 2 }),
            "unaffordable options must be filtered without renumbering");
        var text = new DecisionText(DecisionText.ReadCaptions(json), match.SpaceName, match.StatName,
            player => match.Players[player].Name);
        Check(decision.Options.Select(option => text.Label(decision, option)).SequenceEqual(new[] { "Wróżbita", "Złoto +1" }),
            "the renderer must preserve migrated captions and describe options without captions");
        Reject<InvalidOperationException>(() => match.ChooseOption(unavailable),
            "an unavailable stable option ID must be rejected");
        var first = decision.Options[0].Id;
        match.ChooseOption(first);
        Check(match.Decision is { Optional: false, Kind: DecisionKind.Action, Source: destination } inside &&
              inside.Options is [{ Id: nested, Effects: [ChangeStatEffect { Stat: "gold", Amount: 4 }] }],
            "the nested decision must expose its own ID and consequences before applying them");
        Check(match.ActivePlayer.Stats["gold"] == initial, "offering an option must leave the reward pending");
        match.ChooseOption(nested);
        Check(match.ActivePlayer.Stats["gold"] == initial + 4 && match.Decision is { Optional: true } resumed &&
            resumed.Options.Select(option => option.Id).SequenceEqual(decision.Options.Select(option => option.Id)),
            "selection must resume the original repeatable decision with the same IDs");
        match.SkipChoice();
        Check(match.Decision is null && match.Phase == TurnPhase.End, "skipping concludes the resumed decision");

        var field = setup.Spaces.Single(space => space.Id == destination);
        var effect = (ChooseEffect)field.Effects!.Single();
        Reject<ArgumentException>(() => WithChoice(effect with { Options = new[] { effect.Options[0], effect.Options[0] } }),
            "loaded choices with duplicate IDs must be rejected");
        Reject<ArgumentException>(() => WithChoice(effect with { Options = new[] { effect.Options[0] with { Id = "invalid" } } }),
            "loaded choices with malformed IDs must be rejected");
        Reject<ArgumentException>(() => WithChoice(effect with { Source = "missing_source" }),
            "loaded choices with missing sources must be rejected");
        foreach (var timing in new[] { HandTiming.MoveEvent, HandTiming.RemoveEvent })
            VerifyFieldSpellTargets(setup.Cards!.Single(card => card.HandTiming == timing));
        VerifyDirectSpellTarget(setup.Cards!.Single(card => card.HandTiming == HandTiming.RestorePlayer),
            DecisionKind.SpellPlayer);
        VerifyDirectSpellTarget(new CardSetup("test.relocation", "Relocation", HandTiming: HandTiming.ReplaceMovement),
            DecisionKind.SpellRelocation);
        Console.WriteLine("MATCH_DECISIONS_OK");

        LocalMatch Create(MatchSetup input) => new(input with
        {
            Players = new[] { new LocalPlayer("A", origin.Id), new LocalPlayer("B", origin.Id) }
        }, () => 1, new Random(7));

        void WithChoice(ChooseEffect changed) => Create(setup with
        {
            Spaces = setup.Spaces.Select(space => space == field ? space with { Effects = new[] { changed } } : space).ToArray()
        });
    }

    private static void VerifyFieldSpellTargets(CardSetup spell)
    {
        var movesEvent = spell.HandTiming == HandTiming.MoveEvent;
        var fieldCard = new CardSetup("event", "Encounter", RemainOnField: true, ResolutionOrder: 1);
        var match = new LocalMatch(new MatchSetup(
            new[] { new LocalPlayer("A", "field"), new LocalPlayer("B", "field", StartingSpells: 1) },
            new[]
            {
                new BoardSpace("field", "Field", new[] { new BoardLink("field", "forward") },
                    Draw: new FieldDraw("events", 1), Board: "a", Area: "ring"),
                new BoardSpace("destination", "Destination", Array.Empty<BoardLink>(), Board: "a", Area: "ring"),
                new BoardSpace("other_board", "Other board", Array.Empty<BoardLink>(), Board: "b", Area: "ring"),
            }, FirstPlayer: 0, ProgressGoal: 1, SpellDeck: "spells", Cards: new[] { fieldCard, spell },
            Decks: new[] { new DeckSetup("events", new[] { fieldCard.Id }),
                new DeckSetup("spells", new[] { spell.Id }, IsPrivate: true) }), () => 1);
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo("field");
        match.ResolveSpace();
        match.ResolveEncounter();
        match.EndTurn();
        match.AcceptTurn();
        match.PlayHandCard(0);
        Check(match.Decision is { Kind: DecisionKind.SpellEvent } first && first.Optional == movesEvent,
            "the exported turn-start timing controls refusal");
        if (movesEvent)
        {
            match.ChooseOption(match.Decision!.Options.Single().Id);
            Check(match.Decision is { Kind: DecisionKind.SpellEventDestination, Optional: true,
                    Options: [{ Target.Field: "destination" }] },
                "the second stage inherits refusal and excludes fields on another board");
            match.SkipChoice();
            Check(match.VisibleHand.Count == 1 && match.Phase == TurnPhase.Roll &&
                    match.Decks.Single(deck => deck.Id == "events").Discarded == 0,
                "refusing the destination preserves the card, event and turn phase");
            match.RollForMovement();
            match.MoveTo("field");
            match.PlayHandCard(0);
        }
        Check(match.Decision is { Kind: DecisionKind.SpellEvent, Optional: false }, "the required event cannot be declined");
        Reject<InvalidOperationException>(match.SkipChoice, "a mandatory event cannot be skipped through the match API");
        match.ChooseOption(match.Decision!.Options.Single().Id);
        if (movesEvent)
        {
            Check(match.Decision is { Kind: DecisionKind.SpellEventDestination, Optional: false },
                "the destination inherits the required timing");
            Reject<InvalidOperationException>(match.SkipChoice, "a mandatory destination cannot be skipped");
            match.ChooseOption(match.Decision!.Options.Single().Id);
        }

        Check(match.Phase == TurnPhase.SpellReaction, "committing the target enters the normal spell reaction");
        match.AcceptSpellReaction();
        match.ResolveSpellReaction(counter: false);
        Check(match.Phase == (movesEvent ? TurnPhase.Resolve : TurnPhase.Roll) && match.VisibleHand.Count == 0 &&
                match.Decks.Single(deck => deck.Id == "events").Discarded == (movesEvent ? 0 : 1),
            "only the committed spell is consumed and the event is discarded only when requested");
    }

    private static void VerifyDirectSpellTarget(CardSetup spell, DecisionKind targetKind)
    {
        var match = new LocalMatch(new MatchSetup(
            new[] { new LocalPlayer("A", "field", StartingSpells: 1), new LocalPlayer("B", "field") },
            new[]
            {
                new BoardSpace("field", "Field", Array.Empty<BoardLink>(), Area: "ring"),
                new BoardSpace("other", "Other field", Array.Empty<BoardLink>(), Area: "ring"),
            }, FirstPlayer: 0, ProgressGoal: 1, SpellDeck: "spells", Cards: new[] { spell },
            Decks: new[] { new DeckSetup("spells", new[] { spell.Id }, IsPrivate: true) }), () => 1);
        match.AcceptTurn();
        match.PlayHandCard(0);
        Check(match.Decision is { } decision && decision.Kind == targetKind &&
                decision.Optional == spell.MayDeclineSpellTarget,
            "direct player and movement targets use the configured refusal");
        if (!spell.MayDeclineSpellTarget)
        {
            Reject<InvalidOperationException>(match.SkipChoice, "a mandatory player target cannot be skipped");
            return;
        }

        match.SkipChoice();
        Check(match.Phase == TurnPhase.Roll && match.VisibleHand.Single().Id == spell.Id,
            "refusing the relocation keeps both the hand card and the normal movement");
    }

    private static void Reject<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
