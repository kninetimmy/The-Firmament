namespace Firmament.Core;

public sealed partial class World
{
    private Patch[]? indexedPatches;
    private readonly Dictionary<Cell, int> patchSites = [];
    private readonly List<int> betweenDawns = [];
    private HashSet<Cell> surveyed = [];
    private HashSet<Cell> lastSurvey = [];

    // At most one patch here and on each of the four adjacent cells.
    // Decisions use discovery order, even when looking up sites by location.
    private ReadOnlySpan<int> VisiblePatches(Cell at, Span<int> ids)
    {
        int count = 0;
        if (patches.Length <= 16)
        {
            foreach (var patch in patches)
                if (at.Distance(patch.Site, Wraps) <= 1) ids[count++] = patch.Id;
        }
        else
        {
            if (patchSites.TryGetValue(at, out int here)) ids[count++] = here;
            Span<Cell> neighbors = stackalloc Cell[4];
            Valley.FillNeighbors(at, Wraps, neighbors);
            foreach (var cell in neighbors)
                if (patchSites.TryGetValue(cell, out int id)) ids[count++] = id;
            ids[..count].Sort();
        }
        return ids[..count];
    }

    private void IndexPatches()
    {
        // Restore and history forks replace the array; stock changes keep the sites.
        if (indexedPatches == patches) return;
        surveyed.Clear();
        patchSites.Clear();
        betweenDawns.Clear();
        foreach (var patch in patches) IndexPatch(patch);
        indexedPatches = patches;
    }

    private void IndexPatch(Patch patch)
    {
        patchSites.Add(patch.Site, patch.Id);
        // Wild fruit grows on whole days, even in winter. Orchards use their own planting hour.
        if (patch.Orchard != null || patch.RegrowHours % 24 != 0) betweenDawns.Add(patch.Id);
    }

    private void GrowFruit()
    {
        IndexPatches();
        var season = CurrentSeason;
        if (tick % 24 != 0)
        {
            foreach (int i in betweenDawns) patches[i] = patches[i].Grow(tick, season);
            return;
        }
        for (int i = 0; i < patches.Length; i++)
        {
            var grown = patches[i].Grow(tick, season);
            patches[i] = rules.HasWeather ? WeatherFruit(grown) : grown;
        }
    }

    private bool FruitAt(Cell site)
    {
        IndexPatches();
        return patchSites.ContainsKey(site);
    }

    // Only a forager's sight can bring a wild patch into mutable state. All
    // people still decide from the same stocks and update their own sightings.
    private void RevealPatches(Frontier land)
    {
        land.SizeTerrainCache(people.Length);
        IndexPatches();

        // A second look from the same cell covers the same ground. Only skip
        // discovery here: Perceive still reads the current fruit at every visit.
        (lastSurvey, surveyed) = (surveyed, lastSurvey);
        surveyed.Clear();
        List<Patch>? discoveries = null;
        Span<Cell> nearby = stackalloc Cell[5];
        foreach (int id in Residents.Living)
        {
            var person = people[id];
            if (person.At.X is > 0 and < Valley.Width - 1 && person.At.Y is > 0 and < Valley.Height - 1)
                continue;
            if (!surveyed.Add(person.At) || lastSurvey.Contains(person.At)) continue;
            int count = land.Neighbors(person.At, nearby);
            nearby[count] = person.At;
            foreach (var site in nearby[..(count + 1)])
            {
                if (Frontier.InVale(site) || patchSites.ContainsKey(site)) continue;
                var patch = land.WildFruit(site, patchSites.Count, patches[0].RegrowHours > 0,
                    rules.HasRiverbanks, rules.HasBlackberries);
                if (patch == null) continue;
                // Reserve the ID now so overlapping views agree. Publish the batch before anyone decides.
                IndexPatch(patch);
                (discoveries ??= []).Add(rules.HasWeather ? WeatherFruit(patch) : patch);
            }
        }
        if (discoveries == null) return;
        patches = [.. patches, .. discoveries];
        indexedPatches = patches;
    }

