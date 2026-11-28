using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MagicznyMiecz.Gameplay;

internal static class BoardRouteChecks
{
    private sealed record Fixture(IReadOnlyList<BoardSpace> Spaces, IReadOnlyDictionary<string, string[][]> Expected);

    public static void Run(string cryptPath, string publishedPath)
    {
        var fixture = JsonSerializer.Deserialize<Fixture>(File.ReadAllText(cryptPath), MatchSetupJson.Options)!;
        var crypt = new MatchSetup(Array.Empty<LocalPlayer>(), fixture.Spaces, FirstPlayer: 0, ProgressGoal: 1);
        foreach (var (space, outcomes) in fixture.Expected)
        {
            for (var roll = 1; roll <= outcomes.Length; roll++)
            {
                if (!Destinations(crypt, space, roll).SetEquals(outcomes[roll - 1]))
                    throw new Exception($"Unexpected destination from {space} after roll {roll}.");
            }
        }

        var published = LocalMatchCatalog.Read(File.ReadAllText(publishedPath)).CreateDraft().Setup;
        const string origin = "podstawka.grod";
        const string destination = "podstawka.studnia_wiecznosci";
        if (!Destinations(published, origin, 1).SetEquals(new[] { origin }) ||
            !Destinations(published, origin, 6).Contains(destination) ||
            !Destinations(published, origin, 5).Contains(destination) ||
            !Destinations(published, destination, 2).Contains(origin))
            throw new Exception("The engine did not follow the routes saved and published by the editor.");
        foreach (var (first, second, expected, accept) in new[] { (2, 4, 3, true), (2, 4, 3, false), (3, 4, 0, false), (4, 4, 0, false) })
        {
            var rolls = new Queue<int>(new[] { 2, first, second });
            var match = new LocalMatch(published with
            {
                Players = new[] { new LocalPlayer("A", destination), new LocalPlayer("B", destination) }
            }, rolls.Dequeue);
            match.AcceptTurn();
            var gold = match.ActivePlayer.Stats["gold"];
            match.RollForMovement();
            match.MoveTo(origin);
            match.ResolveSpace();
            if (match.ActivePlayer.Stats["gold"] != gold + expected || rolls.Count != 0)
                throw new Exception("The published table must distinguish a matching branch from an allowed gap.");
            if (expected == 3)
            {
                if (match.Decision is not { Kind: DecisionKind.OptionalAction, Optional: true })
                    throw new Exception("The nested operation must offer refusal before selecting a player.");
                if (accept)
                {
                    match.ChooseOption("apply");
                    if (match.Decision?.Kind != DecisionKind.SkipTurnsTarget)
                        throw new Exception("The operation must ask for its player target.");
                    match.ChooseOption(match.Decision.Options.Single(option => option.Target?.Player == 1).Id);
                }
                else
                    match.SkipChoice();
                match.EndTurn();
                if (match.ActivePlayerIndex != (accept ? 0 : 1))
                    throw new Exception("Only the chosen player loses a turn, and refusal leaves the next turn intact.");
            }
        }
        Console.WriteLine("BOARD_ROUTES_AND_DICE_CHECKS_OK");
    }

    private static HashSet<string> Destinations(MatchSetup setup, string space, int roll)
    {
        var match = new LocalMatch(setup with { Players = new[] { new LocalPlayer("A", space), new LocalPlayer("B", space) } }, () => roll);
        match.AcceptTurn();
        match.RollForMovement();
        return match.Destinations.Select(target => target.Id).ToHashSet(StringComparer.Ordinal);
    }
}
