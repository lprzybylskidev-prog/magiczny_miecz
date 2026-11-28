using System;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class CompositionChecks
{
    public static void Run(string first, string second)
    {
        foreach (var (path, changed) in new[] { (first, false), (second, true) })
        {
            var json = File.ReadAllText(path);
            _ = MagicznyMiecz.Presentation.DecisionText.ReadCaptions(json);
            var setup = LocalMatchCatalog.Read(json).CreateDraft().Setup;
            foreach (var testCard in new[] { false, true })
            {
                var target = testCard ? setup.Spaces.First(space => space.Draw?.Slots == 1) :
                    setup.Spaces.Single(space => space.Id == "mod.sample_field");
                var origin = setup.Spaces.First(space => space.Links.Any(link => link.Destination == target.Id));
                var players = new[] { new LocalPlayer("A", origin.Id), new LocalPlayer("B", origin.Id) };
                var decks = setup.Decks!.Select(deck => deck.Id == "encounters"
                    ? deck with { Cards = new[] { "mod.sample_event" } } : deck).ToArray();
                var match = new LocalMatch(setup with { Players = players, Decks = decks }, () => 1,
                    rollCustomDie: sides => sides == 8 ? 4 : throw new InvalidOperationException("Unexpected die"));
                match.AcceptTurn();
                match.RollForMovement();
                match.MoveTo(target.Id);
                match.ResolveSpace();
                if (testCard)
                    match.ResolveEncounter();
                if (match.Players[0].Stats["power"] != (changed ? 3 : 2) ||
                    match.Players[1].Stats["power"] != (changed ? 3 : 0) ||
                    match.Players.Any(player => player.Stats["gold"] != (changed ? 2 : 1)))
                    throw new InvalidOperationException("The exported composition did not execute in order for its targets.");
            }
        }
        Console.WriteLine("COMPOSITION_CHECKS_OK");
    }
}
