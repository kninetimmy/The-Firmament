using System.Buffers;
using System.Collections.Immutable;

namespace Firmament.Core;

public sealed partial class World
{
    // As with camp sightings, short replay fixtures can force a partition count.
    internal int? DecisionWorkers { get; init; }

    // Two residents can reach the same site from opposite sides. Check each
    // pair of cells once, including across the date line.
    private static readonly (int X, int Y)[] WithinTwo = [(1, 0), (2, 0), (0, 1), (0, 2), (1, 1), (-1, 1)];

    private struct DecisionLink
    {
        internal int Parent, Carer, Group, Next;
    }

    private int DecisionGroups(DecisionLink[] links, int[] heads)
    {
        int Root(int id)
        {
            while (links[id].Parent != id)
            {
                links[id].Parent = links[links[id].Parent].Parent;
                id = links[id].Parent;
            }
            return id;
        }
        void Join(int left, int right)
        {
            int a = Root(left), b = Root(right);
            links[Math.Max(a, b)].Parent = Math.Min(a, b);
        }

        // All other former residents are cold. A dependent can still follow
        // a dead carer's plan, so initialize those roots before any joins.
        var living = Residents.Living;
        foreach (int id in living)
        {
            var p = people[id];
            int carer = Dependent(p, tick) ? CarerId(p) : -1;
            links[id] = new() { Parent = id, Carer = carer, Group = -1 };
            if (carer >= 0 && people[carer].Dead)
                links[carer] = new() { Parent = carer, Group = -1 };
        }
        foreach (var (at, id) in peopleAt)
        {
            for (int other = nextAtSite[id]; other >= 0; other = nextAtSite[other]) Join(id, other);
            foreach (var (x, y) in WithinTwo)
                if (peopleAt.TryGetValue(new(Frontier.Longitude(at.X + x), at.Y + y), out int other))
                    Join(id, other);
        }

        foreach (int id in living)
        {
            var p = people[id];
            if (links[id].Carer >= 0) Join(id, links[id].Carer);
            // A traveller can reserve a portion on behalf of a distant camp.
            if ((p.Voyage != null || p.Trek != null || p.Expedition != null) &&
                p.Base is { } home && peopleAt.TryGetValue(home.Site, out int host)) Join(p.Id, host);
        }

        // Link from youngest to oldest, so each group runs in birth order.
        int count = 0;
        for (int i = living.Count - 1; i >= 0; i--)
        {
            int id = living[i];
            ref int group = ref links[Root(id)].Group;
            if (group < 0)
            {
                group = count++;
                heads[group] = -1;
            }
            links[id].Next = heads[group];
            heads[group] = id;
        }
        return count;
    }

    private Incident[]?[] PlanIndependent(Person?[] partners, (Person Person, int? Claim)[] plans, int workers)
    {
        IndexCamps();
        IndexLocations();
        // Boat material lookups can otherwise read the journal lazily during selection.
        _ = BoatMaterials;
        var notes = new Incident[]?[people.Length];
        foreach (int id in Residents.Dead) plans[id] = (people[id], null);
        int livingCount = Residents.Living.Count;
        if (livingCount == 0) return notes;

        var links = ArrayPool<DecisionLink>.Shared.Rent(people.Length);
        var heads = ArrayPool<int>.Shared.Rent(livingCount);
        try
        {
            PlanGroups(partners, plans, workers, links, heads, notes);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(heads);
            ArrayPool<DecisionLink>.Shared.Return(links);
        }
        return notes;
    }

    private void PlanGroups(Person?[] partners, (Person Person, int? Claim)[] plans, int workers,
        DecisionLink[] links, int[] heads, Incident[]?[] notes)
    {
        // Regional stocks only decrease during decisions. A failed grazing
        // or browse check stays false. Any action relying on a positive check
        // runs in order, without linking an entire region's residents.
        int count = DecisionGroups(links, heads);

        // A sailor settling overseas can replace the plot supplying a fire
        // back home. Leave anyone beside a live flame in resident order.
        bool burning = fires.Exists(fire => fire.OutAt > tick);
        int summerThirst = SummerThirst;

        // Only the journal builder is private. Selection reads the settled indexes;
        // an independent action may replace its own resident and emit incidents.
        var options = new ParallelOptions { MaxDegreeOfParallelism = workers };
        Parallel.For(0, count, options, () =>
        {
            var reader = (World)MemberwiseClone();
            reader.events = ImmutableList.CreateBuilder<Incident>();
            List<(int Id, int Patch)> packers = [];
            List<int> requests = [];
            return (reader, packers, requests);
        }, (group, _, local) =>
        {
            var (reader, packers, requests) = local;
            for (int id = heads[group]; id >= 0; id = links[id].Next)
            {
                var p = people[id];
                if (burning && reader.NearbyFire(p) >= 0) break;
                int carer = links[id].Carer;
                var guardian = carer >= 0 ? plans[carer].Person : null;
                // From the first shared action on, this group's later readers
                // must see its effects. Leave the entire suffix for resident order.
                if (reader.Decide(p, partners[id], guardian, packers, requests, summerThirst, independentOnly: true)
                    is not { } plan)
                {
                    // A caravan may have seen fruit or lost a ration before it
                    // reached shared work. Resident order will repeat that turn.
                    reader.events.Clear();
                    break;
                }
                plans[id] = plan;
                if (reader.events.Count == 0) continue;
                notes[id] = [.. reader.events];
                reader.events.Clear();
            }
            return local;
        }, _ => { });
    }
}
