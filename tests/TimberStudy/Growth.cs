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
        int hungryHours = 0, livingHours = 0;
        var explorers = new HashSet<int>();
        var distant = new HashSet<(int Person, int Departure)>();
        int departures = 0, discoveries = 0, meals = 0, returns = 0, settled = 0;
        int interrupted = 0, died = 0;

        while (tick < years * Year)
        {
            int before = people.Length;
            int firstEvent = events.Count;
            Advance();
            if (rules.HasCuriosity || people.Length > before)
                for (int i = firstEvent; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e is { Code: Act.Born, CampSite: { } site }) lastBirth[site] = tick;
                    switch (e.Code)
                    {
                        case Act.WentExploring:
                            departures++;
                            explorers.Add(e.PersonId);
                            break;
                        case Act.BeyondTrail: discoveries++; break;
                        case Act.Resupplied: meals++; break;
                        case Act.ReturnedFromExploring:
                            returns++;
                            explorers.Remove(e.PersonId);
                            break;
                        case Act.Adopt:
                            if (explorers.Remove(e.PersonId)) settled++;
                            break;
                        case Act.StoppedExploring:
                            if (explorers.Remove(e.PersonId)) interrupted++;
                            break;
                        case Act.Died or Act.Starved:
                            if (explorers.Remove(e.PersonId)) died++;
                            break;
                    }
                }

            occupied.Clear();
            int living = 0;
            foreach (var p in people)
            {
                if (p.Dead) continue;
                living++;
                if (p.Hunger >= Hungry) hungryHours++;
                if (p.Trek?.Exploration is { } trip && p.At.Distance(trip.Home, Wraps) >= 24)
                    distant.Add((p.Id, p.Trek.Since));
                if (p.Base != null) occupied.Add(p.Base.Site);
                if (!Adult(p, tick)) continue;
                adults.Add(p.Id);
                // Count each adult once per 24 hours. Needs and cover must coincide.
                if (!supplied.Contains(p.Id) && FamilyNeedsMet(p) && UnderCover(p)) supplied.Add(p.Id);
            }
            peak = Math.Max(peak, living);
            livingHours += living;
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
            var ground = people.SelectMany(p => p.Trail ?? []).Where(c => !Frontier.InVale(c)).ToHashSet();
            if (departures != returns + settled + interrupted + died + explorers.Count ||
                !explorers.SetEquals(people.Where(p => p.Trek?.Exploration != null).Select(p => p.Id)))
                throw new InvalidDataException($"Exploration census disagrees with {rules.Label()} seed {seed} at hour {tick}.");
            census.Add(new
            {
                year = tick / Year,
                living,
                births = people.Length - founders,
                hunger = people.Count(p => p.Goal.Code == Act.Starved),
                hungryHours,
                livingHours,
                ground = ground.Count,
                furthest = ground.Select(BeyondVale).DefaultIfEmpty().Max(),
                exploration = new
                {
                    departures,
                    discoveries,
                    distant = distant.Count,
                    meals,
                    returns,
                    settled,
                    interrupted,
                    died,
                    away = explorers.Count
                },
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
