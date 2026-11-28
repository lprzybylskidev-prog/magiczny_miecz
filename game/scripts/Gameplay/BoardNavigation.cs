#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class BoardNavigation(IReadOnlyDictionary<string, BoardSpace> _spaces)
{
    public HashSet<string> FindDestinations(PlayerState player, int roll)
    {
        var origin = _spaces[player.SpaceId];
        if (origin.Links.Any(link => link.Roll.HasValue))
        {
            if (roll == 5)
                return new HashSet<string>(StringComparer.Ordinal) { origin.Id };
            return AvailableLinks(origin, player)
                .Where(link => link.Roll == roll || roll == 6 && link.Roll.HasValue)
                .Select(link => link.Destination).ToHashSet(StringComparer.Ordinal);
        }

        var steps = AvailableLinks(origin, player).Where(link => !link.Roll.HasValue)
            .Select(link => (link.Destination, Direction: link.ContinueAs ?? link.Direction))
            .ToHashSet();
        for (var step = 1; step < roll && steps.Count > 0; step++)
        {
            steps = steps
                .SelectMany(previous => AvailableLinks(_spaces[previous.Destination], player)
                    .Where(link => link.Roll is null && link.Direction == previous.Direction))
                .Select(link => (link.Destination, Direction: link.ContinueAs ?? link.Direction))
                .ToHashSet();
        }

        return steps.Select(step => step.Destination).ToHashSet(StringComparer.Ordinal);
    }

    private IEnumerable<BoardLink> AvailableLinks(BoardSpace space, PlayerState player) =>
        space.Links.Where(link => link.Requirements!.All(requirement => player.Stats[requirement.Stat] >= requirement.Minimum) &&
            link.RequiredCards!.All(id => player.Inventory.Any(card => card.Id == id)));

    public IEnumerable<BoardSpace> EventDestinations(string source, IEnumerable<PlayerState> others) => _spaces.Values.Where(space =>
        space.Id != source && !others.Any(player => player.SpaceId == space.Id) &&
        space.Area == _spaces[source].Area);

    public IEnumerable<BoardSpace> RelocationDestinations(BoardSpace origin, string destination, IReadOnlySet<string> trail) => _spaces.Values
        .Where(space => space.Id != origin.Id && !trail.Contains(space.Id) &&
            (destination == "same_ring" ? space.Board == origin.Board && space.Area == origin.Area : space.Id == destination));
}
