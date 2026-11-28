using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MagicznyMiecz.Gameplay;

const string fixture = """
{
  "players": [
    {
      "name": "A",
      "startSpace": "loop",
      "setupEffects": [
        {"type": "changeStat", "stat": "tokens", "amount": 1},
        {"type": "drawHand", "deck": "hand", "count": 4}
      ],
      "turnStartEffects": [{"type": "changeStat", "stat": "turns", "amount": 1}]
    },
    {"name": "B", "startSpace": "loop", "initialStats": {"strength": 2}}
  ],
  "spaces": [
    {
      "id": "loop", "name": "Loop", "links": [{"destination": "loop", "direction": "forward"}],
      "progressReward": 1, "isFinish": true,
      "effects": [
        {"type": "changeStat", "stat": "tokens", "amount": 2},
        {"type": "changeStat", "stat": "strength", "amount": -100}
      ],
      "draw": {"deck": "field", "slots": 2},
      "finishRequirements": [{"stat": "tokens", "minimum": 8}]
    }
  ],
  "firstPlayer": 0,
  "progressGoal": 2,
  "stats": [
    {"id": "tokens", "name": "Tokens", "initial": 0},
    {"id": "turns", "name": "Turns", "initial": 0},
    {"id": "skill", "name": "Skill", "initial": 2},
    {"id": "strength", "name": "Strength", "initial": 3, "useInitialAsMinimum": true}
  ],
  "cards": [
    {
      "id": "stop", "name": "Fixture stop", "endsEncounter": true,
      "effects": [
        {"type": "changeStat", "stat": "skill", "amount": -1},
        {"type": "challenge", "stat": "strength", "target": 3, "rollAgainst": true,
         "onTie": [{"type": "changeStat", "stat": "tokens", "amount": 3}]}
      ]
    },
    {
      "id": "collect", "name": "Fixture collect", "collect": true,
      "effects": [{"type": "changeStat", "stat": "tokens", "amount": 2}]
    },
    {
      "id": "challenge", "name": "Fixture challenge",
      "effects": [
        {"type": "challenge", "stat": "strength", "target": 7,
         "onSuccess": [{"type": "changeStat", "stat": "tokens", "amount": 4}],
         "onFailure": [{"type": "changeStat", "stat": "tokens", "amount": -1}]}
      ]
    },
    {
      "id": "private", "name": "Fixture private", "handTiming": "afterEncounter",
      "effects": [{"type": "changeStat", "stat": "tokens", "amount": 2}]
    }
  ],
  "decks": [
    {"id": "field", "cards": ["stop", "collect", "challenge"]},
    {"id": "hand", "isPrivate": true, "cards": ["private", "private", "private", "private"]}
  ],
  "handLimit": {"stat": "skill", "bands": [{"minimum": 1, "capacity": 2}, {"minimum": 2, "capacity": 3}]}
}
""";

ComponentChecks.Run();
var setup = MatchSetupJson.Read(fixture);
var rolls = new Queue<int>(new[] { 1, 2, 2, 1, 5, 1 });
var match = new LocalMatch(setup, rolls.Dequeue);
Check(match.VisibleHand.Count == 0 && match.HandCapacity is null, "the handoff must hide the hand");
match.AcceptTurn();
Check(match.VisibleHand.Count == 3 && Deck(match, "hand").Remaining == 1, "setup draw must respect capacity");
Throws<InvalidOperationException>(() => match.PlayHandCard(0));
Arrive(match);
Check(match.EncounterCount == 2 && Deck(match, "field").Remaining == 1, "first visit must fill two slots");
Check(match.ActivePlayer.Stats["strength"] == 3, "field effects must respect the starting minimum");
match.ResolveEncounter();
Check(match.LastChallenge?.Outcome == ChallengeOutcome.Tie && match.ActivePlayer.Stats["tokens"] == 6,
    "the opposed trial must use its tie branch");
