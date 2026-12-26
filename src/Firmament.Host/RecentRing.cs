using Firmament.Core;

namespace Firmament.Host;

// The last six incidents per person, kept as they happen. A keyframe can save
// the trail without decoding a week of journal pages to find it again.
internal sealed class RecentRing
{
    private const int Kept = 6;
    private Incident?[] entries = [];
    private long[] order = [];
    private int[] seen = [];
    internal long Count { get; private set; }

    internal sealed record Copy(Incident?[] Entries, long[] Order)
    {
        internal Incident[] InOrder()
        {
            var keys = new List<long>(Order.Length);
            var found = new List<Incident>(Order.Length);
            for (int i = 0; i < Entries.Length; i++)
                if (Entries[i] is { } e)
                {
                    keys.Add(Order[i]);
                    found.Add(e);
                }
            var result = found.ToArray();
            Array.Sort(keys.ToArray(), result);
            return result;
        }
    }

    internal Copy Detach() => new([.. entries], [.. order]);

    internal void Seed(long count, IReadOnlyList<Incident> trail)
    {
        entries = [];
        order = [];
        seen = [];
        // Only relative order matters. Everything already seen sorts before a new incident.
        Count = -trail.Count;
        foreach (var e in trail) Add(e);
        Count = count;
    }

    internal void Add(Incident e)
    {
        if (e.PersonId >= seen.Length)
        {
            int people = Math.Max(e.PersonId + 1, seen.Length * 2);
            Array.Resize(ref seen, people);
            Array.Resize(ref entries, people * Kept);
            Array.Resize(ref order, people * Kept);
        }
        int slot = e.PersonId * Kept + seen[e.PersonId]++ % Kept;
        entries[slot] = e;
        order[slot] = Count++;
    }
}
