using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class Stage5Checks
{
    private const string Encounter = "encounters";
    private const string Gold = "podstawka.zdarzenia_4.r02_c05";
    private const string Swamp = "podstawka.bagna_polnoc";
    private const string Cyklop = "podstawka.zdarzenia_2.r01_c01";
    private const string Storm = "podstawka.zdarzenia_1.r01_c01";
    private const string Tax = "podstawka.zdarzenia_1.r01_c02";
    private const string Tree = "podstawka.zdarzenia_8.r03_c03";
    private const string Chochlik = "podstawka.zdarzenia_7.r03_c04";

    public static void Run(string path, string? editedPath)
    {
        var setup = MatchFixture.Read(path);
        Check(setup.Cards?.Count == 26 && setup.Spaces.Count == 57, "expected real card and board data");
        Check(setup.Players[0].InitialStats!["power"] == 3 && setup.Players[1].InitialStats!["power"] == 5,
            "character stats come from reviewed cards");

        var play = new LocalMatch(WithDeck(setup, Gold, Gold), Roll(1, 3, 1, 1, 6));
        Arrive(play, "podstawka.uroczysko");
        play.ResolveEncounter();
        Check(play.ActivePlayer.Stats["gold"] == 2, "one gold and the discard must resolve");
        play.EndTurn();
        Arrive(play, "podstawka.uroczysko");
        Drain(play);
        play.EndTurn();
        Arrive(play, "podstawka.step_poludnie");
        Drain(play);
        play.EndTurn();
        Arrive(play, "podstawka.step_poludnie");
        Drain(play);
        play.EndTurn();
        Arrive(play, "podstawka.studnia_wiecznosci");
        Check(play.Winner?.Name == "Awanturnik", "local play must reach the named result");

        var weapon = new LocalMatch(WithDeck(setup, Cyklop), Roll(1, 2, 6, 1));
        Arrive(weapon, "podstawka.uroczysko");
        weapon.ResolveEncounter();
        weapon.ChooseOption(weapon.Decision!.Options.Single(option => option.Index == 1).Id);
        Check(weapon.LastChallenge?.Roll == 6 && weapon.LastChallenge.OpponentRoll == 1 &&
            weapon.Decks.Single(deck => deck.Id == Encounter).Discarded == 1,
            "the optional high roll must consume two own dice and one foe die");

        var helmet = new LocalMatch(WithDeck(setup, Cyklop), Roll(1, 1, 6, 1));
        Arrive(helmet, "podstawka.uroczysko");
        helmet.ResolveEncounter();
        helmet.ChooseOption(helmet.Decision!.Options.Single(option => option.Index == 0).Id);
        helmet.ChooseOption(helmet.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(helmet.ActivePlayer.Stats["health"] == 4 && helmet.LastChallenge?.Outcome == ChallengeOutcome.Failure &&
            helmet.Decks.Single(deck => deck.Id == Encounter).Discarded == 0, "helmet retains life and the foe remains");

        var swamp = FieldFixture(setup, "podstawka.dolina_czaszek", Swamp, 1);
        swamp = swamp with { Players = new[] { swamp.Players[0], swamp.Players[1] with
            { InitialCards = setup.Players[0].InitialCards } } };
        var protectedBarbarian = new LocalMatch(swamp, Roll(1, 2));
        Arrive(protectedBarbarian, Swamp);
        Check(protectedBarbarian.ActivePlayer.Inventory.Count == 1, "2 must preserve the item");
        var failedProtection = new LocalMatch(swamp, Roll(1, 3));
        Arrive(failedProtection, Swamp);
        failedProtection.ChooseOption(failedProtection.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(failedProtection.ActivePlayer.Inventory.Count == 0, "3 must allow the field loss");
        var withoutAbility = new LocalMatch(swamp with
        {
            Players = new[] { swamp.Players[0], swamp.Players[1] with { CardLossRules = null } }
        }, Roll(1));
        Arrive(withoutAbility, Swamp);
        Check(withoutAbility.Decision is not null && withoutAbility.LastTableRoll is null,
            "removing the assignment must remove the special roll");

        var storm = new LocalMatch(WithDeck(setup, Storm, Gold), Roll(1));
        Arrive(storm, "podstawka.uroczysko");
        storm.ResolveEncounter();
        Check(storm.Phase == TurnPhase.End, "storm must end the drawing player's current turn");
        storm.EndTurn();
        Check(storm.ActivePlayerIndex == 0, "the other player in the same ring skips their next turn");
        var differentRing = setup with { Players = new[] { setup.Players[0],
            setup.Players[1] with { StartSpace = "podstawka.dolina_czaszek" } } };
        var stormElsewhere = new LocalMatch(WithDeck(differentRing, Storm), Roll(1));
        Arrive(stormElsewhere, "podstawka.uroczysko");
        stormElsewhere.ResolveEncounter();
        stormElsewhere.EndTurn();
        Check(stormElsewhere.ActivePlayerIndex == 1, "the other ring is unaffected");

        var taxSetup = setup with { Players = new[] { setup.Players[0], setup.Players[1] with
            { InitialStats = new Dictionary<string, int> { ["power"] = 5, ["magic"] = 1, ["gold"] = 0 } } } };
        var tax = new LocalMatch(WithDeck(taxSetup, Tax), Roll(1, 2));
        Arrive(tax, "podstawka.uroczysko");
        tax.ResolveEncounter();
        Check(tax.Players[0].Stats["gold"] == 0 && tax.Players[0].Stats["health"] == 4 &&
            tax.Players[1].Stats["health"] == 3, "tax must pay or lose life individually");

        var treatment = setup with { Players = new[] { setup.Players[0] with
            { SetupEffects = new MatchEffect[] { new ChangeStatEffect("health", -2) } }, setup.Players[1] } };
        var tree = new LocalMatch(WithDeck(treatment, Tree), Roll(1));
        Arrive(tree, "podstawka.uroczysko");
        tree.ResolveEncounter();
        tree.ChooseOption(tree.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(tree.ActivePlayer.Stats["health"] == 3 && tree.Decks.Single(deck => deck.Id == Encounter).Discarded == 0,
            "tree heals once and retains its remaining stock");
        var imp = new LocalMatch(WithDeck(setup, Chochlik), Roll(1));
        Arrive(imp, "podstawka.uroczysko");
        imp.ResolveEncounter();
        imp.ChooseOption(imp.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(imp.ActivePlayer.Stats["health"] == 3 && imp.ActivePlayer.Stats["magic"] == 5 &&
            imp.ActivePlayer.Inventory.Any(c => c.Id == Chochlik) && imp.HandCapacity == 2,
            "recruitment must debit life, grant magic and apply the agreed spell limit");

        CheckAdditionalMechanics(setup);
        if (editedPath is not null)
        {
            var edited = MatchFixture.Read(editedPath);
            var editedSwamp = swamp with
            {
                Players = new[] { swamp.Players[0], swamp.Players[1] with
                    { CardLossRules = edited.Players[1].CardLossRules } }
            };
            var changed = new LocalMatch(editedSwamp, Roll(1, 2));
            Arrive(changed, Swamp);
            changed.ChooseOption(changed.Decision!.Options.Single(option => option.Index == 0).Id);
            Check(changed.ActivePlayer.Inventory.Count == 0,
                "changing an editor roll range must alter the result with the same roll");
            Console.WriteLine("STAGE5_EDITED_RULE_CHECK_OK");
        }
        Console.WriteLine("STAGE5_CATALOG_CHECKS_OK");
    }

    private static void CheckAdditionalMechanics(MatchSetup setup)
    {
        const string grove = "podstawka.uroczysko";
        const string tavern = "podstawka.karczma";
        const string cave = "podstawka.zdarzenia_8.r03_c04";
        const string alchemist = "podstawka.zdarzenia_7.r03_c03";
        const string dice = "podstawka.zdarzenia_6.r02_c04";
        const string sword = "podstawka.zdarzenia_6.r02_c03";
        const string moving = "podstawka.wyposazenie_i_zaklecia.r03_c03";
        const string counter = "podstawka.wyposazenie_i_zaklecia.r03_c01";
        var arondight = setup with { Players = new[] { setup.Players[0] with
            { InitialCards = new[] { sword } }, setup.Players[1] } };
        var wolf = new LocalMatch(WithDeck(arondight, cave), Roll(1, 6, 6, 1));
        Arrive(wolf, grove);
        wolf.ResolveEncounter();
        wolf.ChooseOption(wolf.Decision!.Options.Single(option => option.Index == 0).Id);
        wolf.ChooseOption(wolf.Decision!.Options.Single(option => option.Index == 2).Id);
        Check(wolf.LastChallenge?.Total == 11 && wolf.LastChallenge.Target == 11 &&
            wolf.Decks.Single(deck => deck.Id == Encounter).Discarded == 0,
            "Arondight adds two against the wolf in the cave, and the cave stays after a tie");

        var sale = new LocalMatch(WithDeck(setup, alchemist), Roll(1));
        Arrive(sale, grove);
        sale.ResolveEncounter();
        sale.SellItem(sale.SaleOptions.Single().Index);
        Check(sale.ActivePlayer.Inventory.Single().Id == alchemist && sale.ActivePlayer.Stats["gold"] == 2,
            "the selected equipment is traded for a gold piece");

        var bridge = FieldFixture(setup, "podstawka.wejscie_zachod", "podstawka.pulapka", 0);
        bridge = bridge with { Players = new[] { bridge.Players[0] with { InitialCards = new[] { dice } }, bridge.Players[1] } };
        var trap = new LocalMatch(bridge, Roll(1, 1, 2));
        Arrive(trap, "podstawka.pulapka");
        trap.ChooseOption(trap.Decision!.Options.Single(option => option.Index == 1).Id);
        Check(trap.LastTableRoll == 0 && trap.ActivePlayer.SpaceId == "podstawka.pulapka",
            "the trap subtracts the boosted stat and a zero leaves the player on the trap");

        var fortune = FieldFixture(setup, tavern, "podstawka.grod", 0);
        var nature = new LocalMatch(fortune, Roll(1, 3));
        Arrive(nature, "podstawka.grod");
        nature.ChooseOption(nature.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(nature.Players[0].Alignment == "evil" && nature.AlignmentMarker(0) is { Alignment: "evil", Side: CardSide.Front },
            "the alignment marker uses the side set in the catalog");
        var stone = new LocalMatch(WithDeck(fortune), Roll(1, 2, 1, 1, 1));
        Arrive(stone, "podstawka.grod");
        stone.ChooseOption(stone.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(setup.Cards!.Any(card => card.Id == stone.ActivePlayer.StatusCardId && card.Name == "Zaklęty w Kamień") && stone.ActivePlayer.Inventory.Count == 0 &&
            stone.ActivePlayer.Stats["gold"] == 0 && stone.VisibleHand.Single().CanPlay == false,
            "a petrified player leaves items and gold, keeps the spell and cannot cast it");
        for (var i = 0; i < 3; i++)
        {
            stone.EndTurn();
            stone.AcceptTurn();
            stone.RollForMovement();
            stone.MoveTo(stone.Destinations.First().Id);
            stone.ResolveSpace();
            Drain(stone);
            stone.EndTurn();
            stone.AcceptTurn();
            Check(stone.Phase == TurnPhase.End, "a petrified turn has no movement");
        }
        stone.EndTurn();
        Check(stone.Players[0].StatusCardId is null, "the marker is removed after three affected turns");

        var spells = WithDeck(setup, cave) with
        {
            Players = new[] { setup.Players[0], setup.Players[1] with
            {
                InitialStats = new Dictionary<string, int> { ["power"] = 5, ["magic"] = 3 },
                SetupEffects = new[] { new DrawHandEffect("spells", 1) }
            }}
        };
        var magic = new LocalMatch(spells, Roll(1, 1));
        Arrive(magic, grove);
        magic.ResolveEncounter();
        magic.SkipChoice();
        magic.EndTurn();
        Arrive(magic, "podstawka.mokradla_poludnie");
        magic.EndTurn();
        magic.AcceptTurn();
        Check(magic.VisibleHand.Single().Name == "Władca Zdarzeń" && magic.VisibleHand.Single().CanPlay,
            "a revealed encounter can be selected at turn start");
        magic.PlayHandCard(0);
        magic.ChooseOption(magic.Decision!.Options.Single(option => option.Index == 0).Id);
        magic.ChooseOption(magic.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(magic.Phase == TurnPhase.SpellReaction && magic.VisibleHand.Count == 0, "reaction hides the caster's hand");
        magic.AcceptSpellReaction();
        Check(magic.MayCounter, "another player possesses the counter spell");
        magic.ResolveSpellReaction(true);
        Check(magic.Phase == TurnPhase.Roll && magic.Decks.Single(deck => deck.Id == "spells").Discarded == 2 &&
            spells.Decks!.Single(deck => deck.Id == "spells").Cards.SequenceEqual(new[] { moving, counter }),
            "countering consumes both cards and returns to the caster's phase");

        var theft = new LocalMatch(WithDeck(spells) with { FirstPlayer = 1 }, Roll(1, 3));
        Arrive(theft, "podstawka.mokradla_poludnie");
        theft.EndTurn();
        theft.AcceptTurn();
        theft.RollForMovement();
        theft.MoveTo("podstawka.mokradla_poludnie");
        Check(theft.CanStealSpell, "the encounter alternative must honor the free hand slot");
        theft.StealSpell();
        Check(theft.Phase == TurnPhase.End && theft.VisibleHand.Count == 2 && theft.LastChallenge is null,
            "the spell changes hands without an attack");

        var attack = new LocalMatch(setup with
        {
            FirstPlayer = 1,
            Players = new[] { setup.Players[0] with { StartSpace = grove },
                setup.Players[1] with { StartSpace = tavern } }
        }, Roll(1, 6, 1, 6, 1));
        attack.AcceptTurn();
        attack.RollForMovement();
        attack.MoveTo(grove);
        attack.MeetOtherPlayer();
        attack.ChooseOption(attack.Decision!.Options.Single(option => option.Index == 0).Id); // The defending character rolls once.
        attack.ChooseOption("gold");
        Check(attack.Decision?.Kind == DecisionKind.CombatRepeat, "taking gold must offer a second attack");
        attack.ChooseOption(attack.Decision!.Options.Single(option => option.Index == 0).Id);
        attack.ChooseOption(attack.Decision!.Options.Single(option => option.Index == 0).Id);
        attack.ChooseOption("health");
        attack.SkipChoice(); // Decline the defender's helmet.
        Check(attack.Phase == TurnPhase.End && attack.Players[0].Stats["health"] == 3 &&
            attack.Players[1].Stats["gold"] == 2, "the second attack resolves once and then ends the encounter");
    }

    private static MatchSetup FieldFixture(MatchSetup setup, string start, string destination, int firstPlayer)
    {
        return setup with
        {
            FirstPlayer = firstPlayer,
            Players = setup.Players.Select(player => player with { StartSpace = start }).ToArray(),
            Spaces = setup.Spaces.Select(space => space.Id == start ? space with
            {
                Links = new[] { new BoardLink(destination, "toward") }
            } : space).ToArray()
        };
    }

    private static MatchSetup WithDeck(MatchSetup setup, params string[] cards) => setup with
    {
        Decks = setup.Decks!.Select(deck => deck.Id == Encounter ? deck with { Cards = cards, Shuffle = false } : deck).ToArray()
    };

    private static void Arrive(LocalMatch match, string destination)
    {
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(destination);
        match.ResolveSpace();
    }

    private static void Drain(LocalMatch match)
    {
        while (match.Decision is not null || match.Phase == TurnPhase.Encounter)
        {
            if (match.Decision?.Optional == true)
                match.SkipChoice();
            else if (match.Decision is not null)
                match.ChooseOption(match.Decision!.Options[0].Id);
            else
                match.ResolveEncounter();
        }
    }

    private static Func<int> Roll(params int[] rolls) => new Queue<int>(rolls).Dequeue;

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
