#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class BoardNavigation(IReadOnlyDictionary<string, BoardSpace> _spaces)
{
    public HashSet<string> FindDestinations(PlayerState player, int roll) =>
        FindRoutes(player, roll).Keys.ToHashSet(StringComparer.Ordinal);

    public Dictionary<string, IReadOnlyList<string>> FindRoutes(PlayerState player, int roll)
    {
        var origin = _spaces[player.SpaceId];
        var routes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (roll == origin.StayRoll)
        {
            routes.Add(origin.Id, [origin.Id]);
            return routes;
        }

        var links = AvailableLinks(origin, player).ToArray();
        foreach (var link in links.Where(link => link.Roll.HasValue && (link.Roll == roll || roll == origin.ChoiceRoll)))
            routes.TryAdd(link.Destination, [link.Destination]);

        var steps = new Dictionary<(string Destination, string Direction), string[]>();
        foreach (var link in links.Where(link => link.Roll is null))
            steps.TryAdd((link.Destination, link.ContinueAs ?? link.Direction), [link.Destination]);

        for (var step = 1; step < roll && steps.Count > 0; step++)
        {
            var next = new Dictionary<(string Destination, string Direction), string[]>();
            foreach (var (previous, path) in steps)
                foreach (var link in AvailableLinks(_spaces[previous.Destination], player)
                    .Where(link => link.Roll is null && link.Direction == previous.Direction))
                    next.TryAdd((link.Destination, link.ContinueAs ?? link.Direction), [.. path, link.Destination]);
            steps = next;
        }

        foreach (var (destination, path) in steps)
            routes.TryAdd(destination.Destination, Array.AsReadOnly(path));
        return routes;
    }

    private IEnumerable<BoardLink> AvailableLinks(BoardSpace space, PlayerState player) =>
        space.Links.Where(link => link.Requirements!.All(requirement => player.Stats[requirement.Stat] >= requirement.Minimum) &&
            link.RequiredCards!.All(id => player.Inventory.Any(card => card.Id == id)));

    public IEnumerable<BoardSpace> EventDestinations(string source, IEnumerable<PlayerState> others)
    {
        var origin = _spaces[source];
        return _spaces.Values.Where(space => space.Id != source &&
            (space.Board, space.Area) == (origin.Board, origin.Area) &&
            !others.Any(player => player.SpaceId == space.Id));
    }

    public IEnumerable<BoardSpace> RelocationDestinations(BoardSpace origin, string destination, IReadOnlySet<string> trail) => _spaces.Values
        .Where(space => space.Id != origin.Id && !trail.Contains(space.Id) &&
            (destination == "same_ring" ? space.Board == origin.Board && space.Area == origin.Area : space.Id == destination));
}
