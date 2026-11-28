#nullable enable

using System;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class MatchPerspectiveChecks
{
    public static void Run()
    {
        var trade = new InventoryTradeEffect("item", "gold", 2);
        var token = new CardSetup("token", "Trade token", Collect: true, CanSell: true, InventoryTrades: [trade]);
        var spell = new CardSetup("spell", "Secret spell", HandTiming: HandTiming.BeforeRoll,
            Effects: [new ChangeStatEffect("magic", 1)]);
        var otherSpell = new CardSetup("other-spell", "Other secret",
            HandTiming: HandTiming.OpeningSpell, Effects: [new ChangeStatEffect("magic", 1)]);
        var counter = new CardSetup("counter", "Secret counter", HandTiming: HandTiming.CounterSpell);
        var first = new LocalPlayer("A", "west", InitialCards: [token.Id], StartingSpells: 2);
        var second = new LocalPlayer("B", "east", StartingSpells: 1);
        var setup = new MatchSetup([first, second],
            [new BoardSpace("west", "West", [new("west", "forward")]),
             new BoardSpace("east", "East", [new("east", "forward")])], 0, 1,
            Cards: [token, spell, otherSpell, counter], Stats: [new("gold", "Gold", 1), new("magic", "Magic", 1)],
            Decks: [new("hand", [spell.Id, otherSpell.Id, counter.Id], IsPrivate: true,
                Name: "Hidden deck", BackImage: "cards/back.png", Category: "zaklecie")], SpellDeck: "hand");
        var match = new LocalMatch(setup, () => 1);

        Require(match.ViewFor(0).Players[0].Hand.All(card => card.Id is null), "Initial hand is sealed");
        match.AcceptTurn();
        var own = match.ViewFor(0);
        var outsider = match.ViewFor(1);
        Require(own.Players[0].Hand[0].Id == spell.Id, "Owner sees own card");
        Require(own.Players[1].Hand is [{ Id: null, Name: "", Description: "", Image: "cards/back.png" }]
            && outsider.Players[0].Hand.All(card => card.Id is null) && outsider.Actions.Count == 0
            && outsider.PlanOffers.Count == 0 && outsider.Decision is null, "Other perspective only receives card backs");
        Require(match.Events.Since(1, 0).All(entry => entry.Cards?.Any(card => card.Id == spell.Id) != true),
            "Private draw never appears in another player's events");

        var deferredSpell = own.PlanOffers.Single(offer => offer.Source.Id == spell.Id);
        var deferredTrade = own.PlanOffers.Single(offer => offer.Operation == PlanOperation.Trade);
        match.AddPlan(0, deferredTrade);
        match.CancelPlan(0, match.ViewFor(0).Plans.Single().Id);
        Require(match.Players[0].Inventory.Count == 1, "Cancelling a plan leaves inventory alone");
        match.AddPlan(0, deferredTrade);
        match.AddPlan(0, deferredSpell);
        Require(match.ViewFor(1).Plans.Count == 0, "Queue is private");
        var gold = match.Players[0].Stats["gold"];

        // Consume the planned spell before its scheduled turn to exercise revalidation.
        match.Execute(match.ViewFor(0).Actions.Single(action => action.Target?.Card == spell.Id));
        TakeTurn(match);
        Require(match.Phase == TurnPhase.Handoff && match.Controller == 1, "Next player must receive control");
        match.AcceptTurn();
        TakeTurn(match);
        match.AcceptTurn();
        Require(match.Round == 2 && match.Controller == 0, "Round wraps at the initial player");
        Require(match.Players[0].Inventory.Count == 0 && match.Players[0].Stats["gold"] == gold + 2,
            "Queued trade uses the normal inventory transaction");
        Require(match.Events.Since(0, 0).Any(entry => entry.Kind == MatchEventKind.PlanCancelled) &&
            match.Events.Since(1, 0).All(entry => entry.Kind is not (MatchEventKind.PlanCancelled or MatchEventKind.PlanExecuted)),
            "The unavailable plan is cancelled and reported only to its owner");
        Require(match.ViewFor(0).Plans.Count == 0, "Executed and invalid plans leave the queue");

        // Plan a counter on B's turn and validate it in A's later reaction window.
        TakeTurn(match);
        match.AcceptTurn();
        match.AddPlan(1, match.ViewFor(1).PlanOffers.Single(offer => offer.Operation == PlanOperation.Counter));
        TakeTurn(match);
        match.AcceptTurn();
        match.Execute(match.ViewFor(0).Actions.Single(action => action.Target?.Card == otherSpell.Id));
        Require(match.Phase == TurnPhase.SpellReaction && match.Controller == 1, "Counter requires opponent handoff");
        match.AcceptSpellReaction();
        Require(match.Phase == TurnPhase.Roll && match.ViewFor(0).Players[1].Hand.Count == 0 &&
            match.Events.Since(1, 0).Any(entry => entry.Kind == MatchEventKind.PlanExecuted),
            "Only the planned counter is spent in its legal reaction window");
        CheckEncounterPlans();
        CheckPlanWithUnavailableTarget();
        Console.WriteLine("MATCH_PERSPECTIVE_CHECKS_OK");
    }

    private static void CheckPlanWithUnavailableTarget()
    {
        var spell = new CardSetup("restore", "Restore", HandTiming: HandTiming.RestorePlayer);
        var marker = new CardSetup("marker", "Protected");
        var first = new LocalPlayer("A", "field", StartingSpells: 1);
        var second = new LocalPlayer("B", "field", TurnStartEffects: [new TimedStatusEffect(marker.Id, 1, ["targeted_spell"])]);
        var match = new LocalMatch(new MatchSetup([first, second],
            [new BoardSpace("field", "Field", [new("field", "forward")])], 0, 1, Cards: [spell, marker],
            Stats: [new("health", "Health", 4)], Decks: [new("hand", [spell.Id], IsPrivate: true)], SpellDeck: "hand"), () => 1);
        match.AcceptTurn();
        Require(match.AddPlan(0, match.ViewFor(0).PlanOffers.Single(offer => offer.Target.Player == 1)),
            "A currently eligible player can be the target of a plan");
        TakeTurn(match);
        match.AcceptTurn();
        TakeTurn(match);
        match.AcceptTurn();
        Require(match.Players[1].StatusCardId == marker.Id && match.Phase == TurnPhase.Roll && match.Decision is null &&
            match.ViewFor(0).Players[0].Hand.Single().Id == spell.Id && match.ViewFor(0).Plans.Count == 0 &&
            match.Events.Since(0, 0).Any(entry => entry.Kind == MatchEventKind.PlanCancelled &&
                entry.Value == (long)PlanCancellation.Unavailable),
            "Revalidation cancels the plan without casting or replacing an ineligible target");
    }

    private static void CheckEncounterPlans()
    {
        var character = new CardSetup("character", "Adventurer");
        var eventCard = new CardSetup("event", "Event", ResolutionOrder: 1, EncounterKind: "meetings",
            Effects: [new ChangeStatEffect("gold", 1)]);
        var challenge = new ChallengeEffect("power", 5, IsCombat: true, Opponent: "enemy");
        var enemy = new CardSetup("enemy", "Enemy", ResolutionOrder: 2, RemainUnlessWon: true,
            Effects: [challenge]);
        var trial = new EncounterAbility(enemy.Id, Optional: true,
            VictoryRoll: new DiceTrial(1, 6, [new DiceRange(1, 1)]));
        var ignore = new EncounterAbility(enemy.Id, Optional: true);
        var first = new LocalPlayer("A", "field", CharacterCard: character.Id, EncounterAbilities: [ignore, trial]);
        var second = new LocalPlayer("B", "field");
        var field = new BoardSpace("field", "Field", [new("field", "forward")],
            Draw: new FieldDraw("events", 2));
        var setup = new MatchSetup([first, second], [field], 0, 1, Cards: [character, eventCard, enemy],
            Stats: [new("gold", "Gold", 1), new("power", "Power", 1)], Decks: [new("events", [eventCard.Id, enemy.Id])]);
        var match = new LocalMatch(setup, () => 1);
        match.AcceptTurn();
        var offers = match.ViewFor(0).PlanOffers.Where(offer => offer.Operation == PlanOperation.EncounterAbility).ToArray();
        match.AddPlan(0, offers.Single(offer => offer.Ability == trial));
        match.AddPlan(0, offers.Single(offer => offer.Ability == trial));
        Require(match.ViewFor(0).Plans.Count == 1 && match.ViewFor(1).Plans.Count == 0,
            "A character plan is private and queued only once");
        match.RollForMovement();
        match.MoveTo(field.Id);
        match.ResolveSpace();
        match.ResolveEncounter();
        Require(match.ActivePlayer.Stats["gold"] == 2 && match.ViewFor(0).Plans.Count == 1,
            "A card outside the ability filter leaves the plan queued");
        match.ResolveEncounter();
        Require(match.Decision?.Options.Single().Encounter == EncounterResponse.Ignore &&
            match.ViewFor(0).Plans.Count == 1, "An earlier unplanned ability retains its decision");
        match.SkipChoice();
        Require(match.Phase == TurnPhase.End && match.Decision is null && match.ViewFor(0).Plans.Count == 0 &&
            match.LastTableRoll == 1 && match.Decks.Single().Discarded == 2,
            "Declining the first response reaches and executes the planned victory trial");
        Require(match.Events.Since(0, 0).Count(entry => entry.Kind == MatchEventKind.PlanExecuted) == 1 &&
            match.Events.Since(1, 0).All(entry => entry.Kind != MatchEventKind.PlanExecuted),
            "Character plan execution is announced privately exactly once");

        var generated = new LocalMatch(setup with
        {
            Spaces = [field with { Draw = null, Effects = [new GroupEffect("once", [challenge, new ChangeStatEffect("gold", 2)])] }]
        }, () => 1);
        generated.AcceptTurn();
        generated.AddPlan(0, generated.ViewFor(0).PlanOffers.Single(offer => offer.Ability == trial));
        generated.RollForMovement();
        generated.MoveTo(field.Id);
        generated.ResolveSpace();
        Require(generated.Phase == TurnPhase.End && generated.Decision is null && generated.LastChallenge?.Automatic == true &&
            generated.ActivePlayer.Stats["gold"] == 3,
            "A generated combat consumes the plan and resumes the enclosing group once");
    }

    private static void TakeTurn(LocalMatch match)
    {
        foreach (var kind in new[] { MatchIntent.Roll, MatchIntent.Move })
            match.Execute(match.ViewFor(match.Controller).Actions.Single(action => action.Kind == kind));
        if (match.Phase == TurnPhase.Resolve)
            match.Execute(match.ViewFor(match.Controller).Actions.Single(action => action.Kind == MatchIntent.Explore));
        match.Execute(match.ViewFor(match.Controller).Actions.Single(action => action.Kind == MatchIntent.End));
    }

    private static void Require(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException(label);
    }
}
