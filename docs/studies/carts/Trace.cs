namespace Firmament.Core;

// Compile in a disposable copy of 9f95120. Call TraceDeparture(guide, index)
// on entry to PackFoundingCart, before either resource can move.
public sealed partial class World
{
    private readonly HashSet<(int Hour, int Guide, Cell Site)> departures = [];
    private readonly Dictionary<Cell, int> lastFull = [];
    private readonly HashSet<Cell> watching = [];
    private readonly Dictionary<Cell, string> ended = [];
    private readonly Dictionary<(int Adult, Cell Site), int> residents = [];
    private readonly HashSet<Cell> towns = [];

    private void TraceDeparture(Person guide, int index)
    {
        var camp = camps[index];
        var yard = camp.Freight;
        int poles = camp.Woodpile?.Length ?? 0;
        if (HasSpare(index) != (poles == 2) || campWork.ContainsKey(index) ||
            camp.IsRuin(tick) || !camp.Shelter!.Covered ||
            !departures.Add((tick, guide.Id, camp.Site)))
            throw new InvalidOperationException("Unexpected source or duplicate departure.");

        string cart = yard?.BuiltAt == null ? "unbuilt" : yard.Loads < CartLife ? "ready" : "worn";
        int bin = camp.Granary!.BuiltAt;
        int full = lastFull.GetValueOrDefault(camp.Site);
        Console.WriteLine($"go,{tick},{guide.Id},{camp.Site.X},{camp.Site.Y},{cart},{poles}," +
            $"{yard?.Trips},{yard?.WheelAt},{yard?.BuiltAt},{yard?.Loads},{bin},{(full > bin ? full : 0)}," +
            (full > bin ? ended.GetValueOrDefault(camp.Site) : ""));
    }

    private void Study(int hours)
    {
        History!.HostKeepsPoints = true;
        int led = 0, loaded = 0, built = 0, arrived = 0;
        while (tick < hours)
        {
            int start = events.Count;
            Advance();
            for (int j = start; j < events.Count; j++)
            {
                var e = events[j];
                if (e.Code == Act.BuiltCart) built++;
                if (e.Code == Act.LoadedFoundingCart) loaded++;
                if (e.CampSite is not Cell site) continue;
                if (e.Code == Act.LedParty)
                {
                    if (!departures.Remove((tick, e.PersonId, site)))
                        throw new InvalidOperationException("Untraced party.");
                    led++;
                }
                if (e.Code == Act.StoredPole && RequiredCamp(site) is { Granary: not null, Woodpile.Length: 2 })
                {
                    lastFull[site] = tick;
                    watching.Add(site);
                    ended.Remove(site);
                }
                if (e.Code == Act.FoundedTown)
                {
                    var camp = RequiredCamp(site);
                    var origin = camp.LastClearance?.Party ?? camp.Origin!;
                    if (origin.SettledAt != tick || origin.LeaderId != e.PersonId)
                        throw new InvalidOperationException("Mismatched arrival.");
                    foreach (int id in origin.Founders!) residents.Add((id, site), tick);
                    towns.Add(site);
                    arrived++;
                    Console.WriteLine($"town,{tick},{e.PersonId},{site.X},{site.Y},{origin.DepartedAt},{origin.Founders.Count}");
                }
                if (e.Code == Act.Leave && residents.Remove((e.PersonId, site), out int since))
                    Console.WriteLine($"leave,{tick},{e.PersonId},{site.X},{site.Y},{since},{e.Detail}");
            }
            foreach (var site in watching)
            {
                if (RequiredCamp(site).Woodpile?.Length == 2) continue;
                watching.Remove(site);
                var actions = new List<Act>();
                for (int j = start; j < events.Count; j++)
                    if (events[j].CampSite == site) actions.Add(events[j].Code);
                ended[site] = $"{tick},{string.Join('+', actions)}";
            }
            if (departures.Count != 0) throw new InvalidOperationException("Packing without departure.");
            if (tick % 3360 == 0 || tick == hours)
            {
                var live = people.Where(p => !p.Dead).ToArray();
                int occupied = live.Select(p => p.Base?.Site ?? p.Home).Distinct().Count(towns.Contains);
                Console.WriteLine($"census,{tick},{live.Length},{led},{loaded},{built},{arrived},{towns.Count},{occupied}");
            }
        }
        foreach (var ((id, site), since) in residents)
        {
            var p = people[id];
            if (!p.Dead && p.Base?.Site != site) throw new InvalidOperationException("Missing exit.");
            Console.WriteLine($"{(p.Dead ? "died" : "stayed")},{tick},{id},{site.X},{site.Y},{since}");
        }
    }

    public static void Main(string[] args)
    {
        var world = new World(int.Parse(args[0]), rules: RuleSet.Towns) { DecisionWorkers = 1 };
        world.Study(int.Parse(args[1]));
    }
}
