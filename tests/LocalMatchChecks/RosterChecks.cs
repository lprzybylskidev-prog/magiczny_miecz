using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class RosterChecks
{
    private const string SpellDeck = "spells";
    private static readonly StatSetup[] Stats =
    {
        new("power", "Power", 3), new("magic", "Magic", 3), new("health", "Health", 4), new("gold", "Gold", 1)
    };

    public static void Run(MatchSetup setup, Func<NewGameDraft, LocalMatch>? createMatch = null)
    {
        var pool = setup.CharacterPool ?? throw new InvalidOperationException("Missing roster");
        Check(pool.Count == 8 && pool.Select(player => player.CharacterCard).Distinct().Count() == 8,
            "eight characters have independent card IDs");
        Check(pool.All(player => setup.Spaces.Any(space => space.Id == player.StartSpace)),
            "all characters begin within the active ring");
        var draft = new NewGameDraft(setup);
        Check(!draft.Ready && draft.Slots.Count == 2 && !draft.CanRemoveSlot && draft.Capacity == 6,
            "the draft begins with two unassigned slots and supports up to six");
        var firstId = draft.Slots[0].Id;
        var secondId = draft.Slots[1].Id;
        draft.SelectCharacter(firstId, pool[0]);
        Check(draft.IsAvailable(firstId, pool[0]) && !draft.IsAvailable(secondId, pool[0]) && !draft.Ready,
            "a selected character is only available in their own slot");
        draft.SelectCharacter(secondId, pool[1]);
        Check(draft.Ready, "a full draft is ready");

        Check(draft.Rename(firstId, "  E\u0301wa 🧙‍♀️  ") is null && draft.Slot(firstId).Name == "Éwa 🧙‍♀️",
            "names are trimmed and normalized");
        Check(draft.Rename(secondId, "éWA 🧙‍♀️") is not null && draft.Rename(secondId, "  ") is not null &&
            draft.Slot(secondId).Name == "Gracz 2", "duplicates and blank names leave the previous name intact");
        var longName = string.Concat(Enumerable.Repeat("👩‍🚀", 24));
        Check(draft.Rename(secondId, longName) is null && draft.Rename(secondId, longName + "a") is not null,
            "the 24-character limit uses graphemes");
        Check(draft.Rename(secondId, " Gracz 3 ") is null, "manual names may use a free default name");
        var added = draft.AddSlot();
        Check(added.Name == "Gracz 1" && !draft.Ready, "reuse the first free default name");
        var random = new Random(131);
        var drawn = draft.DrawCharacter(added.Id, pool[2], random);
        Check(drawn is not null && drawn != pool[2] && drawn != pool[0] && drawn != pool[1] &&
            draft.Slot(added.Id).Character is null, "a draw excludes occupied cards and the preview without committing");
        draft.SelectCharacter(added.Id, pool[2]);
        draft.SelectCharacter(added.Id, drawn!);
        Check(draft.AssignedSlot(pool[2]) is null && draft.AssignedSlot(drawn!)?.Id == added.Id,
            "committing releases the previous character");

        draft.RemoveSlot(firstId);
        Check(!draft.CanDrawCharacter(firstId) && draft.DrawCharacter(firstId, null, random) is null,
            "a removed slot cannot draw");
        var players = draft.CreateSetup().Players;
        Check(draft.Ready && draft.AssignedSlot(pool[0]) is null &&
            draft.Slots.Select(slot => slot.Id).SequenceEqual(new[] { secondId, added.Id }) &&
            players.Select(player => player.Name).SequenceEqual(new[] { "Gracz 3", "Gracz 1" }) &&
            players.Select(player => player.CharacterCard).SequenceEqual(new[] { pool[1].CharacterCard, drawn!.CharacterCard }),
            "removal releases the character and preserves the surviving IDs, names and order");
        Check(draft.AddSlot().Id > added.Id, "removed identifiers are never reused");

        for (var first = 0; first < pool.Count; first++)
        for (var second = first + 1; second < pool.Count; second++)
        {
            var lineup = new NewGameDraft(setup);
            while (lineup.CanAddSlot)
                lineup.AddSlot();
            var selected = pool.Where((_, index) => index != first && index != second).ToArray();
            for (var slot = 0; slot < selected.Length; slot++)
                lineup.SelectCharacter(lineup.Slots[slot].Id, selected[slot]);
            var match = createMatch?.Invoke(lineup) ?? Match(lineup.CreateSetup());
            Check(match.Players.Select(player => player.SpaceId).SequenceEqual(selected.Select(character => character.StartSpace)),
                "a completed draft starts every player on their configured field");
        }

        var six = pool.Where((_, index) => index >= 2).ToArray();
        var party = Match(setup with
        {
            Players = six,
            Decks = setup.Decks!.Select(deck => deck.Id == "encounters" ? deck with { Cards = Array.Empty<string>() } : deck).ToArray()
        });
        for (var turn = 0; turn < six.Length; turn++)
        {
            Check(party.ActivePlayer.Name == six[turn].Name && party.VisibleHand.Count == 0, "handoff preserves order and hides the hand");
            party.AcceptTurn();
            Check(party.VisibleHand.Count == six[turn].StartingSpells, "the correct player receives their starting spells");
            if (six[turn].Name == "Książę")
                Check(party.ActivePlayer.Stats["gold"] == 5 && party.ActivePlayer.Inventory.Count == 2, "the prince has his starting gear");
            if (six[turn].Name == "Zdobywca")
                Check(party.ActivePlayer.Inventory.Select(card => card.Name).SequenceEqual(new[] {"Miecz", "Tarcza"}),
                    "the conqueror has his starting gear");
            party.RollForMovement();
            var field = party.Destinations.First();
            party.MoveTo(field.Id);
            if (party.CanSkipFieldFaceDown)
                party.SkipFieldFaceDown();
            else
                party.ResolveSpace();
            while (party.Decision is not null)
                party.ChooseOption(party.Decision!.Options[0].Id);
            Check(party.Phase == TurnPhase.End, "test move resolves before handoff");
            party.EndTurn();
        }
        Check(party.ActivePlayerIndex == 0, "the sixth player hands off to the first");

        CheckTargetSelection();
        CheckStartingSpellsAndResistance();
        CheckEncounterAbilities();
        CheckFaceDownDraw();
        CheckRetryAndSpoils();
        CheckEquipmentRecovery();
        Console.WriteLine("ROSTER_CHECKS_OK");
    }

    public static void CheckEditedDisplacement(string path)
    {
        var setup = MatchFixture.Read(path);
        var rule = setup.CharacterPool!.Single(character => character.DisplaceDefeated is not null).DisplaceDefeated;
        Check(rule is { Sides: 8 }, "updated scenario contains the new die size");

        var players = Players(2);
        players[0] = players[0] with { DisplaceDefeated = rule };
        players[1] = players[1] with { StartSpace = "hall" };
        var dice = new Queue<int>(new[] { 1, 6, 1 });
        var match = new LocalMatch(Fixture(players) with
        {
            Spaces = new[] { Loop() with { Links = new[] { new BoardLink("hall", "forward") } },
                new BoardSpace("hall", "Hall", new[] { new BoardLink("exit", "forward") }),
                new BoardSpace("exit", "Exit", Array.Empty<BoardLink>()) }
        }, dice.Dequeue, rollCustomDie: sides => sides == 8 ? 1 : throw new InvalidOperationException("Expected eight sides"));
        Arrive(match);
        match.MeetOtherPlayer(1);
        match.ChooseOption("gold");
        match.ChooseOption("displace");
        match.ChooseOption("exit");
        Check(match.Players[1].SpaceId == "exit" && match.LastTableRoll == 1, "the edited die actually controls displacement");
        Console.WriteLine("EDITED_DISPLACEMENT_OK");
    }

    private static void CheckTargetSelection()
    {
        var players = Players(6);
        players[1] = players[1] with { StartSpace = "remote" };
        var setup = Fixture(players) with
        {
            Spaces = new[] { Loop(), new BoardSpace("remote", "Remote", Array.Empty<BoardLink>()) }
        };
        var match = Match(setup, 1, 6, 1);
        Arrive(match);
        Check(match.EncounterPlayers.SequenceEqual(new[] { 2, 3, 4, 5 }), "only same-field participants are valid targets");
        match.MeetOtherPlayer(4);
        match.ChooseOption("gold");
        Check(match.Players[4].Stats["gold"] == 0 && match.Players[2].Stats["gold"] == 1 &&
            match.Players[0].Stats["gold"] == 2, "spoils only affect the chosen target");
    }

    private static void CheckStartingSpellsAndResistance()
    {
        var players = Players(6);
        players[0] = players[0] with { StartingSpells = 1, SpellReserve = 1 };
        players[4] = players[4] with { SpellDefense = new DiceTrial(1, 8, new[] { new DiceRange(2, 3) }) };
        var spell = new CardSetup("heal", "Heal", HandTiming: HandTiming.RestorePlayer);
        var reserve = new CardSetup("reserve", "Reserve", HandTiming: HandTiming.CounterSpell);
        var setup = Fixture(players) with
        {
            Cards = new[] { spell, reserve },
            SpellDeck = SpellDeck,
            Decks = new[] { new DeckSetup(SpellDeck, new[] { spell.Id, reserve.Id }, IsPrivate: true) }
        };
        var match = new LocalMatch(setup, () => 1, rollCustomDie: sides =>
            sides == 8 ? 3 : throw new InvalidOperationException("Changed resistance die type"));
        match.AcceptTurn();
        match.PlayHandCard(0);
        match.ChooseOption(match.Decision!.Options.Single(option => option.Target?.Player == 4).Id);
        for (var index = 1; index <= 4; index++)
        {
            Check(match.ReactionPlayer == index && match.VisibleHand.Count == 0, "reactions follow the table order");
            match.AcceptSpellReaction();
            if (index < 4)
                match.ResolveSpellReaction(counter: false);
        }
        Check(match.MayResistSpell, "only the targeted defender can use resistance");
        match.TryResistSpell();
        Check(match.Phase == TurnPhase.Roll && match.VisibleHand.Single().Name == reserve.Name,
            "successful resistance cancels the spell and the caster replenishes the reserve");
        foreach (var roll in new[] { 3, 4 })
        {
            var used = 0;
            var compulsory = new LocalMatch(setup with
            {
                Players = players.Select((player, index) => index == 4 ? player with { OptionalSpellDefense = false } : player).ToArray()
            }, () => 1, rollCustomDie: sides =>
            {
                Check(sides == 8, "the compulsory defense rolls its configured die");
                used++;
                return roll;
            });
            compulsory.AcceptTurn();
            compulsory.PlayHandCard(0);
            compulsory.ChooseOption(compulsory.Decision!.Options.Single(option => option.Target?.Player == 4).Id);
            for (var index = 1; index < 4; index++)
            {
                compulsory.AcceptSpellReaction();
                compulsory.ResolveSpellReaction(counter: false);
            }
            Check(used == 0, "only the target attempts a defense");
            compulsory.AcceptSpellReaction();
            Check(used == 1 && !compulsory.MayResistSpell && compulsory.SpellDefenseRoll == roll &&
                    compulsory.Phase == (roll == 3 ? TurnPhase.Roll : TurnPhase.SpellReaction),
                "mandatory success cancels the spell and a failed mandatory roll leaves the normal response available");
        }
    }

    private static void CheckEncounterAbilities()
    {
        var enemy = new CardSetup("spectre", "Spectre", RemainUnlessWon: true, ResolutionOrder: 3, EncounterKind: "ghost",
            Effects: new MatchEffect[] { new ChallengeEffect("magic", 10, RollAgainst: true, IsCombat: true,
                OnFailure: new[] { new ChangeStatEffect("health", -1) }) });
        var space = Loop(new FieldDraw("events", 1));
        var players = Players(2);
        players[0] = players[0] with { EncounterAbilities = new[] { new EncounterAbility("ghost",
            Optional: true, VictoryRoll: new DiceTrial(1, 6, new[] { new DiceRange(2, 3) })) } };
        var setup = Fixture(players) with { Spaces = new[] { space }, Cards = new[] { enemy },
            Decks = new[] { new DeckSetup("events", new[] { enemy.Id }) } };
        var success = Match(setup, 1, 2);
        Arrive(success);
        success.ResolveSpace();
        success.ResolveEncounter();
        success.ChooseOption(success.Decision!.Options.Single(option => option.Encounter == EncounterResponse.RollForVictory).Id);
        Check(success.Phase == TurnPhase.End && success.ActivePlayer.Stats["health"] == 4 &&
            success.Decks.Single().Discarded == 1, "successful trial defeats the card");
        var failure = Match(setup, 1, 1, 1, 6);
        Arrive(failure);
        failure.ResolveSpace();
        failure.ResolveEncounter();
        failure.ChooseOption(failure.Decision!.Options.Single(option => option.Encounter == EncounterResponse.RollForVictory).Id);
        Check(failure.ActivePlayer.Stats["health"] == 3 && failure.Decks.Single().Discarded == 0,
            "failed trial continues to ordinary combat");
        players[0] = players[0] with { EncounterAbilities = new[] { new EncounterAbility("ghost") } };
        var ignore = Match(setup, 1);
        Arrive(ignore);
        ignore.ResolveSpace();
        ignore.ResolveEncounter();
        Check(ignore.Phase == TurnPhase.End && ignore.ActivePlayer.Stats["health"] == 4 &&
            ignore.Decks.Single().Discarded == 0, "ignored enemies remain without attacking");
    }

    private static void CheckFaceDownDraw()
    {
        var players = Players(2);
        players[0] = players[0] with { SkipFieldFaceDown = true, StartingSpells = 1 };
        players[1] = players[1] with { EncounterAbilities = new[] { new EncounterAbility("meetings", Optional: true, NewlyDrawn: true) } };
        var eventCard = new CardSetup("incident", "Incident", ResolutionOrder: 1, EncounterKind: "meetings",
            Effects: new MatchEffect[] { new ChangeStatEffect("health", -1) });
        var remove = new CardSetup("remove", "Remove", HandTiming: HandTiming.RemoveEvent, SpellTriggers: new[] {"after_movement"});
        var setup = Fixture(players) with
        {
            Spaces = new[] { Loop(new FieldDraw("events", 1)) },
            Cards = new[] { eventCard, remove }, SpellDeck = SpellDeck, Decks = new[]
            {
                new DeckSetup("events", new[] {eventCard.Id}), new DeckSetup(SpellDeck, new[] {remove.Id}, IsPrivate: true)
            }
        };
        var match = Match(setup, 1, 1);
        Arrive(match);
        Check(match.CanSkipFieldFaceDown, "field bypass is optional before exploring");
        match.SkipFieldFaceDown();
        Check(match.NextEncounter is null && match.ActivePlayer.Stats["health"] == 4, "unexplored cards stay hidden");
        match.EndTurn();
        Arrive(match);
        match.ResolveSpace();
        Check(match.NextEncounter?.Id == eventCard.Id, "a subsequent player reveals the existing card");
        match.ResolveEncounter();
        Check(match.Decision is null && match.ActivePlayer.Stats["health"] == 3,
            "a rule limited to newly drawn cards does not ignore an older one");
    }

    private static void CheckRetryAndSpoils()
    {
        var players = Players(2);
        players[0] = players[0] with { FieldRollRetry = new RollRetry("prayer", 1) };
        var prayer = new RollTableEffect(new[]
        {
            new RollRange(1, 2, new[] { new ChangeStatEffect("health", -1) }),
            new RollRange(3, 6, new[] { new ChangeStatEffect("gold", 1) })
        }, Context: "prayer");
        var space = Loop() with { Effects = new[] {prayer} };
        var setup = Fixture(players) with { Spaces = new[] {space} };
        var retry = Match(setup, 1, 1, 5);
        Arrive(retry);
        retry.ResolveSpace();
        retry.ChooseOption("retry");
        Check(retry.ActivePlayer.Stats["health"] == 4 && retry.ActivePlayer.Stats["gold"] == 2 &&
            retry.LastTableRoll == 5 && retry.Decision is null, "the retry replaces the original result just once");

        var companion = new CardSetup("ally", "Ally", Collect: true, IsCompanion: true);
        players[0] = players[0] with { DisplaceDefeated = new DiceTrial(1, 6), CombatLifeReward = new LifeReward("power", 2),
            InventoryTrades = new[] { new InventoryTradeEffect("companion", "health", 1) }, InitialCards = new[] {companion.Id} };
        var arena = Loop() with { Links = new[] {new BoardLink("hall", "forward")} };
        players[1] = players[1] with { StartSpace = "hall" };
        setup = Fixture(players) with { Cards = new[] {companion}, Spaces = new[]
        {
            arena, new BoardSpace("hall", "Hall", new[] {new BoardLink("exit", "forward")}),
            new BoardSpace("exit", "Exit", Array.Empty<BoardLink>())
        } };
        var spoils = Match(setup, 1, 6, 1, 1);
        spoils.AcceptTurn();
        spoils.ExchangeCompanionForLife(0);
        Check(spoils.ActivePlayer.Stats["health"] == 5 && spoils.ActivePlayer.Inventory.Count == 0, "an ally can be traded for life");
        spoils.RollForMovement();
        spoils.MoveTo("hall");
        spoils.MeetOtherPlayer(1);
        spoils.ChooseOption("health/ability");
        Check(spoils.Players[1].Stats["health"] == 2, "the configured spoils remove two life");
        spoils.ChooseOption("displace");
        spoils.ChooseOption("exit");
        Check(spoils.Players[1].SpaceId == "exit" && spoils.ActivePlayer.SpaceId == "hall", "push moves the defeated player only");

        players[0] = players[0] with { CombatLifeReward = new LifeReward("magic", 1, Transfer: true), DisplaceDefeated = null };
        var transfer = Match(setup with { PlayerContest = new PlayerContestSetup("magic", ChooseSpoils: true) }, 1, 6, 1);
        transfer.AcceptTurn();
        transfer.RollForMovement();
        transfer.MoveTo("hall");
        transfer.MeetOtherPlayer(1);
        transfer.ChooseOption("health/ability");
        Check(transfer.Players[1].Stats["health"] == 3 && transfer.Players[0].Stats["health"] == 5, "magical spoils transfer actual life");
    }

    private static void CheckEquipmentRecovery()
    {
        var players = Players(2);
        var item = new CardSetup("mantle", "Mantle", Collect: true);
        players[0] = players[0] with { EquipmentRecovery = new[] { new EquipmentRecovery("loop", item.Id) } };
        var setup = Fixture(players) with
        {
            Cards = new[] { item },
            Decks = new[] { new DeckSetup("stock", new[] { item.Id }, ReturnDiscarded: true) }
        };
        var match = Match(setup, 1);
        Arrive(match);
        match.RecoverEquipment(match.EquipmentRecoveryOptions.Single().Index);
        Check(match.ActivePlayer.Inventory.Single().Id == item.Id && match.ActivePlayer.Stats["gold"] == 1 &&
            !match.EquipmentRecoveryOptions.Any(), "equipment recovery draws one copy for free");
    }

    private static LocalPlayer[] Players(int count) =>
        Enumerable.Range(1, count).Select(index => new LocalPlayer($"P{index}", "loop")).ToArray();

    private static BoardSpace Loop(FieldDraw? draw = null) =>
        new("loop", "Loop", new[] {new BoardLink("loop", "forward")}, Draw: draw);

    private static MatchSetup Fixture(LocalPlayer[] players) =>
        new(players, new[] {Loop()}, 0, 1, Stats, PlayerContest: new PlayerContestSetup("power", ChooseSpoils: true));

    private static LocalMatch Match(MatchSetup setup, params int[] results)
    {
        var rolls = new Queue<int>(results);
        return new LocalMatch(setup, () => rolls.TryDequeue(out var result) ? result : 1, new Random(13));
    }

    private static void Arrive(LocalMatch match)
    {
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(match.Destinations.First().Id);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
