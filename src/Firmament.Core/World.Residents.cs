namespace Firmament.Core;

public sealed partial class World
{
    // Only the IDs are stable. A lesson or a job can replace a person before
    // the next pass, and past residents still occupy their original array slots.
    private sealed class ResidentIndex
    {
        internal Person[] Source;
        internal readonly List<int> Living = [];
        internal readonly List<int> Dead = [];
        internal readonly Dictionary<Cell, List<int>> DeadAt = [];
        internal ILookup<Cell, Person>? FormerResidents;

        internal ResidentIndex(Person[] source)
        {
            Source = source;
            foreach (var p in source)
                if (p.Dead) RecordDeath(p);
                else Living.Add(p.Id);
        }

        internal void RecordDeath(Person p)
        {
            Dead.Add(p.Id);
            FormerResidents = null;
            if (!DeadAt.TryGetValue(p.At, out var ids)) DeadAt.Add(p.At, ids = []);
            // Death order need not be birth order.
            ids.Insert(~ids.BinarySearch(p.Id), p.Id);
        }
    }

    private ResidentIndex? residents;

    // A replay point or a new age can replace the whole array between hours.
    private ResidentIndex Residents
    {
        get
        {
            if (residents?.Source == people) return residents;
            indexedLocations = false;
            return residents = new(people);
        }
    }
}