    // Both ends of the step must be visible. All walks are already decided:
    // a witness can act on the crossing no earlier than the following hour.
    private void WatchDepartures((Person Person, int? Claim)[] plans)
    {
        List<int> nearby = [];
        foreach (int id in Residents.Living)
        {
            var traveler = people[id];
            var from = traveler.At;
            var to = plans[traveler.Id].Person.At;
            if (from == to || !Frontier.InVale(from)) continue;
            if (traveler.Voyage != null || plans[traveler.Id].Person.Voyage != null ||
                traveler.Crossing != null || plans[traveler.Id].Person.Crossing != null) continue;
            // A scout repeats one step. The endpoints of a ride omit the intermediate cell.
            if (rules.HasHusbandry && from.Distance(to, Wraps) != 1) continue;
            FindNearby(from, nearby);
            foreach (int observer in nearby)
            {
                var before = people[observer];
                if (Dependent(before, tick) || before.Id == traveler.Id || before.At.Distance(from) > 1) continue;
                var witness = plans[before.Id].Person;
                if (witness.Lead != null || witness.Goal.Code is Act.Resting or Act.Rested ||
                    witness.At.Distance(to) > 1 || !Valley.Familiar(witness.Home, witness.At) ||
                    !Valley.Familiar(witness.Home, from) || Valley.Familiar(witness.Home, to) ||
                    witness.Trail?.Contains(to) == true) continue;

                var lead = new Lead(traveler.Id, tick, from, to);
                plans[before.Id].Person = witness with { Lead = lead };
                Record(witness, Act.Watched, Crossing(lead), null);
            }
        }
    }

    private string Crossing(Lead lead)
    {
        var (x, y) = lead.From;
        string direction = lead.To.X > x ? "east" : lead.To.X < x ? "west" : lead.To.Y > y ? "south" : "north";
        return $"Saw {people[lead.PersonId].Name} head {direction} from ({x}, {y}) at hour {lead.Tick}.";
    }

    private Person Scout(Frontier land, Person person, bool unreachable = false)
    {
        if (person.Lead is { } lead && Valley.Route(terrain, person, lead.From, 0, Wraps) is { } walk)
        {
            string reason = unreachable ? "I know no walk to the fruit I remember." : "My patches were empty.";
            person = SetGoal(person, Act.FollowingLead, $"{Crossing(lead)} {reason} Trying that way.");
            return walk.Distance == 0
                ? person with { At = lead.To, Lead = null }
                : person with { At = walk.Step };
        }

        // Head out via the nearest end of familiar ground or away from the river.
        // Only the four adjacent cells are visible. Nothing scores distant fruit.
        int DistanceToEdge(Cell c)
        {
            if (!Frontier.InVale(person.Home)) return -c.Distance(person.Home, Wraps);
            // Compare local steps, not the jump in coordinates at the date line.
            int x = Wraps ? person.At.X + Frontier.Longitude(c.X - person.At.X) : c.X;
            return Math.Min(Math.Min(c.Y - 2, 14 - c.Y), person.Home.X < 13 ? x - 4 : 24 - x);
        }
        var step = land.Neighbors(person.At)
            .Where(c => !Frontier.Water(land.Terrain(c)) && person.AllowsBridgeStep(person.At, c))
            .OrderBy(c => rules.HasStreetAccess ? Passage.Between(streets, person, person.At, c).Cost : 0)
            .ThenBy(DistanceToEdge)
            .ThenBy(c => person.Trail?.Contains(c) == true)
            .First();
        person = SetGoal(person, Act.Scouting, unreachable
            ? "I know no walk to the fruit I remember. Looking for food on this bank."
            : "Every familiar patch was empty. Looking for fruit beyond the ground I know.");
        return person with { At = step };
    }

    private Person Arrive(Frontier land, Person before, Person after)
    {
        if (rules.HasRememberedTimber && !after.Dead && (before.At != after.At || after.Rebuild != null ||
            after.Goal.Code is Act.Fell or Act.MissedTimber)) after = ObserveStems(after);
        if (before.At == after.At) return after;
        if (!Valley.Familiar(after.Home, after.At) && !Valley.OnTrail(after, after.At))
        {
            if (after.Trek?.Exploration is { } trip && (after.Trail?.Length ?? 0) == trip.TrailAtDeparture)
                Record(after, Act.BeyondTrail,
                    $"I've never walked here before. At ({after.At.X}, {after.At.Y}) I'm {Steps(after.At.Distance(trip.Home, Wraps))} from my bed.", null);
            after = after with { Trail = TrailLookup.Append(after.Trail, after.At) };
            if (Wraps && !Frontier.InVale(after.At) && land.Shore(after.At) is { } water &&
                !new TrailLookup(before.Trail, buildIndex: false).WithinStep(water.Site))
            {
                string use = Frontier.Fresh(water.Code) ? "Fresh water." : "Too salty to drink.";
                Record(after, Act.SawWater,
                    $"Saw a {Frontier.Name(water.Code)} at ({water.Site.X}, {water.Site.Y}). {use}", null);
            }
        }

        char terrainHere = land.Terrain(after.At);
        if (rules.HasRoadworks && Frontier.Fresh(terrainHere)) after = RememberBridge(after);
        string place = Frontier.Name(terrainHere);
        if (place != Frontier.Name(land.Terrain(before.At)))
            Record(after, Act.Entered, $"Entered {place} at ({after.At.X}, {after.At.Y}). " +
                $"Thirst rises by {HourlyThirst(terrainHere)} per hour here.", null);
        return after;
    }
}