Check(match.MustDiscard && match.Phase == TurnPhase.End, "a lower stat must reduce hand capacity");
Throws<InvalidOperationException>(match.EndTurn);
match.DiscardExcessCard(0);
match.PlayHandCard(0);
Check(match.ActivePlayer.Stats["tokens"] == 8 && Deck(match, "hand").Discarded == 2,
    "playing and discarding hand cards must account for both cards");
match.EndTurn();
Check(match.VisibleHand.Count == 0 && match.LastChallenge is null, "handoff must hide private turn state");

match.AcceptTurn();
Check(match.ActivePlayer.Name == "B" && match.VisibleHand.Count == 0, "B must not see A's private cards");
Arrive(match);
Check(match.EncounterCount == 2 && match.NextEncounter?.Name == "Fixture collect" && Deck(match, "field").Remaining == 0,
    "the next visit must keep the old card and draw only one replacement");
match.ResolveEncounter();
Check(match.ActivePlayer.Inventory.Single().Name == "Fixture collect", "collected cards must remain visible");
match.ResolveEncounter();
Check(match.LastChallenge?.Outcome == ChallengeOutcome.Success && match.ActivePlayer.Stats["tokens"] == 8,
    "the fixed threshold must be met at equality");
match.EndTurn();

match.AcceptTurn();
Check(match.ActivePlayer.Stats["turns"] == 2 && match.ActivePlayer.Stats["tokens"] == 8 && match.VisibleHand.Count == 1,
    "repeatable turn effects must run and setup effects must not repeat");
Arrive(match);
Check(match.Winner?.Name == "A" && Deck(match, "field").Discarded == 2 && rolls.Count == 0,
    "an exhausted deck must still allow the finish and collected cards must stay out of discard");

var replay = new LocalMatch(setup, () => 1);
Check(replay.Winner is null && replay.Phase == TurnPhase.Handoff && replay.ActivePlayerIndex == setup.FirstPlayer &&
    replay.ActivePlayer.Progress == 0 && replay.VisibleHand.Count == 0 && Deck(replay, "field").Remaining == 3,
    "starting a new match from the same setup resets the winner, turn, progress and decks");

var failure = new LocalMatch(setup with
{
    Spaces = new[] { setup.Spaces[0] with { Draw = new FieldDraw("field", 1) } },
    Decks = new[] { new DeckSetup("field", new[] { "challenge" }), setup.Decks![1] },
    FirstPlayer = 1
}, () => 1);
failure.AcceptTurn();
Arrive(failure);
failure.ResolveEncounter();
Check(failure.LastChallenge?.Outcome == ChallengeOutcome.Failure && failure.ActivePlayer.Stats["tokens"] == 1,
    "a failed trial must apply the failure branch");

Throws<ArgumentException>(() => new LocalMatch(
    setup with { Decks = new[] { new DeckSetup("field", new[] { "missing" }), setup.Decks![1] } }, () => 1));
Throws<ArgumentException>(() => new LocalMatch(
    setup with { Spaces = new[] { setup.Spaces[0] with { Draw = new FieldDraw("hand", 2) } } }, () => 1));
Throws<JsonException>(() => MatchSetupJson.Read(fixture.Replace("\"amount\": 1", "\"other\": 1")));
Throws<JsonException>(() => MatchSetupJson.Read(fixture.Replace("\"firstPlayer\"", "\"unexpected\"")));
Throws<JsonException>(() => MatchSetupJson.Read("null"));
Check(MatchSetupJson.Read(fixture.Replace("""{"type": "changeStat", "stat": "tokens", "amount": 1}""",
    """{"stat": "tokens", "amount": 1, "type": "changeStat"}""")).Players[0].SetupEffects![0]
    is ChangeStatEffect { Stat: "tokens", Amount: 1 }, "effect types may follow their values in the scenario");

var route = new MatchSetup(
    new[] { new LocalPlayer("A", "start"), new LocalPlayer("B", "start") },
    new[]
    {
        new BoardSpace("start", "Start", new[] { new BoardLink("junction", "east", ContinueAs: "north") }),
        new BoardSpace("junction", "Junction", new[]
        {
            new BoardLink("finish", "north"),
            new BoardLink("start", "west")
        }),
        new BoardSpace("finish", "Finish", Array.Empty<BoardLink>(), ProgressReward: 1, IsFinish: true)
    },
    FirstPlayer: 0,
    ProgressGoal: 1);
