using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    private sealed class PageFile(string path) : FileStream(path, FileMode.CreateNew)
    {
        internal int Reads { get; private set; }

        public override int Read(Span<byte> buffer)
        {
            Reads++;
            return base.Read(buffer);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void OnlyASkippedPollWithoutACurrentRingReadsBackAMultiPageHour(bool skipPoll, bool currentRing)
    {
        var world = new World();
        var start = world.Observe();
        // Leave some people's last six in the archived part of the hour.
        var sightings = Enumerable.Range(0, 3 * PagedJournal.PageSize)
            .Select(i => new Incident(1, 2 * (i / PagedJournal.PageSize) + i % 2, Act.Saw, $"Saw patch {i}.", i));
        var staged = start with { Events = [.. start.Events, .. sightings] };
        var control = new World();
        World.ReplayIndex.Resume(control, staged);
        using var pages = new PageFile(Path.Combine(directory.FullName, "pages"));
        using var archive = new IncidentArchive { Open = () => pages };
        using (var store = new WorldStore(FileName, create: true)
        {
            Archive = archive,
            Keyframes = new(Path.Combine(directory.FullName, "frames"))
        })
        {
            store.Initialize(start, ClockMode.Running, legacy: false, keyed: true);
            // Use the counted page file instead of the log between checkpoints.
            archive.CloseLog();
            var clock = new ValleyClock(world, store, ClockMode.Running);
            _ = clock.Recent();
            World.ReplayIndex.Resume(world, staged);
            clock.Advance();
            control.Advance();
            Assert.Null(clock.Failure);
            Assert.Equal(2, Assert.IsType<PagedJournal>(clock.Published.Events).Pages.Count);
            var atHour = control.Observe();
            ValleyClock.RecentRead oldRead;
            lock (clock.Gate) oldRead = clock.CaptureRecent();
            Assert.NotNull(oldRead.Batch);
            Assert.Null(oldRead.Ring);
            if (skipPoll)
            {
                clock.Advance();
                control.Advance();
                Assert.Null(clock.Failure);
            }
            // Snapshot-only writes can leave this cursor behind the committed hour.
            // Force that condition without changing how the fixture wrote its batches.
            if (!currentRing) store.SeedRecent(start.IncidentCount, start.Events);
            Assert.Equal(0, pages.Reads);
            var view = clock.Recent();
            int reads = pages.Reads;
            if (skipPoll && !currentRing) Assert.True(reads > 0);
            else Assert.Equal(0, reads);
            Assert.Same(view, clock.Recent());
            Assert.Equal(reads, pages.Reads);
            Assert.Equal(ValleyClock.Recent(control.Observe()).Events, view.Events);

            // Complete a detached read after the ring has changed. It must neither
            // touch the archive nor start including the next hour's incidents.
            Assert.Equal(ValleyClock.Recent(atHour).Events, clock.ReadRecent(oldRead).Events);
            Assert.Same(view, clock.Recent());
            Assert.Equal(reads, pages.Reads);
            if (currentRing)
            {
                var cold = new ValleyClock(world, store, ClockMode.Running);
                Assert.Equal(view.Events, cold.Recent().Events);
                Assert.Equal(0, pages.Reads);
                TestContext.Current.TestOutputHelper?.WriteLine($"Cold projection with current ring: {pages.Reads} reads.");
            }
            TestContext.Current.TestOutputHelper?.WriteLine($"Current ring: {currentRing}, skipped: {skipPoll}, projection reads: {reads}, repeat reads: 0.");
            Assert.Equal(control.ReadJournal().Events, clock.Published.Events);
        }

        var original = new JsonSerializerOptions(JsonSerializerDefaults.Strict)
        {
            IgnoreReadOnlyProperties = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OriginalActionProjection } }
        };
        var hour = control.Observe().IncidentsFrom(start.IncidentCount).TakeWhile(e => e.Tick == 1);
        var expected = JsonSerializer.SerializeToUtf8Bytes(hour, original);
        Assert.Equal(1L, Scalar(FileName, "SELECT count(*) FROM history WHERE hour = 1"));
        Assert.Equal(JournalCompression.Pack(expected), (byte[])Scalar(FileName, "SELECT events FROM history WHERE hour = 1"));
    }

    [Fact]
    public void AWorldSaveAfterASnapshotCatchesUpTheTrailWithoutRepeatingHistory()
    {
        var world = new World();
        string folder = Path.Combine(directory.FullName, "frames");
        using (var archive = new IncidentArchive())
        using (var store = new WorldStore(FileName, create: true) { Archive = archive, Keyframes = new(folder) })
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, keyed: true);
            world.Advance();
            store.Save(world.Observe());
            world.Advance();
            store.Save(world);
            store.Settle(world);
            Assert.Single(store.Receipts());
        }

        using var pages = new IncidentArchive();
        using var check = new WorldStore(FileName, create: false) { Archive = pages, Keyframes = new(folder) };
        Assert.Equal(world.ReadJournal().Events, check.Load().World.ReadJournal().Events);
    }

    [Fact]
    public void OldIncidentsCanLeaveMemoryWithoutChangingPublishedHoursOrRecovery()
    {
        var control = new World(68320491, rules: RuleSet.Workshops);
        using (var archive = new IncidentArchive())
        using (var store = new WorldStore(FileName, create: true) { Archive = archive })
        {
            var world = new World(68320491, rules: RuleSet.Workshops);
            var oldest = StartJournal(store, world);
            var clock = new ValleyClock(world, store, ClockMode.Running);
            void AdvanceTo(int target)
            {
                for (int i = clock.Published.Tick; i < target; i++)
                {
                    control.Advance();
                    clock.Advance();
                    Assert.Null(clock.Failure);
                }
            }
            AdvanceTo(340);
            GC.Collect();
            Assert.False(oldest.TryGetTarget(out _), "An old incident is still pinned by the live world.");
            var earlier = clock.Published;
            var expected = control.Observe();
            using var reader = earlier.Events.GetEnumerator();
            Assert.True(reader.MoveNext());
            AdvanceTo(420);
            int index = 0;
            do Assert.Equal(expected.Events[index++], reader.Current);
            while (reader.MoveNext());
            Assert.Equal(expected.Events.Count, index);
            Assert.Equal(expected.Events, earlier.Events);
            Assert.Equal(ValleyClock.Recent(control.Observe()).Events, clock.Recent().Events);
            var past = World.Revisit(clock.Published, 340, TestContext.Current.CancellationToken);
            Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(past));
            var altered = clock.Published.Events.ToArray();
            altered[0] = altered[0] with { Detail = "Contradictory observation." };
            var changed = clock.Published with { Events = altered };
            Assert.Throws<InvalidDataException>(() => World.Revisit(changed, 340, TestContext.Current.CancellationToken));
        }

        using var log = new StringWriter();
        foreach (bool cached in new[] { false, true })
        {
            using var archive = new IncidentArchive();
            using var store = new WorldStore(FileName, create: false) { Archive = archive };
            var result = new RecoveryCache(CacheDirectory).Open(store, log);
            Assert.Equal(cached, result.Replayed.HasValue);
            var clock = new ValleyClock(result.World, store, result.Mode);
            Assert.Equal(ValleyClock.Recent(control.Observe()).Events, clock.Recent().Events);
            Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(clock.Published));
            var token = TestContext.Current.CancellationToken;
            Assert.Equal(World.Revisit(control.Observe(), 167, token).Events,
                World.Revisit(clock.Published, 167, token).Events);
            for (int i = 0; i < 48; i++)
            {
                control.Advance();
                clock.Advance();
            }
            Assert.Null(clock.Failure);
            Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(clock.Published));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Incident> StartJournal(WorldStore store, World world)
    {
        var initial = world.Observe();
        store.Initialize(initial, ClockMode.Running, legacy: false, weekly: true);
        return new(initial.Events[0]);
    }
}
