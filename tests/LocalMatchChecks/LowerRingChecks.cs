using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;
using MagicznyMiecz.Presentation;

internal sealed class LowerRingChecks(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? choiceCaptions = null)
{
    public static void Run(string path, string? editedPath = null)
    {
        var setup = MatchFixture.Read(path);
        new LowerRingChecks(DecisionText.ReadCaptions(File.ReadAllText(path))).VerifyFields(setup, editedPath);
        RosterChecks.Run(setup);
        Console.WriteLine("LOWER_RING_CHECKS_OK");
    }

    public void VerifyFields(MatchSetup setup, string? editedPath = null)
    {
        var spaces = setup.Spaces.ToDictionary(space => space.Id);
        Check(spaces.Count == 14 && spaces.Values.Count(space => space.Draw is not null) == 7,
            "the ring contains fourteen fields including seven draw fields");
        Check(spaces.Values.All(space => space.Area == "dolny_krag" && !space.IsFinish &&
            space.Links.Count == 2 && space.Links.All(link => spaces.ContainsKey(link.Destination))),
            "every route stays in the ring and no field is a test finish");
        foreach (var players in new[] { setup.Players, setup.Players.Reverse().ToArray() })
        {
            var start = NewMatch(setup with { Players = players }, 1);
            Check(start.Players.Select(player => player.SpaceId).SequenceEqual(players.Select(player => player.StartSpace)) &&
                start.Players.All(player => player.Inventory.Count == 0 && player.Stats["gold"] == 1 &&
                                             player.Stats["health"] == 4), "starting fields and resources follow each player");
            Check(players.All(player => setup.Cards!.Any(card => card.Id == player.CharacterCard &&
                !string.IsNullOrWhiteSpace(card.Image) && !string.IsNullOrWhiteSpace(card.Description))),
                "both players have complete character previews");
        }

        foreach (var space in spaces.Values.Where(space => space.Draw is not null))
        {
            var match = Visit(setup, space.Id, new[] { 1 });
            Check(match.EncounterCount == space.Draw!.Slots, $"fill the slots on {space.Name}");
        }
        var grove = Visit(setup, Id("uroczysko"), new[] { 1 });
        Check(grove.EncounterCount == 1 && grove.Decision is null && grove.LastTableRoll is null,
            "unavailable crossings start no trial and leave ordinary drawing intact");

        var mill = Visit(setup, Id("czarci_mlyn"), new[] { 1 }, "good");
        Check(mill.ActivePlayer.Stats["health"] == 3 && mill.LastTableRoll is null, "mill costs good players one life");
        mill = Visit(setup, Id("czarci_mlyn"), new[] { 1, 1 }, "neutral");
        Check(mill.ActivePlayer.Stats["health"] == 5, "a life gain can raise current health above the initial value");
        mill = Visit(setup, Id("czarci_mlyn"), new[] { 1, 4, 2 }, "evil");
        Check(mill.Decision is not null && mill.LastTableRoll is null, "evil players can decide whether to roll");
        mill.ChooseOption(mill.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(mill.Phase == TurnPhase.Roll && mill.ActivePlayerIndex == 0, "extra movement belongs to the same turn");
        mill.RollForMovement();
        Check(mill.LastRoll == 2 && mill.Destinations.Count() == 2, "extra movement rolls and follows ring links");

        var circle = Visit(setup, Id("krag_mocy"), new[] { 1, 1, 1, 6 });
        circle.ChooseOption(circle.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(circle.LastChallenge is { Stat: "power", Target: 11 } && circle.ActivePlayer.Stats["health"] == 3,
            "the guardian fights with power five");
        var noEncounters = setup with { Decks = setup.Decks!.Select(deck => deck.Id == "encounters" ?
            deck with { Cards = Array.Empty<string>() } : deck).ToArray() };
        var skip = Visit(noEncounters, Id("krag_mocy"), new[] { 1, 2, 1 });
        skip.EndTurn();
        skip.AcceptTurn();
        skip.RollForMovement();
        skip.MoveTo(skip.Destinations.First(space => space.Draw is not null).Id);
        skip.ResolveSpace();
        skip.EndTurn();
        Check(skip.ActivePlayerIndex == 1, "the next turn of the affected player is skipped");

        var mound = Visit(setup, Id("kurhan"), new[] { 1, 6, 1, 6 });
        Check(mound.LastChallenge is { Stat: "magic", Target: 10 } && mound.ActivePlayer.Stats["health"] == 3,
            "the spirit uses magic four");
        var well = Visit(setup, Id("studnia_wiecznosci"), new[] { 1 }, "good", healthDelta: -2);
        Pick(well, "Odzyskaj początkowe Życie");
        Check(well.ActivePlayer.Stats["health"] == 4 && well.Phase == TurnPhase.End, "the well restores life without a test win");
        var relic = setup.Cards!.Single(card => card.Name == "Relikwiarz");
        foreach (var (alignment, item, health) in new[] {
            ("neutral", (string?)null, 4), ("evil", null, 3), ("evil", relic.Id, 4)
        })
        {
            var visit = Visit(setup, Id("studnia_wiecznosci"), new[] { 1 }, alignment, initialCard: item);
            Check(visit.Phase == TurnPhase.End && visit.LastTableRoll is null &&
                visit.ActivePlayer.Stats["health"] == health, "the well checks alignment and relic ownership");
        }
        for (var roll = 1; roll <= 6; roll++)
        {
            var visit = Visit(setup, Id("studnia_wiecznosci"), new[] { 1, roll }, "good");
            Check(visit.Decision?.Optional == false, "a good player at the well must choose");
            Pick(visit, "Napij się wody i rzuć kością");
            Check(visit.LastTableRoll == roll && visit.ActivePlayer.Stats["health"] == (roll == 4 ? 5 : 4) &&
                visit.VisibleHand.Count == (roll == 5 ? 1 : 0) &&
                visit.Phase == (roll == 6 ? TurnPhase.Roll : TurnPhase.End), "resolve each result of the well die");
        }
        var protectedMill = Visit(setup, Id("czarci_mlyn"), new[] { 1 }, "good", initialCard: relic.Id);
        Check(protectedMill.ActivePlayer.Stats["health"] == 4, "the relic protects good players at the mill");
        var unprotectedMill = Visit(setup, Id("czarci_mlyn"), new[] { 1, 6 }, "evil", initialCard: relic.Id);
        unprotectedMill.ChooseOption(unprotectedMill.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(unprotectedMill.ActivePlayer.Stats["health"] == 3, "the relic does not protect evil players at the mill");

        var demon = setup.Cards!.First(card => card.EncounterKind == "demons");
        var demonDeck = setup with { Decks = setup.Decks!.Select(deck => deck.Id == "encounters" ?
            deck with { Cards = new[] { demon.Id } } : deck).ToArray() };
        var demonEncounter = Visit(demonDeck, Id("bezdroza"), new[] { 1 }, initialCard: relic.Id);
        demonEncounter.ResolveEncounter();
        Check(demonEncounter.Phase == TurnPhase.End && demonEncounter.LastChallenge is null &&
            demonEncounter.Decks.Single(deck => deck.Id == "encounters").Discarded == 1,
            "defeat a published demon without rolling or leaving it on the field");

        var inn = Visit(setup, Id("karczma"), new[] { 1, 5, 1 });
        Check(inn.Decision!.Options.All(option => spaces.ContainsKey(option.Target!.Field!)),
            "relocation offers fields inside the ring");
        Pick(inn, "Czarci Młyn");
        Check(inn.Phase == TurnPhase.Resolve && inn.CurrentSpace.Id == Id("czarci_mlyn"), "the elixir leads to a new encounter");
        inn.ResolveSpace();
        Check(inn.ActivePlayer.Stats["health"] == 5, "the relocated player resolves the destination");
        inn = Visit(setup, Id("karczma"), new[] { 1, 6 });
        Check(spaces[Id("karczma")].Effects!.OfType<RollTableEffect>().Single().Ranges
            .Single(range => range.Minimum == 6).Effects.Single() is RelocateEffect innExit &&
            !spaces.ContainsKey(innExit.Destination), "the inn retains the relocation to an unavailable destination");
        Check(inn.Phase == TurnPhase.End && inn.CurrentSpace.Id == Id("karczma"), "the other-ring elixir is disabled");

        var town = Visit(setup, Id("grod"), new[] { 1, 3 }, "neutral");
        Pick(town, "Wróżbita");
        Check(town.ActivePlayer.Alignment == "evil", "the fortune teller changes a neutral player to evil");
        var stone = Visit(setup, Id("grod"), new[] { 1, 2 });
        Pick(stone, "Wróżbita");
        Check(stone.ActivePlayer.StatusCardId is not null && stone.Phase == TurnPhase.End, "the curse turns a player to stone");

        CheckWitch(setup);
        var medic = Visit(setup, Id("osada"), new[] { 1 }, healthDelta: -2, gold: 3);
        Pick(medic, "Medyk");
        medic.ChooseOption(medic.Decision!.Options.Single(option => option.Index == 0).Id);
        medic.ChooseOption(medic.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(medic.ActivePlayer.Stats["gold"] == 1 && medic.ActivePlayer.Stats["health"] == 4 &&
              medic.Phase == TurnPhase.End, "paid healing stops at starting health");

        CheckSyntheticServices();
        var workshop = Visit(setup, Id("osada"), new[] { 1 }, gold: 3);
        Pick(workshop, "Płatnerz");
        Pick(workshop, "Hełm · 1 złota");
        var remainingHelmet = setup.Decks!.Single(deck => deck.Id == "equipment").Cards.Count(id =>
            setup.Cards!.Single(card => card.Id == id).Name == "Hełm") > 1;
        Check(workshop.ActivePlayer.Stats["gold"] == 2 && workshop.Decision!.Options.Count == (remainingHelmet ? 2 : 1),
            "the workshop charges one gold and offers affordable equipment still in stock");
        foreach (var (name, price) in new[] { ("Miecz", 2), ("Sztylet", 3) })
        {
            var purchase = Visit(setup, Id("osada"), new[] { 1 }, gold: price);
            Pick(purchase, "Płatnerz");
            Pick(purchase, $"{name} · {price} złota");
            var weapon = purchase.ActivePlayer.Inventory.Single();
            Check(weapon.Name == name && purchase.ActivePlayer.Stats["gold"] == 0 &&
                purchase.ActivePlayer.Stats["power"] == 3, "the workshop sells the weapon at its listed price");

            var fight = Visit(setup, Id("krag_mocy"), new[] { 1, 1, 2, 1 }, initialCard: weapon.Id);
            Pick(fight, $"{name} · Rzuć raz");
            Check(fight.LastChallenge?.Outcome == ChallengeOutcome.Tie && fight.ActivePlayer.Stats["power"] == 3,
                "equipping the purchased weapon adds one power for the fight");
        }
        if (editedPath is not null)
        {
            var edited = MatchFixture.Read(editedPath);
            var editedWorkshop = Visit(edited, Id("osada"), new[] { 1 }, gold: 5);
            Pick(editedWorkshop, "Płatnerz");
            Pick(editedWorkshop, "Hełm · 2 złota");
            Check(editedWorkshop.ActivePlayer.Stats["gold"] == 3 && editedWorkshop.Phase == TurnPhase.End,
                "the new price and repeat setting from the editor change the transaction");
        }
    }

    private void CheckWitch(MatchSetup setup)
    {
        var osada = Id("osada");
        foreach (var roll in new[] { 1, 2, 3, 4 })
        {
            foreach (var (stat, label) in new[] { ("power", "Miecz"), ("magic", "Magię") })
            {
                var match = Visit(setup, osada, new[] { 1, roll }, statBonus: 2);
                Pick(match, "Czarownica");
                Check(match.Decision?.Optional == false && match.Decision!.Options.Count == 2, "the witch requires one of two outcomes");
                Pick(match, $"{(roll <= 2 ? "Strać" : "Zyskaj")} 1 {label}");
                var other = stat == "power" ? "magic" : "power";
                Check(match.ActivePlayer.Stats[stat] == (roll <= 2 ? 4 : 6) && match.ActivePlayer.Stats[other] == 5,
                    $"witch roll {roll} changes only the selected stat");
            }
        }
        var spell = Visit(setup, osada, new[] { 1, 5 });
        Pick(spell, "Czarownica");
        Check(spell.VisibleHand.Count == 1, "witch roll five grants a spell");
        var ignored = Visit(setup, osada, new[] { 1, 6 });
        Pick(ignored, "Czarownica");
        Check(ignored.Phase == TurnPhase.End && ignored.VisibleHand.Count == 0 &&
              ignored.ActivePlayer.Stats["magic"] == 3 && ignored.ActivePlayer.Stats["power"] == 3,
            "witch roll six has no effect");
    }

    private void CheckSyntheticServices()
    {
        var tool = new CardSetup("tool", "Tool", Collect: true, CanSell: true);
        var potion = new CardSetup("potion", "Potion", Collect: true, CanSell: true);
        const string toolOption = "00000000000000000000000000000001";
        const string potionOption = "00000000000000000000000000000002";
        var buy = new ChooseEffect(new[] {
            new EffectOption(new MatchEffect[] { new ShopEffect("stock", tool.Id, 2) }, Id: toolOption),
            new EffectOption(new MatchEffect[] { new ShopEffect("stock", potion.Id, 1) }, Id: potionOption)
        }, Optional: true, Repeat: true, Source: "shop");
        var setup = new MatchSetup(
            new[] { new LocalPlayer("A", "start"), new LocalPlayer("B", "start") },
            new[] {
                new BoardSpace("start", "Start", new[] { new BoardLink("service", "forward"), new BoardLink("shop", "backward") }),
                new BoardSpace("shop", "Workshop", new[] { new BoardLink("service", "forward") },
                    Effects: new MatchEffect[] { buy }),
                new BoardSpace("service", "Counter", new[] { new BoardLink("shop", "forward") },
                    Effects: new MatchEffect[] { new InventoryTradeEffect("item", "gold", 3, Repeat: true) })
            }, 0, 1, Stats: new[] { new StatSetup("gold", "Coins", 3) }, Cards: new[] { tool, potion },
            Decks: new[] { new DeckSetup("stock", new[] { tool.Id, potion.Id }, ReturnDiscarded: true) });
        var match = NewMatch(setup, 1, 1, 1, 1, 1);
        Go(match, "shop");
        match.ChooseOption(toolOption);
        Check(match.Decision!.Options.Select(option => option.Id).SequenceEqual(new[] { potionOption }),
            "purchased stock is unavailable while still in the customer's inventory");
        match.ChooseOption(potionOption);
        Check(match.ActivePlayer.Inventory.Count == 2 && match.ActivePlayer.Stats["gold"] == 0,
            "repeated choices charge the price of each purchase");
        match.EndTurn();
        Go(match, "shop");
        Check(match.Phase == TurnPhase.End && match.ActivePlayer.Inventory.Count == 0,
            "a second player cannot buy from depleted stock");
        match.EndTurn();
        Go(match, "service");
        match.ChooseOption(match.Decision!.Options.Single(option => option.Index == 0).Id);
        match.ChooseOption(match.Decision!.Options.Single(option => option.Index == 0).Id);
        Check(match.ActivePlayer.Stats["gold"] == 6 && match.ActivePlayer.Inventory.Count == 0,
            "the transaction uses the configured exchange rate for each item");
        match.EndTurn();
        Go(match, "service");
        match.EndTurn();
        Go(match, "shop");
        Check(match.Decision!.Options.Count == 2, "discarded shop items rejoin the stock");
    }

    private LocalMatch Visit(MatchSetup setup, string destination, int[] rolls, string alignment = "neutral",
        int healthDelta = 0, int gold = 1, int statBonus = 0, string? initialCard = null)
    {
        var space = setup.Spaces.Single(space => space.Id == destination);
        var from = setup.Spaces.First(candidate => candidate.Links.Any(link => link.Destination == space.Id));
        var stats = new Dictionary<string, int> { ["power"] = 3, ["magic"] = 3, ["gold"] = gold };
        var players = new[] { setup.Players[0] with {
            StartSpace = from.Id, Alignment = alignment, InitialStats = stats,
            InitialCards = initialCard is null ? setup.Players[0].InitialCards : new[] { initialCard },
            SetupEffects = new MatchEffect[] { new ChangeStatEffect("health", healthDelta),
                new ChangeStatEffect("power", statBonus), new ChangeStatEffect("magic", statBonus) }
        }, setup.Players[1] };
        var match = NewMatch(setup with { Players = players }, rolls);
        Go(match, destination);
        return match;
    }

    private LocalMatch NewMatch(MatchSetup setup, params int[] rolls)
    {
        var queue = new Queue<int>(rolls);
        return new LocalMatch(setup, queue.Dequeue, new Random(7));
    }

    private static string Id(string field) => $"podstawka.{field}";

    private static void Go(LocalMatch match, string to)
    {
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(to);
        match.ResolveSpace();
    }

    private void Pick(LocalMatch match, string label)
    {
        var decision = match.Decision!;
        var text = new DecisionText(choiceCaptions, match.RecordName, match.StatName, player => match.Players[player].Name);
        match.ChooseOption(decision.Options.Single(option => text.Label(decision, option) == label).Id);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