var classic = new LocalMatch(route, () => 2);
classic.AcceptTurn();
classic.RollForMovement();
Check(classic.Destinations.Single().Id == "finish", "only the configured direction may change during movement");
Throws<ArgumentException>(() => classic.MoveTo("start"));
classic.MoveTo("finish");
classic.ResolveSpace();
Check(classic.Winner?.Name == "A", "a scenario with only board fields must still work");

var offer = new ChooseEffect("Pick an action", new[]
{
    new EffectOption("Unavailable", Array.Empty<MatchEffect>(), new[] { new StatRequirement("coins", 4) }),
    new EffectOption("Trade", new MatchEffect[]
    {
        new TradeEffect("coins", 2, "stock", 1),
        new RollTableEffect(new[]
        {
            new RollRange(1, 3, new MatchEffect[]
            {
                new ChooseEffect("Finish now?", new[]
                {
                    new EffectOption("Finish", new MatchEffect[] { new WinMatchEffect() })
                }, Optional: true)
            })
        }, AllowUnmatched: true)
    })
}, Optional: true);
var venue = new MatchSetup(
    new[] { new LocalPlayer("A", "hub"), new LocalPlayer("B", "hub") },
    new[]
    {
        new BoardSpace("hub", "Hub", new[] { new BoardLink("hub", "loop") }, Draw: new FieldDraw("table", 1))
    },
    FirstPlayer: 0,
    ProgressGoal: 10,
    Stats: new[] { new StatSetup("coins", "Coins", 3), new StatSetup("stock", "Stock", 0, Maximum: 1) },
    Cards: new[] { new CardSetup("fixture", "Fixture", Effects: new MatchEffect[]
    {
        offer,
        new TradeEffect("coins", 1, "stock", 1, new[] { new ChangeStatEffect("coins", 4) }),
        new ConditionalEffect(
            new[] { new StatRequirement("stock", 1) },
            new[] { new ChangeStatEffect("coins", 1) })
    }) },
    Decks: new[] { new DeckSetup("table", new[] { "fixture" }) });

var optional = new LocalMatch(venue, () => 2);
optional.AcceptTurn();
Arrive(optional);
optional.ResolveEncounter();
Check(optional.ChoicePrompt == "Pick an action" && optional.ChoiceOptions.Single().Index == 1,
    "only eligible options should be available at a suspended effect");
Check(Deck(optional, "table").Discarded == 0, "the source must stay in play while a choice is pending");
Throws<InvalidOperationException>(optional.ResolveEncounter);
Throws<InvalidOperationException>(() => optional.ChooseOption(0));
optional.ChooseOption(1);
Check(optional.ChoicePrompt == "Finish now?" && optional.LastTableRoll == 2 &&
    optional.ActivePlayer.Stats["coins"] == 1 && optional.ActivePlayer.Stats["stock"] == 1,
    "the trade and matching die range must run before the nested choice");
optional.SkipChoice();
Check(optional.Phase == TurnPhase.End && optional.ActivePlayer.Stats["coins"] == 6 &&
    optional.ActivePlayer.Stats["stock"] == 1 && Deck(optional, "table").Discarded == 1,
    "declining must resume the outer list, preserve an unaffordable exchange and discard the completed source");

var explicitWin = new LocalMatch(venue, () => 2);
explicitWin.AcceptTurn();
Arrive(explicitWin);
explicitWin.ResolveEncounter();
explicitWin.ChooseOption(1);
explicitWin.ChooseOption(0);
Check(explicitWin.Winner?.Name == "A" && explicitWin.ActivePlayer.Stats["coins"] == 1 &&
    Deck(explicitWin, "table").Discarded == 1, "an explicit victory must stop later effects and complete its source");

