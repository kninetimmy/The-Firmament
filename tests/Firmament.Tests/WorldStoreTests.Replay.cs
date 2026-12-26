using System.Runtime.CompilerServices;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EditingThePublishedCheckpointCannotChangeReplayOrTheLiveWorld(bool diskReplay)
    {
        using var archive = diskReplay ? new IncidentArchive() : null;
        using var store = new WorldStore(FileName, create: true) { Archive = archive };
        var world = new World(1427, rules: RuleSet.FoodAndWater);
        store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
        Cell[]? writtenTrail = null;
        if (archive != null)
        {
            world.History!.StoreDetached = snapshot =>
            {
                var point = archive.Replay.Store(snapshot);
                writtenTrail = snapshot.People.First(p => p.Trail is { Length: > 0 }).Trail;
                return point;
            };
        }
        var clock = new ValleyClock(world, store, ClockMode.Running);
        for (int i = 0; i < 336; i++) clock.Advance();
        Assert.Null(clock.Failure);
        var published = clock.Published;
        Assert.Equal(336, published.Tick);
        if (archive != null) Assert.True(archive.Replay.DiskBytes > 0);
        var expected = JsonSerializer.Serialize(published);

        var walker = published.People.First(p => p.Trail is { Length: > 0 });
        if (diskReplay) Assert.Same(writtenTrail, walker.Trail);
        walker.Trail![0] = new(-1, -1);
        var parts = published.Camps!.First(c => c.Shelter?.Parts.Length > 0).Shelter!.Parts;
        parts[0] = parts[0] with { BuilderId = -1 };
        published.People[0] = walker;
        published.Patches[0] = published.Patches[0] with { Portions = 999 };
        Assert.Equal(expected, JsonSerializer.Serialize(world.Observe()));
        var past = World.Revisit(published, published.Tick, TestContext.Current.CancellationToken);
        Assert.Equal(expected, JsonSerializer.Serialize(past));
    }

    [Fact]
    public void ReplayRemembersTheRoofSeenBeforeLeavingHome()
    {
        var control = new World(2326, rules: RuleSet.GrowerFirst);
        for (int i = 0; i < 64; i++) control.Advance();
        var state = control.Observe();
        Assert.True(state.People[35].SawHomeRoof);
        Assert.DoesNotContain(nameof(Person.SawHomeRoof), JsonSerializer.Serialize(state.People[35]));

        using var archive = new ReplayArchive();
        var point = Assert.IsType<World.ReplayPoint>(archive.Store(state));
        var resumed = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(resumed, Assert.IsType<Snapshot>(point.Read(state)));
        for (int i = 0; i < 2; i++)
        {
            control.Advance();
            resumed.Advance();
        }
        var expected = control.Observe();
        Assert.Equal(Act.ReturningToCover, expected.People[35].Goal.Code);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(resumed.Observe()));
    }

    [Fact]
    public void LargeReplayKeepsTheSameTrailsAndSightingsAfterAStorageFailure()
    {
        var state = new World().Observe();
        var people = Enumerable.Range(0, 2048).Select(id => state.People[0] with
        {
            Id = id,
            Trail = [new(-id, id), new(int.MinValue, int.MaxValue)],
            Memory = [new(id, 0, 37), new(7, 3, id)]
        }).ToArray();
        state = state with { People = people };
        // Fail while the producer still has data to send. A short shortcut
        // would reach the space check only after serialization finished.
        var random = new Random(1427);
        var longTrail = Enumerable.Range(0, 800_000).Select(_ => new Cell(random.Next(), random.Next())).ToArray();
        var large = state with { People = [people[0] with { Trail = longTrail }, .. people[1..]] };
        using var archive = new ReplayArchive(0);
        archive.CheckSpace = _ => throw new IOException("Study drive is full.");
        Assert.Null(archive.Store(large));
        Assert.Equal(0, archive.DiskBytes);

        archive.CheckSpace = null;
        var point = Assert.IsType<World.ReplayPoint>(archive.Store(state));
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(point.Read(state)));
    }

    [Fact]
    public void NamedReplayReleasesOldSightingsAndStillShowsTheSameHour()
    {
        using var archive = new IncidentArchive();
        using var store = new WorldStore(FileName, create: true) { Archive = archive };
        var world = new World(2326, rules: RuleSet.Copper);
        store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
        var clock = new ValleyClock(world, store, ClockMode.Running);
        var (old, expected) = CrossReplayPoint(clock);
        GC.Collect();
        Assert.False(old.TryGetTarget(out _), "A replay shortcut retained an obsolete sighting.");
        var past = World.Revisit(clock.Published, 336, TestContext.Current.CancellationToken);
        Assert.Equal(expected, JsonSerializer.Serialize(past));
    }

    [Fact]
    public void DiskShortcutsSurviveReopeningAndDetectDamageWithoutChangingTheClock()
    {
        var control = new World(2326, rules: RuleSet.Copper);
        string expected;
        using var archive = new IncidentArchive { Replay = new(0) };
        using (var store = new WorldStore(FileName, create: true) { Archive = archive })
        {
            store.Initialize(control.Observe(), ClockMode.Running, legacy: false, weekly: true);
            for (int i = 0; i < 340; i++)
            {
                control.Advance();
                store.Save(control);
            }
            expected = JsonSerializer.Serialize(control.Observe());
            control.Advance();
            store.Save(control);
        }

        FileStream? shortcut = null;
        using var cold = new IncidentArchive { Replay = new(0, () => shortcut = TemporaryStorage.Open()) };
        using var reopened = new WorldStore(FileName, create: false) { Archive = cold };
        var (world, _) = reopened.Load();
        var live = world.Observe();
        Assert.NotNull(shortcut);
        Assert.Equal(0, cold.Replay.CachedBytes);
        shortcut.Position = 0;
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(expected, JsonSerializer.Serialize(World.Revisit(live, 340, token)));
        Assert.True(shortcut.Position > 0);
        shortcut.SetLength(0);
        Assert.Equal(expected, JsonSerializer.Serialize(World.Revisit(live, 340, token)));
        Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(world.Observe()));
        world.Advance();
        control.Advance();
        Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(reopened.Save(world)));
    }

    [Fact]
    public void ReplayBudgetEvictsOlderBytesAndReleasesPrunedFiles()
    {
        var files = new List<FileStream>();
        FileStream Open()
        {
            var file = TemporaryStorage.Open();
            files.Add(file);
            return file;
        }
        World Advance(IncidentArchive archive, string name)
        {
            using var store = new WorldStore(Path.Combine(directory.FullName, name), create: true) { Archive = archive };
            var world = new World(1407);
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
            for (int i = 0; i < 672; i++) world.Advance();
            return world;
        }

        long budget;
        using (var sample = new IncidentArchive { Replay = new(0, Open) })
        {
            Advance(sample, "sample.sqlite3");
            Assert.Equal(2, files.Count);
            budget = files.Max(f => f.Length);
        }
        Assert.All(files, file => Assert.False(file.CanRead));
        files.Clear();
        using var archive = new IncidentArchive { Replay = new(budget, Open) };
        var world = Advance(archive, "budget.sqlite3");
        Assert.Equal(files[1].Length, archive.Replay.CachedBytes);
        files[0].Position = 0;
        files[1].Position = 0;
        var live = world.Observe();
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(336, World.Revisit(live, 336, token).Tick);
        Assert.True(files[0].Position > 0);
        Assert.Equal(672, World.Revisit(live, 672, token).Tick);
        Assert.Equal(0, files[1].Position);

        for (int i = 2; i < 128; i++)
        {
            for (int j = 0; j < 336; j++)
            {
                world.Advance();
                archive.Trim(world);
            }
            Assert.InRange(archive.Replay.CachedBytes, 0, budget);
        }
        Assert.Equal(128, files.Count);
        Assert.False(files[0].CanRead);
        Assert.True(files[1].CanRead);
        Assert.Equal(336, World.Revisit(live, 336, token).Tick);
    }

    [Fact]
    public void UnwritableShortcutDoesNotStopSaving()
    {
        using var archive = new IncidentArchive { Replay = new(0, () => throw new IOException("No free space.")) };
        using var store = new WorldStore(FileName, create: true) { Archive = archive };
        var world = new World(1407);
        store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
        var clock = new ValleyClock(world, store, ClockMode.Running);
        for (int i = 0; i < 337; i++) clock.Advance();
        Assert.Null(clock.Failure);
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(337, World.Revisit(clock.Published, 337, token).Tick);
        Assert.Equal(JsonSerializer.Serialize(clock.Published), JsonSerializer.Serialize(store.Load().World.Observe()));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference<Sighting>, string) CrossReplayPoint(ValleyClock clock)
    {
        for (int i = 0; i < 336; i++) clock.Advance();
        var saved = clock.Published;
        clock.Advance();
        Assert.Null(clock.Failure);
        var live = clock.Published.People.SelectMany(p => p.Memory).ToHashSet(ReferenceEqualityComparer.Instance);
        var old = saved.People.SelectMany(p => p.Memory).First(s => !live.Contains(s));
        return (new(old), JsonSerializer.Serialize(saved));
    }
}
