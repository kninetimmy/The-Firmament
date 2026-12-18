namespace Firmament.Core;

// Select an existing river mouth. The observer and simulation use the same
// planet, including the distinction between a drinking bank and salt water.
internal static class CoastalVillage
{
    private static readonly string[] Given = ["Ana", "Bram", "Cora", "Ivo", "Dara", "Ena", "Finn", "Gwen",
        "Hale", "Jori", "Kira", "Lio", "Mara", "Nell", "Oren", "Pia", "Quin", "Rae", "Sela", "Tavi",
        "Una", "Vale", "Wren", "Yara", "Zev", "Ari", "Bela", "Cai", "Dina", "Esme"];
    private static readonly string[] Surnames = ["Reed", "Cove", "Pike", "Briar", "Brook", "Hill", "Ash", "Marsh", "Dell"];

    internal static int Population(int seed) =>
        100 + (Frontier.Sample(seed, 0, 0, 101) * 256 + Frontier.Sample(seed, 0, 0, 102)) % 151;

    internal static (Patch[], Person[]) Found(Frontier land, int seed, bool regrowth)
    {
        int count = Population(seed);
        // Prefer temperate mouths. Some continents only have enough room
        // beside a river farther from the equator.
        foreach (var source in land.CoastalRivers.OrderBy(p => Math.Abs(p.Y) > 8000))
        {
            // Leave space for a contiguous survey on either side of the village.
            if (Math.Abs(source.Y) > Frontier.Radius - 256 ||
                Math.Abs(source.X) > Frontier.Circumference / 2 - 256) continue;
            if (RiverMouth(land, source) is not { } shore) continue;
            if (Settle(land, shore, count, regrowth) is { } village) return village;
        }
        throw new InvalidOperationException($"No coastal village for seed {seed} with {count} homes.");
    }

    private static Cell? RiverMouth(Frontier land, Cell source)
    {
        if (!Frontier.Fresh(land.Terrain(source))) return null;
        var seen = new HashSet<Cell> { source };
        var queue = new Queue<Cell>();
        queue.Enqueue(source);
        while (queue.TryDequeue(out var water))
            foreach (var next in land.Neighbors(water))
            {
                if (next.Distance(source) > 200 || !seen.Add(next)) continue;
                char code = land.Terrain(next);
                if (Frontier.Fresh(code)) queue.Enqueue(next);
                else if (!Frontier.Water(code) && land.Neighbors(next).Any(c => land.Terrain(c) is 'o' or 'O'))
                    return next;
            }
        return null;
    }

    private static (Patch[], Person[])? Settle(Frontier land, Cell shore, int count, bool regrowth)
    {
        var ground = new HashSet<Cell> { shore };
        var plots = new List<Cell> { shore };
        var banks = new List<Cell>();
        var groves = new List<Cell>();
        for (int i = 0; i < plots.Count; i++)
        {
            var here = plots[i];
            bool bank = false;
            foreach (var next in land.Neighbors(here))
            {
                var terrain = land.Terrain(next);
                if (Frontier.Fresh(terrain)) bank = true;
                if (!Frontier.Water(terrain) && next.Distance(shore) <= 54 && ground.Add(next))
                    plots.Add(next);
            }
            if (bank) banks.Add(here);
            // The village tends pears beside the fresh channel, including on
            // sandy banks where the planet's wild woodland fruit cannot grow.
            if (here != shore && (bank && land.Sample(here.X, here.Y, 105) < 85 && !land.HasTimber(here) ||
                land.WildFruit(here, 0, regrowth, true, true) is { IsBlackberry: false })) groves.Add(here);
        }
        if (groves.Count * 5 < count) return null;
        var water = Paths(ground, banks, 10);
        var food = Paths(ground, groves, 7);
        var suitable = plots.Where(p => water.ContainsKey(p) && food.TryGetValue(p, out var next) &&
            next != p && land.WildFruit(p, 0, false, true) == null).ToArray();
        if (suitable.Length < count * 2) return null;

        // Keep a row of homes at the water's edge. Spread the rest along
        // the river, leaving room between plots for the next generation.
        var beach = suitable.Where(p => land.Neighbors(p).Any(c => land.Terrain(c) is 'o' or 'O')).Take(10).ToArray();
        if (beach.Length < 6) return null;
        var inland = suitable.Except(beach).ToArray();
        Cell[] homes = [.. beach, .. Enumerable.Range(0, count - beach.Length)
            .Select(i => inland[i * inland.Length / (count - beach.Length)])];
        int width = homes.Max(p => p.X) - homes.Min(p => p.X) + 1;
        int height = homes.Max(p => p.Y) - homes.Min(p => p.Y) + 1;
        if (width * height < 3 * Valley.Width * Valley.Height) return null;

        var people = new Person[count];
        var patches = new List<Patch>();
        var trees = new Dictionary<Cell, Patch>();
        for (int id = 0; id < count; id++)
        {
            var home = homes[id];
            var trail = new List<Cell> { home };
            for (var at = home; water[at] != at; at = water[at]) trail.Add(water[at]);
            var tree = home;
            while (food[tree] != tree)
            {
                tree = food[tree];
                if (!trail.Contains(tree)) trail.Add(tree);
            }
            if (!trees.TryGetValue(tree, out var patch))
            {
                // An established grove has the same yield as Alder Vale's low orchard.
                patch = new(patches.Count, $"Shore pears ({tree.X}, {tree.Y})", tree, 6, 6, regrowth ? 5 : 0);
                patches.Add(patch);
                trees.Add(tree, patch);
            }
            string name = $"{Given[id % Given.Length]} {Surnames[id / Given.Length]}";
            people[id] = new(id, name, home, home, land.Sample(home.X, home.Y, 103) % World.Hungry,
                land.Sample(home.X, home.Y, 104) % 32, 0, [new(patch.Id, patch.Portions, 0)],
                new(Act.AtCover, "Resting near the river mouth.", 0), id % 3 * 2)
            { Trail = [.. trail] };
        }
        return (patches.ToArray(), people);
    }

    // Work outwards once per resource. Each founder remembers only their
    // own walks, and neither a river nor the sea can be crossed on foot.
    private static Dictionary<Cell, Cell> Paths(HashSet<Cell> ground, List<Cell> sources, int range)
    {
        var toward = sources.ToDictionary(site => site);
        var queue = new Queue<Cell>(sources);
        for (int step = 0; step < range; step++)
            for (int remaining = queue.Count; remaining > 0; remaining--)
            {
                var at = queue.Dequeue();
                foreach (var next in Valley.Neighbors(at))
                    if (ground.Contains(next) && toward.TryAdd(next, at)) queue.Enqueue(next);
            }
        return toward;
    }
}