var access = new LocalMatch(venue with
{
    ProgressGoal = 1,
    Spaces = new[]
    {
        venue.Spaces[0] with
        {
            Links = new[]
            {
                new BoardLink("hub", "loop"),
                new BoardLink("gate", "toGate", Requirements: new[] { new StatRequirement("coins", 3) },
                    RequiredCards: new[] { "fixture" })
            }
        },
        new BoardSpace("gate", "Gate", Array.Empty<BoardLink>(), ProgressReward: 1, IsFinish: true,
            FinishCards: new[] { "fixture" })
    },
    Cards = new[] { new CardSetup("fixture", "Access fixture", Collect: true) }
}, () => 1);
access.AcceptTurn();
Arrive(access);
access.ResolveEncounter();
access.EndTurn();
access.AcceptTurn();
Arrive(access);
access.EndTurn();
access.AcceptTurn();
access.RollForMovement();
Check(access.Destinations.Count() == 2, "only the player with the collectible may enter the gated space");
access.MoveTo("gate");
access.ResolveSpace();
Check(access.Winner?.Name == "A", "the finish must recognize the required collectible");

var duelRolls = new Queue<int>(new[] { 1, 6, 1 });
var duel = new LocalMatch(venue with
{
    PlayerContest = new PlayerContestSetup(
        "coins", OnSuccess: new[] { new ChangeStatEffect("coins", -1, OtherPlayer: true) })
}, duelRolls.Dequeue);
duel.AcceptTurn();
duel.RollForMovement();
duel.MoveTo("hub");
Check(duel.CanMeetOtherPlayer, "co-located players should have a contest option");
duel.MeetOtherPlayer();
Check(duel.Phase == TurnPhase.End && duel.LastChallenge?.Outcome == ChallengeOutcome.Success &&
    duel.Players[0].Stats["coins"] == 3 && duel.Players[1].Stats["coins"] == 2 &&
    Deck(duel, "table").Remaining == 1, "the contest must use both rolls and replace the field action");

Throws<ArgumentException>(() => new LocalMatch(venue with
{
    Spaces = new[] { venue.Spaces[0] with { Effects = new[] { new RollTableEffect(new[]
    {
        new RollRange(1, 3, Array.Empty<MatchEffect>()), new RollRange(3, 6, Array.Empty<MatchEffect>())
    }) } } }
}, () => 1));

CheckInventoryLossRules();
if (args is ["--catalog", var catalog, ..])
    CatalogChecks.Run(catalog, args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null, args.Length > 4 ? args[4] : null);
else if (args is ["--routes", var crypt, var published])
    BoardRouteChecks.Run(crypt, published);
else if (args is ["--opponent-groups", var initialGroups, var retiredGroups])
    OpponentGroupChecks.Run(initialGroups, retiredGroups);
else if (args is ["--decisions", var decisionCatalog])
    DecisionChecks.Run(decisionCatalog);
else if (args is ["--field-conditions", var availableBoard, var unavailableBoard])
    FieldConditionChecks.Run(availableBoard, unavailableBoard);
else if (args is ["--composition", var firstVariant, var secondVariant])
    CompositionChecks.Run(firstVariant, secondVariant);
else if (args is ["--lower-ring", var lowerRing, ..])
    LowerRingChecks.Run(lowerRing, args.Length > 2 ? args[2] : null);
else if (args is ["--edited-displacement", var editedDisplacement])
    RosterChecks.CheckEditedDisplacement(editedDisplacement);
else if (args.Length > 0)
    Stage5Checks.Run(args[0], args.Length > 1 ? args[1] : null);
CheckOwnedProtectionAndVictories();
Console.WriteLine("LOCAL_MATCH_CHECKS_OK");

