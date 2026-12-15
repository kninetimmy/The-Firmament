namespace Firmament.Core;

public sealed partial class World
{
    // Only a forager's sight can bring a wild patch into mutable state. All
    // people still decide from the same stocks and update their own sightings.
    private void RevealPatches(Frontier land)
    {
        foreach (var person in people)
        {
            foreach (var site in Valley.Neighbors(person.At).Append(person.At))
            {
                if (Frontier.InVale(site) || patches.Any(p => p.Site == site)) continue;
                var patch = land.WildFruit(site, patches.Length, patches[0].RegrowHours > 0);
                if (patch != null) patches = [.. patches, patch];
            }
        }
    }

    private Person Scout(Frontier land, Person person)
    {
        // Head out via the nearest end of familiar ground or away from the river.
        // Only the four adjacent cells are visible. Nothing scores distant fruit.
        int DistanceToEdge(Cell c) => Math.Min(Math.Min(c.Y - 2, 14 - c.Y),
            person.Home.X < 13 ? c.X - 4 : 24 - c.X);
        var step = Valley.Neighbors(person.At)
            .Where(c => Frontier.Contains(c) && land.Terrain(c) != '~')
            .OrderBy(DistanceToEdge)
            .ThenBy(c => person.Trail?.Contains(c) == true)
            .First();
        person = SetGoal(person, "Scouting",
            "Every familiar patch was empty. Looking for fruit beyond the ground I know.");
        return person with { At = step };
    }

    private Person Arrive(Frontier land, Person before, Person after)
    {
        if (before.At == after.At) return after;
        if (!Valley.Familiar(after.Home, after.At) && after.Trail?.Contains(after.At) != true)
            after = after with { Trail = [.. after.Trail ?? [], after.At] };

        char terrainHere = land.Terrain(after.At);
        string place = Frontier.Name(terrainHere);
        if (place != Frontier.Name(land.Terrain(before.At)))
            Record(after, "Entered", $"Entered {place} at ({after.At.X}, {after.At.Y}). " +
                $"Thirst rises by {Frontier.ThirstCost(terrainHere)} per hour here.", null);
        return after;
    }
}
