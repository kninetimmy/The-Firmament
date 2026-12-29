namespace Firmament.Core;

public sealed partial class World
{
    private bool protect, through;
    private int first, refused, steps, housing, walls, extra, hungry, lived;
    private readonly HashSet<int> affected = [];
    private readonly HashSet<int> later = [];

    private bool Defer(Person parent)
    {
        if (through)
        {
            if (first == 0) first = tick;
            affected.Add(parent.Id);
            if (protect) { refused++; return true; }
        }
        if (affected.Contains(parent.Id) && !through) later.Add(parent.Id);
        return false;
    }

    private void CountStep(Passage p)
    {
        steps++;
        if (p.Wall) walls++;
        if (p.Wall || p.Extra > 0 && p.Ground is Footing.Roof or Footing.Frame) housing++;
        extra += p.Extra;
    }

    private void Row(int founders)
    {
        var events = ReadJournal().Events;
        int born = 0, route = 0, starved = 0, old = 0, skirts = 0, used = 0, noPlot = 0;
        foreach (var e in events)
            switch (e.Code)
            {
                case Act.Born:
                    born++;
                    if (e.Detail.Contains("couldn't find room off the through route.")) route++;
                    break;
                case Act.Starved: starved++; break;
                case Act.Died: old++; break;
                case Act.SkirtedPlot: skirts++; break;
                case Act.UsedStreet: used++; break;
                case Act.NoFamilyPlot: noPlot++; break;
            }
        int nodes = 0, open = 0;
        foreach (var s in streets.Values)
        {
            int links = s.Paths | s.Roads;
            if (links == 0 || int.IsPow2(links)) continue;
            nodes++;
            if (s.Ground != Footing.Open) continue;
            int exits = 0;
            foreach (var n in frontier!.Neighbors(s.Site))
            {
                if ((links & StreetSight.Side(s.Site, n)) == 0) continue;
                var t = streets.GetValueOrDefault(n);
                int side = StreetSight.Side(n, s.Site);
                if (t.Ground == Footing.Open && ((t.Closed & side) == 0 || (t.Gates & side) != 0)) exits++;
            }
            if (exits >= 2) open++;
        }
        int alive = Residents.Living.Count;
        if (born != people.Length - founders || alive != people.Length - starved - old ||
            protect && route != 0 || housing > skirts || skirts > steps ||
            seed == 65795824 && !protect && tick == 4357 &&
            (events.Count != 900603 || alive != 336 || born != 147 || route != 78 || starved != 61))
            throw new InvalidDataException($"check failed {seed} {protect} {tick} {events.Count} {alive} {born} {route} {starved}");
        Console.WriteLine($"{seed},{protect},{tick},{founders},{first},{refused},{affected.Count},{later.Count},{born},{route},{noPlot},{alive},{starved},{old},{lived},{hungry},{nodes},{open},{steps},{skirts},{housing},{walls},{extra},{used},{events.Count}");
    }

    public static void Main(string[] args)
    {
        Console.WriteLine("seed,protect,hour,founders,firstThrough,deferrals,parentsThrough,parentsLaterOffRoute,born,throughBorn,noPlot,living,starved,oldAge,personHours,hungryHours,throughNodes,openNodes,steps,skirted,wallRoofFrame,walls,extra,usedStreet,events");
        foreach (string pair in args)
        {
            int[] spec = pair.Split(':').Select(int.Parse).ToArray();
            foreach (bool protect in new[] { false, true }) Run(spec[0], spec[1], protect);
        }
    }

    private static void Run(int seed, int hours, bool protect)
    {
        var w = new World(seed, rules: RuleSets.Parse("frontier-101")) { DecisionWorkers = 1, protect = protect };
        w.History!.HostKeepsPoints = true;
        int founders = w.people.Length;
        for (int h = 1; h <= hours; h++)
        {
            w.Advance();
            foreach (int id in w.Residents.Living)
            {
                w.lived++;
                if (w.people[id].Hunger >= Hungry) w.hungry++;
            }
            if (h is 672 or 1344 or 4357 or 8064 || h == hours) w.Row(founders);
        }
    }
}