static void CheckOwnedProtectionAndVictories()
{
    var charm = new CardSetup("charm", "Charm", Collect: true, ResolutionOrder: 5,
        FieldEntryRules: new[] { new FieldEntryRule(new[] { "spring" }, Array.Empty<MatchEffect>(),
            Alignment: "evil", PreventHealthLoss: true) },
        AutomaticVictories: new[] { "shades" });
    var shade = new CardSetup("shade", "Shade", Effects: new[] { new ChallengeEffect("magic", 2, IsCombat: true) },
        RemainUnlessWon: true, EncounterKind: "shades", ResolutionOrder: 2);
    var scout = shade with
    {
        Id = "scout", Name = "Scout", EncounterKind = "scouts",
        Effects = new[] { new ChallengeEffect("magic", 2,
            OnSuccess: new[] { new ChangeStatEffect("health", -1) }, IsCombat: true) }
    };
    var spring = new BoardSpace("spring", "Spring", Array.Empty<BoardLink>(),
        Effects: new MatchEffect[] { new ChangeStatEffect("health", -1), new ChangeStatEffect("score", 1) });
    var setup = new MatchSetup(
        new[] { new LocalPlayer("Keeper", "start", Alignment: "evil", InitialCards: new[] { charm.Id }),
            new LocalPlayer("Other", "start") },
        new[] { new BoardSpace("start", "Start", new[] { new BoardLink(spring.Id, "forward") }), spring },
        0, 1, Stats: new[] { new StatSetup("health", "Health", 4), new StatSetup("score", "Score", 0),
            new StatSetup("magic", "Magic", 2) }, Cards: new[] { charm, shade, scout });
    var dice = new Queue<int>(new[] { 1 });
    var visit = new LocalMatch(setup, dice.Dequeue);
    visit.AcceptTurn();
    Arrive(visit);
    Check(visit.ActivePlayer.Stats["health"] == 4 && visit.ActivePlayer.Stats["score"] == 1,
        "a field protection cancels only the owner's health loss");

    var mixed = setup with
    {
        Spaces = new[] { setup.Spaces[0], spring with { Draw = new FieldDraw("events", 3) } },
        Decks = new[] { new DeckSetup("events", new[] { scout.Id, shade.Id, shade.Id }) }
    };
    dice = new Queue<int>(new[] { 1, 4 });
    var encounter = new LocalMatch(mixed, dice.Dequeue);
    encounter.AcceptTurn();
    Arrive(encounter);
    encounter.ResolveEncounter();
    Check(encounter.EncounterCount == 1 && encounter.NextEncounter?.Id == scout.Id &&
        encounter.Decks.Single().Discarded == 2 && dice.Count == 1,
        "defeat both matching foes without rolling and retain the unrelated foe");
    encounter.ResolveEncounter();
    Check(encounter.Phase == TurnPhase.End && encounter.LastChallenge?.Outcome == ChallengeOutcome.Success &&
        encounter.ActivePlayer.Stats["health"] == 3 && dice.Count == 0,
        "ordinary combat and its health loss are unaffected by field protection");
}

