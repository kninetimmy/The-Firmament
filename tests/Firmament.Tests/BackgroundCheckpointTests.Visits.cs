using System.Globalization;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
    [Fact]
    public void AFullArchiveKeepsRecentWeeksAndSpreadsOlderVisitsAcrossYears()
    {
        // One byte stands for a 53 MB checkpoint: 75 fit in the default 4 GB.
        using var files = new Keyframes(Folder) { DiskBudget = 75 };
        Directory.CreateDirectory(Folder);
        var kept = new List<int>();
        for (int week = 1; week <= 560; week++)
        {
            int hour = week * WorldStore.Week;
            File.WriteAllBytes(files.PathFor(hour), [1]);
            kept.Add(hour);
            foreach (int retired in files.Surplus(kept))
            {
                File.Delete(files.PathFor(retired));
                kept.Remove(retired);
            }
            Assert.True(kept.Count <= 75);
            Assert.Equal(Enumerable.Range(Math.Max(1, week - 3), Math.Min(week, 4)).Select(w => w * WorldStore.Week),
                kept.TakeLast(4));
        }
        Assert.Equal(75, kept.Count);
        Assert.All(kept.Zip(kept.Prepend(0)), pair => Assert.InRange(pair.First - pair.Second, 1, 8 * WorldStore.Week));
    }

    [Fact]
    public void TheNextVisitMustFitInBytesAfterReservingBothRecoveryFiles()
    {
        Directory.CreateDirectory(Folder);
        using var files = new Keyframes(Folder) { DiskBudget = 10 };
        int[] hours = [168, 336, 504, 672, 690];
        foreach (int hour in hours) File.WriteAllBytes(files.PathFor(hour), new byte[hour == 504 ? 6 : 3]);
        Assert.Equal([168, 504], files.Surplus(hours).Order());
        using var recoveryOnly = new Keyframes(Folder) { DiskBudget = 0 };
        Assert.Equal([168, 336, 504], recoveryOnly.Surplus(hours).Order());
    }

    private sealed class UnreadablePage : IIncidentPage
    {
        public IReadOnlyList<int> People => throw new InvalidOperationException("Inspected a page before the checkpoint.");
        public IReadOnlyList<Incident> Read() => throw new InvalidOperationException("Decoded a page before the checkpoint.");
    }

    [Fact]
    public void TheCheckpointTrailAvoidsScanningEarlierJournalPages()
    {
        var token = TestContext.Current.CancellationToken;
        using var session = Found(2326, Newest);
        session.Run(WorldStore.Week);
        var at = session.Clock.Published;
        var first = ValleyClock.Recent(at);
        session.Run(3);
        session.Store.Settle(null);
        var live = session.Clock.Published;
        var later = ValleyClock.Recent(live);
        var journal = Assert.IsType<PagedJournal>(live.Events);
        int count = KeyframeCodec.PagesBefore(at.IncidentCount);
        Assert.True(count > 0);
        var pages = journal.Pages.ToBuilder();
        for (int i = 0; i < count; i++) pages[i] = new UnreadablePage();
        var guarded = live with { Events = new PagedJournal(pages.ToImmutable(), journal.Tail) };
        foreach (var expected in new[] { first, later })
        {
            var past = World.Revisit(guarded, expected.Tick, token, out var seed);
            Assert.Equal(at.IncidentCount, seed?.Count);
            Assert.Equal(expected.Events, ValleyClock.Recent(past, seed, token).Events);
        }
    }

    [Fact]
    public void CancellingTheVisitStopsTheCheckpointReaderAndLeavesThePublicationAlone()
    {
        var world = new World();
        var live = world.Observe();
        using var interrupted = new CancellationTokenSource();
        live.History!.Add(new(0, (_, token) =>
        {
            Assert.Equal(interrupted.Token, token);
            interrupted.Cancel();
            return (live, null);
        }));
        Assert.Throws<OperationCanceledException>(() => World.Revisit(live, 0, interrupted.Token));
        Assert.Throws<OperationCanceledException>(() =>
            KeyframeCodec.Decode(Path.Combine(Folder, "missing.keyframe"), [], 2, interrupted.Token));
        Assert.Throws<OperationCanceledException>(() => ValleyClock.Recent(live, null, interrupted.Token));
        Assert.Equal(0, live.Tick);
        Assert.Equal(live.Events, world.Observe().Events);
    }

    [Fact]
    public void ChangingFruitNamesDoesNotChangeTheStartingState()
    {
        var world = new World(2326, rules: Newest);
        var start = world.Observe();
        using (var archive = NewArchive())
        using (var store = new WorldStore(Save, create: true) { Archive = archive, Keyframes = new(Folder) })
        {
            start.Patches[0] = start.Patches[0] with { Name = "Pears on the bank" };
            store.Initialize(start, ClockMode.Paused, legacy: false, keyed: true);
        }
        var header = JsonElement.Parse((byte[])Edit("SELECT state FROM weekly_state")!);
        Assert.False(header.GetProperty("Patches")[0].TryGetProperty("Name", out _));
        using var opened = Reopen(audit: true);
        DeepState.Same(world, opened.World);
        Assert.Equal(world.Observe().Patches[0].Name, opened.Clock.Published.Patches[0].Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OldSwedishStartingStatesAndAgeArchivesStillVerify(bool newAge)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            var world = newAge ? new World(1401, regrowth: false, RuleSet.Ages) : new World(2326, rules: Newest);
            // Original format 5 used the format 4 state writer at founding and at each new age.
            // Produce those bytes here, before any background receipt has been recorded.
            using (var store = new WorldStore(Save, create: true))
            {
                store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
                if (newAge)
                {
                    for (int i = 0; i < 425; i++)
                    {
                        world.Advance();
                        store.Save(world);
                    }
                    Assert.Null(world.BeginNewAge(1));
                    store.Save(world);
                }
            }
            Assert.Contains(world.Observe().Patches, p => p.Name.Contains('\u2212'));
            Edit("""
                PRAGMA user_version = 5;
                CREATE TABLE keyframes (hour INTEGER PRIMARY KEY, codec INTEGER NOT NULL, digest BLOB NOT NULL, seal BLOB NOT NULL) STRICT;
                """);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            using (var reopened = Reopen())
            {
                Assert.Null(reopened.Replayed);
                Assert.Equal(world.ReadJournal().Tick, reopened.Clock.Published.Tick);
                Assert.DoesNotContain(reopened.Clock.Published.Patches, p => p.Name.Contains('\u2212'));
            }
            // Damaging a state block must still fail even when the original label used a different minus sign.
            Edit(newAge
                ? "UPDATE state_parts SET state = X'00' WHERE hour = 425"
                : "UPDATE state_parts SET state = X'00' WHERE hour = -1");
            Assert.Throws<InvalidDataException>(() => Reopen(audit: true));
        }
        finally { CultureInfo.CurrentCulture = original; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAuditRebuildsAVisitWithOldWording(bool failLater)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            using (var session = Found(1407, RuleSet.Branches))
            {
                session.Run(350);
                session.Clock.Set(ClockMode.Suspended);
            }
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            if (failLater)
            {
                var path = Path.Combine(Folder, "0000000336.keyframe");
                var before = File.ReadAllBytes(path);
                Edit("UPDATE keyframes SET digest = zeroblob(32) WHERE hour = 350");
                Assert.Throws<InvalidDataException>(() => Reopen(audit: true));
                Assert.Equal(before, File.ReadAllBytes(path));
                Assert.Empty(Directory.EnumerateFiles(Folder, "*.tmp"));
                return;
            }
            var expected = DeepState.Control(1407, RuleSet.Branches, 336).Observe();
            using (var audit = Reopen(audit: true)) Check(audit);
            using var next = Reopen();
            Assert.Equal(0, next.Replayed);
            Check(next);

            void Check(Session session)
            {
                var receipt = session.Store.Receipts().Single(r => r.Hour == 336);
                var point = session.Store.Keyframes!.Point(receipt);
                // Direct read proves we did not silently replay from founding.
                var saved = Assert.IsType<Snapshot>(point.Read(session.Clock.Published));
                Assert.Equal(expected.Events, saved.Events);
                Assert.Equal(expected.Patches, saved.Patches);
                var visit = World.Revisit(session.Clock.Published, 336, TestContext.Current.CancellationToken);
                Assert.Equal(expected.Events, visit.Events);
                Assert.Equal(350, session.Clock.Published.Tick);
            }
        }
        finally { CultureInfo.CurrentCulture = original; }
    }
}
