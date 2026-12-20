using System.Collections.Immutable;

namespace Firmament.Core;

public sealed partial class World
{
    private ReplayIndex? history;

    // Only a fresh run or a complete, verified replay can supply starting points.
    internal sealed class ReplayIndex
    {
        private readonly Lock gate = new();
        private readonly List<Snapshot> points = [];
        private int spacing = Frontier.HoursPerYear / 2;

        internal void Remember(World live)
        {
            if (live.tick % spacing != 0) return;
            var state = live.Capture();
            lock (gate)
            {
                points.Add(state);
                // Keep coverage back to founding as the world grows older.
                if (points.Count >= 128)
                {
                    spacing *= 2;
                    points.RemoveAll(p => p.Tick % spacing != 0);
                }
            }
        }

        internal void Start(World replay, Snapshot published, int through)
        {
            Snapshot saved;
            lock (gate)
            {
                int i = points.FindLastIndex(p => p.Tick <= through);
                if (i < 0) return;
                saved = points[i];
                if (saved.Seed != replay.seed || saved.Level != replay.rules ||
                    saved.Patches[0].RegrowHours != replay.patches[0].RegrowHours ||
                    !(saved.NewAges ?? []).SequenceEqual((published.NewAges ?? [])
                        .TakeWhile(a => a != null && a.FoundedAt <= saved.Tick)))
                    return;
            }

            Resume(replay, saved);
        }

        // Only for a fresh world with the same founders and an already verified snapshot.
        internal static void Resume(World replay, Snapshot saved)
        {
            if (saved.Events is PagedJournal journal)
            {
                replay.journalPages = journal.Pages;
                replay.events = journal.Tail.ToBuilder();
            }
            else replay.events = saved.Events.ToImmutableList().ToBuilder();

            replay.tick = saved.Tick;
            if (saved.Excavations != null)
                foreach (var cut in saved.Excavations)
                    replay.workings.Add(cut.Site, (cut.Taken, replay.RichRock(cut.Site)));
            replay.people = saved.People.Select(CopyPerson).ToArray();
            replay.patches = [.. saved.Patches];
            if (saved.Ecology != null) replay.biosphere!.Resume(saved.Ecology);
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
