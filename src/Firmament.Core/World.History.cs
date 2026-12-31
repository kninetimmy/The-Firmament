using System.Collections.Immutable;

namespace Firmament.Core;

public sealed partial class World
{
    private ReplayIndex? history;
    internal ReplayIndex? History => history;

    // Read receives the published world being revisited. A keyframe borrows its journal pages.
    internal sealed record ReplayPoint(int Tick,
        Func<Snapshot, CancellationToken, (Snapshot? State, Incident[]? Recent)> ReadWithRecent, Action? Release = null)
    {
        internal Snapshot? Read(Snapshot published) => ReadWithRecent(published, default).State;
        internal static ReplayPoint InMemory(Snapshot state) => new(state.Tick, (_, _) => (state, null));
    }

    // Only a fresh run or a complete, verified replay can supply starting points.
    internal sealed class ReplayIndex
    {
        private readonly Lock gate = new();
        private readonly List<ReplayPoint> points = [];
        // A disk writer finishes reading the snapshot before it returns. Its
        // point must be independent of the arrays about to reach the observer.
        internal Func<Snapshot, ReplayPoint?>? StoreDetached { get; set; }
        private int spacing = Frontier.HoursPerYear / 2;

        // The host adds its keyframes here once they are durable. The clock captures nothing extra.
        internal bool HostKeepsPoints { get; set; }

        internal void Add(ReplayPoint point)
        {
            lock (gate)
            {
                points.RemoveAll(p => p.Tick == point.Tick);
                points.Insert(points.FindLastIndex(p => p.Tick < point.Tick) + 1, point);
            }
        }

        internal void Drop(int hour)
        {
            lock (gate) points.RemoveAll(p => p.Tick == hour);
        }

        internal Snapshot? Remember(World live)
        {
            if (HostKeepsPoints || live.tick % spacing != 0) return null;
            var snapshot = live.Capture();
            var store = StoreDetached;
            var point = store == null ? ReplayPoint.InMemory(snapshot) : store(snapshot);
            if (point == null) return snapshot;
            lock (gate)
            {
                points.Add(point);
                // Keep coverage back to founding as the world grows older.
                if (points.Count >= 128)
                {
                    spacing *= 2;
                    points.RemoveAll(p =>
                    {
                        if (p.Tick % spacing == 0) return false;
                        p.Release?.Invoke();
                        return true;
                    });
                }
            }
            // In-memory points keep this copy private for future visits.
            return store == null ? null : snapshot;
        }

        internal (long Count, Incident[] Events)? Start(World replay, Snapshot published, int through,
            CancellationToken cancellation)
        {
            ReplayPoint point;
            lock (gate)
            {
                int i = points.FindLastIndex(p => p.Tick <= through);
                if (i < 0) return null;
                point = points[i];
            }

            // A slow historical read must not hold the live index lock. A
            // retired or unavailable shortcut just means replaying from founding.
            var (saved, recent) = point.ReadWithRecent(published, cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (saved == null || saved.Tick != point.Tick || saved.Seed != replay.seed || saved.Level != replay.rules ||
                saved.PopulationLimit != replay.populationLimit ||
                saved.Patches[0].RegrowHours != replay.patches[0].RegrowHours ||
                !(saved.NewAges ?? []).SequenceEqual((published.NewAges ?? [])
                    .TakeWhile(a => a != null && a.FoundedAt <= saved.Tick)))
                return null;
            Resume(replay, saved, verified: true);
            return recent == null ? null : (saved.IncidentCount, recent);
        }

        // Only the private replay index and authenticated disk readers can vouch for a lost trail.
        internal static void Resume(World replay, Snapshot saved, bool verified = false)
        {
            if (saved.PopulationLimit != replay.populationLimit ||
                saved.PopulationLimit is int limit && saved.PersonRows.Count(p => !p.Dead) > limit)
                throw new InvalidDataException("Checkpoint population does not match the world's limit.");
            if (saved.Events is PagedJournal journal)
            {
                replay.journalPages = journal.Pages;
                replay.events = journal.Tail.ToBuilder();
            }
            else replay.events = saved.Events.ToImmutableList().ToBuilder();

            replay.tick = saved.Tick;
            replay.nextRoofSurvey = 0;
            if (saved.Withdrawals != null) replay.RestoreBoatWithdrawals(saved.Withdrawals);
            if (saved.Excavations != null)
                foreach (var cut in saved.Excavations)
                    replay.workings.Add(cut.Site, (cut.Taken, replay.RichRock(cut.Site)));
            ValidateWorkSightings(saved);
            ValidateFoodTallies(saved);
            ValidateTownCenters(saved, allowLegacyPortMemories: verified);
            ValidateWells(saved);
            if (saved.Footpaths != null)
                foreach (var path in saved.Footpaths) replay.footpaths.Add((path.From, path.To), path);
            replay.people = saved.People.Select(CopyPerson).ToArray();
            replay.patches = [.. saved.Patches];
            if (saved.Ecology != null) replay.biosphere!.Resume(saved.Ecology);
            replay.shelters = saved.Shelters?.Select(s => s.Copy()).ToArray();
            if (saved.Camps != null)
            {
                foreach (var camp in saved.Camps)
                {
                    ValidateStreet(camp, replay.rules, saved.Tick);
                    ValidatePortWatch(camp, replay.rules, saved.Tick);
                }
                replay.camps.AddRange(saved.Camps.Select(c => c.Copy()));
                // A trader can check for a roof before the first visit updates the index.
                replay.IndexCamps();
            }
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
