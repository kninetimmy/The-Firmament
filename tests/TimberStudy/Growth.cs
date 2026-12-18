namespace Firmament.Core;

public sealed partial class World
{
    private object MeasureGrowth(int years)
    {
        int BeyondVale(Cell site) =>
            Math.Abs(site.X - Math.Clamp(site.X, 0, terrain[0].Length - 1)) +
            Math.Abs(site.Y - Math.Clamp(site.Y, 0, terrain.Length - 1));

        int founders = people.Length;
        var census = new List<object>();
        var occupied = new HashSet<Cell>();
        var stays = new Dictionary<Cell, (int Last, int Run, int Best)>();
        bool Inhabited(Cell site) => stays.GetValueOrDefault(site).Last == tick;
        var chain = new Stack<Cell>();
        Cell[] longestChainSites = [];
        int? longestChainAt = null;
        int longestThreeHours = 0, furthestEdge = -1;
        object? firstThree = null, furthestThree = null;
        var lastBirth = new Dictionary<Cell, int>();
        var generations = new HashSet<Cell>();
        var adults = new HashSet<int>();
        var supplied = new HashSet<int>();
        int adultDays = 0, suppliedDays = 0, lostRoofs = 0, peak = founders;

        while (tick < years * Year)
        {
            int before = people.Length;
            int firstEvent = events.Count;
            Advance();
            if (people.Length > before)
                for (int i = firstEvent; i < events.Count; i++)
                    if (events[i] is { Code: Act.Born, CampSite: { } site }) lastBirth[site] = tick;

            occupied.Clear();
            int living = 0;
            foreach (var p in people)
            {
                if (p.Dead) continue;
                living++;
                if (p.Base != null) occupied.Add(p.Base.Site);
                if (!Adult(p, tick)) continue;
                adults.Add(p.Id);
                // Count each adult once per 24 hours. Needs and cover must coincide.
                if (!supplied.Contains(p.Id) && FamilyNeedsMet(p) && UnderCover(p)) supplied.Add(p.Id);
            }
            peak = Math.Max(peak, living);
            TrackStays(occupied, stays);
            int chainNow = 0;
            foreach (var site in occupied)
            {
                if (!Inhabited(site)) continue;
                var stay = stays[site];
                if (stay.Run >= 20 * Year && lastBirth.GetValueOrDefault(site) > tick - stay.Run &&
                    BeyondVale(site) > 0) generations.Add(site);

                // Origins survive abandonment. Every link must have residents this hour.
                chain.Clear();
                chain.Push(site);
                int overlap = stay.Run;
                while (camps[campIndexes[chain.Peek()]].Origin is { } origin && Inhabited(origin.From))
                {
                    if (chain.Count == occupied.Count)
                        throw new InvalidDataException($"Cyclic branch on seed {seed} at hour {tick}.");
                    chain.Push(origin.From);
                    overlap = Math.Min(overlap, stays[origin.From].Run);
                    if (chain.Count == 3) longestThreeHours = Math.Max(longestThreeHours, overlap);
                }
                chainNow = Math.Max(chainNow, chain.Count);
                if (chain.Count > longestChainSites.Length)
                {
                    longestChainAt = tick;
                    longestChainSites = chain.ToArray();
                }
                if (chain.Count >= 3 && BeyondVale(site) > furthestEdge)
                {
                    furthestEdge = BeyondVale(site);
                    furthestThree = new { hour = tick, edge = furthestEdge, sites = chain.ToArray() };
                    firstThree ??= furthestThree;
                }
            }
            if (tick % 24 != 0) continue;
            adultDays += adults.Count;
            suppliedDays += supplied.Count;
            adults.Clear();
            supplied.Clear();
            lostRoofs += camps.Count(c => c.LastDamage is { RoofLost: true } loss && loss.Tick == tick);
            if (tick % Year != 0 || tick / Year is not (20 or 25 or 40 or 50 or 60 or 80 or 100)) continue;

            var sites = occupied.Where(Inhabited).ToArray();
            var branches = camps.Where(c => c.Origin != null).ToArray();
            var parents = people.Skip(founders).Select(p => p.ParentId!.Value).ToHashSet();
            census.Add(new
            {
                year = tick / Year,
                living,
                births = people.Length - founders,
                hunger = people.Count(p => p.Goal.Code == Act.Starved),
                oldAge = people.Count(p => p.Goal.Code == Act.Died),
                parentsBornHere = parents.Count(id => id >= founders),
                inhabited = sites.Length,
                inhabitedBeyondVale = sites.Count(s => BeyondVale(s) > 0),
                branchesFounded = branches.Length,
                branchesInhabited = branches.Count(c => Inhabited(c.Site)),
                chainNow,
                longestChain = longestChainSites.Length,
                longestChainAt,
                longestChainSites,
                longestThreeHours,
                edge = sites.Select(BeyondVale).DefaultIfEmpty().Max(),
                generations = generations.Count,
                adultDays,
                suppliedDays,
                lostRoofs
            });
        }
        if (people.Length - founders != events.Count(e => e.Code == Act.Born) ||
            people.Count(p => p.Dead) != events.Count(e => e.Code is Act.Died or Act.Starved))
            throw new InvalidDataException($"Growth census disagrees with {rules.Label()} seed {seed}.");
        return new { seed, rules = rules.Label(), founders, peak, firstThree, furthestThree, census };
    }
}
