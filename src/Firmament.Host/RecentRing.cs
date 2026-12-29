using Firmament.Core;

namespace Firmament.Host;

// The last six incidents per person, kept as they happen. A keyframe can save
// the trail without decoding a week of journal pages to find it again.
internal sealed class RecentRing
{
    internal const int Kept = 6;
    private Incident?[] entries = [];
    private long[] order = [];
    private int[] seen = [];
    private Incident? latest;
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

    internal Incident[] ForMap(int id)
    {
        int total = id < seen.Length ? seen[id] : 0;
        int count = Math.Min(total, Kept);
        // If this person made the news, the very last position is already
        // in their six. Equal incidents at earlier positions still count.
        bool append = latest != null && latest.PersonId != id;
        var news = new Incident[count + (append ? 1 : 0)];
        for (int i = 0; i < count; i++)
            news[i] = entries[id * Kept + (total - count + i) % Kept]!;
        if (append) news[count] = latest!;
        return news;
    }

    internal void Seed(long count, IReadOnlyList<Incident> trail)
    {
        entries = [];
        order = [];
        seen = [];
        latest = null;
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
        latest = e;
    }
}
