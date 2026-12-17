using System.Runtime.InteropServices;

namespace Firmament.Core;

public sealed partial class World
{
    private ReplayIndex? history;

    // Only a fresh run or a complete, verified replay can supply starting points.
    // Keep one prefix of incident references, not a growing journal per point.
    internal sealed class ReplayIndex
    {
        private readonly Lock gate = new();
        private readonly List<(Snapshot State, int Count)> points = [];
        private readonly List<Incident> journal = [];
        private int spacing = Frontier.HoursPerYear / 2;

        internal void Remember(World live)
        {
            if (live.tick % spacing != 0) return;
            var state = live.Capture([]);
            lock (gate)
            {
                journal.AddRange(CollectionsMarshal.AsSpan(live.events)[journal.Count..]);
                points.Add((state, journal.Count));
                // Keep coverage back to founding as the world grows older.
                if (points.Count >= 128)
                {
                    spacing *= 2;
                    points.RemoveAll(p => p.State.Tick % spacing != 0);
                }
            }
        }

        internal void Start(World replay, Snapshot published, int through)
        {
            Snapshot saved;
            lock (gate)
            {
                int i = points.FindLastIndex(p => p.State.Tick <= through);
                if (i < 0) return;
                var point = points[i];
                saved = point.State;
                if (saved.Seed != replay.seed || saved.Rules != replay.rules ||
                    saved.Patches[0].RegrowHours != replay.patches[0].RegrowHours ||
                    !(saved.NewAges ?? []).SequenceEqual((published.NewAges ?? [])
                        .TakeWhile(a => a != null && a.FoundedAt <= saved.Tick)))
                    return;
                replay.events.Clear();
                replay.events.AddRange(CollectionsMarshal.AsSpan(journal)[..point.Count]);
            }

            replay.tick = saved.Tick;
            replay.people = saved.People.Select(CopyPerson).ToArray();
            replay.patches = [.. saved.Patches];
            replay.shelters = saved.Shelters?.Select(s => s.Copy()).ToArray();
            if (saved.Camps != null) replay.camps.AddRange(saved.Camps.Select(c => c.Copy()));
            if (saved.Fire != null) replay.fires.Add(saved.Fire);
            if (saved.Kindled != null) replay.fires.AddRange(saved.Kindled);
            if (saved.NewAges != null) replay.newAges.AddRange(saved.NewAges);
            if (saved.Fellings != null)
                foreach (var cut in saved.Fellings)
                {
                    replay.fellings.Add(cut);
                    replay.lastCut[cut.Site] = cut.Tick;
                }
        }
    }
}
