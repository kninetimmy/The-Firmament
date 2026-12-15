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

    // Both ends of the step must be visible. All walks are already decided:
    // a witness can act on the crossing no earlier than the following hour.
    private void WatchDepartures((Person Person, int? Claim)[] plans)
    {
        foreach (var traveler in people)
        {
            var from = traveler.At;
            var to = plans[traveler.Id].Person.At;
            if (from == to || !Frontier.InVale(from)) continue;
            foreach (var before in people)
            {
                if (before.Id == traveler.Id || before.At.Distance(from) > 1) continue;
                var witness = plans[before.Id].Person;
                if (witness.Lead != null || witness.Goal.Action is "Resting" or "Rested" ||
                    witness.At.Distance(to) > 1 || !Valley.Familiar(witness.Home, witness.At) ||
                    !Valley.Familiar(witness.Home, from) || Valley.Familiar(witness.Home, to) ||
                    witness.Trail?.Contains(to) == true) continue;

                var lead = new Lead(traveler.Id, tick, from, to);
                plans[before.Id].Person = witness with { Lead = lead };
                Record(witness, "Watched", Crossing(lead), null);
            }
        }
    }

    private string Crossing(Lead lead)
    {
        var (x, y) = lead.From;
        string direction = lead.To.X > x ? "east" : lead.To.X < x ? "west" : lead.To.Y > y ? "south" : "north";
        return $"Saw {people[lead.PersonId].Name} head {direction} from ({x}, {y}) at hour {lead.Tick}.";
    }

    private Person Scout(Frontier land, Person person)
    {
        if (person.Lead is { } lead && Valley.Route(terrain, person, lead.From, 0) is { } walk)
        {
            person = SetGoal(person, "Following a lead",
                $"{Crossing(lead)} My patches were empty. Trying that way.");
            return walk.Distance == 0
                ? person with { At = lead.To, Lead = null }
                : person with { At = walk.Step };
        }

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