static void CheckInventoryLossRules()
{
    var protection = new FieldEntryRule(new[] { "counter" }, new MatchEffect[]
    {
        new RollTableEffect(new[]
        {
            new RollRange(5, 7, new MatchEffect[] { new CancelInventoryLossEffect() }),
            new RollRange(8, 16, new MatchEffect[] { new ChangeStatEffect("score", -1) })
        }, Sides: 8, Count: 2, AllowUnmatched: true)
    }, LossResource: "item");
    var setup = new MatchSetup(
        new[] { new LocalPlayer("A", "start", InitialCards: new[] { "tool", "guide" }), new LocalPlayer("B", "start") },
        new[]
        {
            new BoardSpace("start", "Start", new[] { new BoardLink("counter", "forward") }),
            new BoardSpace("counter", "Counter", Array.Empty<BoardLink>(), Effects: new MatchEffect[]
            {
                new ChangeStatEffect("score", 1),
                new InventoryLossEffect("item"),
                new ChangeStatEffect("score", 2)
            })
        }, 0, 1,
        Stats: new[] { new StatSetup("score", "Score", 0) },
        Cards: new[] { new CardSetup("tool", "Tool", Collect: true, CardLossRules: new[] { protection }),
            new CardSetup("guide", "Guide", Collect: true, IsCompanion: true) });

    var dice = new Queue<int>(new[] { 3, 4 });
    var success = new LocalMatch(setup, () => 1, rollCustomDie: sides =>
    {
        Check(sides == 8, "protection must use the configured die");
        return dice.Dequeue();
    });
    success.AcceptTurn();
    Arrive(success);
    Check(dice.Count == 0 && success.LastTableRoll == 7 &&
        success.ActivePlayer.Inventory.Count == 2 && success.ActivePlayer.Stats["score"] == 3,
        "cancel only the pending loss, preserving other effects on the field");

    var failure = new LocalMatch(setup, () => 1, rollCustomDie: _ => 4);
    failure.AcceptTurn();
    Arrive(failure);
    Check(failure.ChoiceOptions.Single().Label == "Tool", "an item loss must exclude the companion");
    failure.ChooseOption(0);
    Check(failure.ActivePlayer.Inventory.Single().Id == "guide" && failure.ActivePlayer.Stats["score"] == 2,
        "the failure branch and the rest of the field must both execute");

    var otherResource = ReplaceLoss(new InventoryLossEffect("companion"));
    Check(otherResource.ChoiceOptions.Single().Label == "Guide" && otherResource.LastTableRoll is null,
        "a protection rule must match the configured loss resource");
    var noLoss = ReplaceLoss(new ChangeStatEffect("score", 4));
    Check(noLoss.ChoicePrompt is null && noLoss.ActivePlayer.Stats["score"] == 4 && noLoss.LastTableRoll is null,
        "entering the configured field alone must not trigger protection");

    var companionLoss = setup with
    {
        Stats = new[] { new StatSetup("health", "Health", 4) },
        Spaces = new[] { setup.Spaces[0], setup.Spaces[1] with { Effects = new[] { new GroupEffect("companion", new[] { new InventoryLossEffect("selected") }) } } },
        Cards = new[] { setup.Cards![0] with { CardLossRules = new[]
        {
            protection with { LossResource = "companion", Effects = new[] { new CancelInventoryLossEffect() } }
        } }, setup.Cards[1] }
    };
    var preservesCompanion = new LocalMatch(companionLoss, () => 1);
    preservesCompanion.AcceptTurn();
    Arrive(preservesCompanion);
    Check(preservesCompanion.Phase == TurnPhase.End && preservesCompanion.ActivePlayer.Inventory.Count == 2,
        "a selected companion loss must also allow protection");

    foreach (var area in new[] { "inner", "outer" })
    {
        var afterArrival = new ConditionalEffect(Array.Empty<StatRequirement>(), new MatchEffect[]
        {
            new GroupEffect("inventory", new[] { new InventoryLossEffect("selected") })
        }, AreaChanged: true);
        var crossing = companionLoss with { Spaces = new[]
        {
            setup.Spaces[0],
            setup.Spaces[1] with { Area = "outer", Effects = new[]
                { new RelocateEffect("arrival", false, OnArrival: new[] { afterArrival }) } },
            new BoardSpace("arrival", "Arrival", Array.Empty<BoardLink>(), Area: area)
        } };
        var moved = new LocalMatch(crossing, () => 1);
        moved.AcceptTurn();
        Arrive(moved);
        Check(moved.ActivePlayer.SpaceId == "arrival" && moved.Phase == TurnPhase.End &&
            moved.ActivePlayer.Inventory.Count == (area == "outer" ? 2 : 1) &&
            moved.ActivePlayer.Inventory.Any(card => card.Id == "guide"),
            "arrival reactions require an actual area change and retain the departure field for loss protection");
    }
    Console.WriteLine("INVENTORY_LOSS_RULES_OK");

    LocalMatch ReplaceLoss(MatchEffect effect)
    {
        var variant = setup with { Spaces = new[] { setup.Spaces[0], setup.Spaces[1] with { Effects = new[] { effect } } } };
        var match = new LocalMatch(variant, () => 1,
            rollCustomDie: _ => throw new InvalidOperationException("Unexpected protection roll."));
        match.AcceptTurn();
        Arrive(match);
        return match;
    }
}

static void Arrive(LocalMatch match)
{
    match.RollForMovement();
    match.MoveTo(match.Destinations.Single().Id);
    match.ResolveSpace();
}

static DeckStatus Deck(LocalMatch match, string id) => match.Decks.Single(deck => deck.Id == id);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void Throws<T>(Action action) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }

    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
