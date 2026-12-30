using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Firmament.Tests;

public class RecentJournalTests
{
    [Fact]
    public void AFullRosterKeepsEveryoneInOrderAndEachReadersMemoriesSeparate()
    {
        var world = new World();
        var state = world.Observe();
        var founder = state.People[1];
        var roster = Enumerable.Range(0, 2049).Select(id => founder with { Id = id }).ToArray();
        World.ReplayIndex.Resume(world, state with { People = roster });

        var first = world.Observe();
        var second = world.Observe();
        Assert.Equal(roster.Select(p => p.Id), first.People.Select(p => p.Id));
        foreach (var person in first.People)
            person.Memory[0] = person.Memory[0] with { Portions = 999 };

        var sight = founder.Memory[0];
        Assert.All(second.People, p => Assert.Equal(sight, p.Memory[0]));
        Assert.All(world.Observe().People, p => Assert.Equal(sight, p.Memory[0]));
    }

    [Fact]
    public void PublishingTheRosterDefersLongFoodMemoriesUntilRead()
    {
        var state = new World().Observe();
        var sight = state.People[1].Memory[0];
        state.People[1] = state.People[1] with { Memory = [.. Enumerable.Repeat(sight, 300_000)] };
        var world = new World();
        World.ReplayIndex.Resume(world, state);
        state.People[1].Memory[0] = sight with { Portions = 888 };
        var feed = new MapFeed();
        var earlier = world.Observe();
        _ = feed.Read(earlier, "a", null, 0);

        long start = GC.GetAllocatedBytesForCurrentThread();
        var current = world.Observe();
        var update = feed.Read(current, "b", "a", 0);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.True(bytes < 1024 * 1024, $"Publishing the roster allocated {bytes} bytes.");
        Assert.Empty(update.People.Edits);

        var selected = feed.Read(current, "b", "b", 1).Detail;
        Assert.Empty((selected with { Memory = [] }).Memory);
        Assert.Equal(300_000, selected.Memory.Length);
        Assert.Equal(sight, selected.Memory[0]);
        selected.Memory[0] = sight with { Portions = 999 };
        Assert.Equal(999, current.People[1].Memory[0].Portions);
        Assert.Equal(sight, earlier.People[1].Memory[0]);
        Assert.Equal(sight, world.Observe().People[1].Memory[0]);
    }

    [Fact]
    public void PublishingTheMapDoesNotCopyEveryStepAndReadersCanEditTheirOwnTrails()
    {
        var world = new World();
        var people = (Person[])typeof(World).GetField("people",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        // Stage a long trail without advancing a civilization for years.
        var steps = new Cell[500_000];
        steps[0] = new(9, 3);
        people[0] = people[0] with { Trail = steps };
        var feed = new MapFeed();
        var earlier = world.Observe();
        _ = JsonSerializer.SerializeToElement(feed.Read(earlier, "a", null, 0), MapFeed.Options);

        long start = GC.GetAllocatedBytesForCurrentThread();
        var current = world.Observe();
        var update = feed.Read(current, "b", "a", 0);
        var map = JsonSerializer.SerializeToElement(update, MapFeed.Options);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.True(allocated < 1024 * 1024, $"Publishing a step count allocated {allocated} bytes.");
        Assert.Equal(steps.Length, map.GetProperty("detail").GetProperty("trailLength").GetInt32());
        Assert.Empty(update.People.Edits);

        var trail = current.People[0].Trail!;
        Assert.Equal(steps[0], trail[0]);
        trail[0] = new(4, 7);
        Assert.Same(trail, current.People[0].Trail);
        Assert.Equal(new Cell(9, 3), earlier.People[0].Trail![0]);
        Assert.Equal(new Cell(9, 3), world.Observe().People[0].Trail![0]);
        Assert.Null((current.People[0] with { Trail = null }).Trail);
    }

    [Fact]
    public void LiveMapSendsTheExplorersStepCountWithoutTheirEntireTrail()
    {
        var view = ValleyClock.Recent(new World().Observe());
        view.People[0] = view.People[0] with { Trail = [new(9, 3), new(9, 4)] };
        var map = JsonSerializer.SerializeToElement(new { world = view }, MapJson.Options)
            .GetProperty("world").GetProperty("people");
        Assert.False(map[0].TryGetProperty("trail", out _));
        Assert.Equal(2, map[0].GetProperty("trailLength").GetInt32());
        Assert.False(map[1].TryGetProperty("trailLength", out _));
        var full = JsonSerializer.SerializeToElement(view, JsonSerializerOptions.Web).GetProperty("people");
        Assert.Equal(2, full[0].GetProperty("trail").GetArrayLength());
        Assert.False(full[0].TryGetProperty("trailLength", out _));
        Assert.True(JsonElement.DeepEquals(full[0].GetProperty("memory"), map[0].GetProperty("memory")));
    }

    [Fact]
    public void LiveTrailMatchesHistoryAcrossABirthAndSkippedHours()
    {
        var world = new World(1427, rules: RuleSet.CampFamilies);
        for (int hour = 0; hour < 580; hour++) world.Advance();
        var clock = new ValleyClock(world, null, ClockMode.Running);
        var beforeBirth = clock.Recent();
        var oldTrail = beforeBirth.Events.ToArray();
        AssertProjection(clock.Published, beforeBirth);

        clock.Advance();
        var atBirth = clock.Recent();
        var child = Assert.Single(atBirth.People, p => p.BornAt == atBirth.Tick);
        Assert.Equal(Act.Born, Assert.Single(atBirth.Events, e => e.PersonId == child.Id).Code);
        AssertProjection(clock.Published, atBirth);
        if (atBirth.Events is IList<Incident> trail)
            Assert.Throws<NotSupportedException>(() => { trail[0] = atBirth.Events[^1]; });

        for (int hour = 0; hour < 84; hour++) clock.Advance();
        AssertProjection(clock.Published, clock.Recent());
        Assert.Equal(oldTrail, beforeBirth.Events);

        var past = World.Revisit(clock.Published, beforeBirth.Tick, TestContext.Current.CancellationToken);
        var historical = ValleyClock.Recent(past);
        Assert.Equal(oldTrail, historical.Events);
        Assert.DoesNotContain(historical.People, p => p.Id == child.Id);
    }

    [Fact]
    public void ClockChangesReuseTheViewAndAQuietHourStillPublishes()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        for (int hour = 0; hour < 400; hour++) world.Advance();
        var clock = new ValleyClock(world, null, ClockMode.Paused);
        var extinct = clock.Recent();

        Assert.True(clock.TrySetPace(1));
        clock.Advance();
        Assert.Same(extinct, clock.Recent());
        clock.Set(ClockMode.Running);
        Assert.Same(extinct, clock.Recent());

        clock.Advance();
        var quiet = clock.Recent();
        Assert.Equal(extinct.Tick + 1, quiet.Tick);
        Assert.Equal(extinct.Events, quiet.Events);
        AssertProjection(clock.Published, quiet);

        clock.Set(ClockMode.Paused);
        Assert.Same(quiet, clock.Recent());
        Assert.NotNull(clock.BeginNewAge(2));
        Assert.Same(quiet, clock.Recent());
        Assert.Null(clock.BeginNewAge(1));
        var next = clock.Recent();
        var age = Assert.Single(next.NewAges!);
        Assert.Equal(quiet.Tick + 1000 * Frontier.HoursPerYear, next.Tick);
        Assert.Equal(30, next.Events.Count(e => e.PersonId >= age.FirstId && e.Code == Act.Settled));
        AssertProjection(clock.Published, next);
        Assert.Equal(extinct.Events, quiet.Events);
    }

    [Fact]
    public void FailedSaveLeavesOnlyCommittedIncidentsInTheTrail()
    {
        var directory = Directory.CreateTempSubdirectory("firmament-recent-test-");
        string path = Path.Combine(directory.FullName, "valley.sqlite3");
        try
        {
            using (var create = new WorldStore(path, create: true))
                create.Initialize(new World().Observe(), ClockMode.Running);
            using (var db = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false
            }.ToString()))
            {
                db.Open();
                using var command = db.CreateCommand();
                command.CommandText = """
                    CREATE TRIGGER fail_second_hour BEFORE INSERT ON history WHEN NEW.hour = 2
                    BEGIN SELECT RAISE(ABORT, 'checkpoint refused'); END;
                    """;
                command.ExecuteNonQuery();
            }

            using var store = new WorldStore(path, create: false);
            var (world, mode) = store.Load();
            var clock = new ValleyClock(world, store, mode);
            var before = clock.Recent();
            clock.Advance();
            var committed = clock.Published;
            clock.Advance();

            Assert.Contains("checkpoint refused", clock.Failure);
            Assert.Equal(2, world.ReadJournal().Tick);
            Assert.Same(committed, clock.Published);
            var view = clock.Recent();
            Assert.Equal(before.Tick + 1, view.Tick);
            AssertProjection(committed, view);
            clock.Advance();
            Assert.Same(view, clock.Recent());
        }
        finally
        {
            foreach (string suffix in new[] { "", "-wal", "-shm", "-journal" }) File.Delete(path + suffix);
            directory.Delete();
        }
    }

    private sealed class SlowPage(Incident entry, Action firstLookup) : IIncidentPage
    {
        private readonly Incident[] entries = [.. Enumerable.Repeat(entry, PagedJournal.PageSize)];
        private int lookups;
        public IReadOnlyList<int> People
        {
            get
            {
                if (Interlocked.Increment(ref lookups) == 1) firstLookup();
                return [entry.PersonId];
            }
        }
        public IReadOnlyList<Incident> Read() => entries;
    }

    [Fact]
    public async Task MapCanFinishWhileARecentWorldScanWaitsAndTheLateReplyKeepsItsOwnHour()
    {
        var token = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds(15);
        var scanning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var world = new World();
        var initial = world.Observe();
        var first = initial.Events.First(e => e.PersonId == 0);
        var older = initial.Events.First(e => e.PersonId != 0) with { Detail = "An incident from the archived page." };
        var page = new SlowPage(older, () =>
        {
            scanning.SetResult();
            release.Wait(token);
        });
        World.ReplayIndex.Resume(world, initial with
        {
            Events = new PagedJournal([page], [.. initial.Events, .. Enumerable.Repeat(first, 6)])
        });
        var clock = new ValleyClock(world, null, ClockMode.Running);
        var original = clock.Published;
        string tag = clock.RecentTag;
        var worldContext = new DefaultHttpContext();
        var slow = Task.Run(() => Program.ReadWorld(worldContext, clock, null, recent: true, compact: false), token);
        Snapshot current;
        IResult response;
        try
        {
            await scanning.Task.WaitAsync(timeout, token);
            var mapContext = new DefaultHttpContext();
            var map = new MapFeed();
            var mapResponse = await Task.Run(() => Program.ReadMap(mapContext, clock, map, null, null, 0, null), token)
                .WaitAsync(timeout, token);
            Assert.NotNull(Assert.IsAssignableFrom<IValueHttpResult>(mapResponse).Value);
            Assert.Equal($"{tag[..^1]}-map-0\"", mapContext.Response.Headers.ETag.ToString());
            Assert.False(slow.IsCompleted);

            lock (clock.Gate)
            {
                Assert.True(clock.TrySetPace(10));
                clock.Advance();
            }
            current = clock.Recent();
            Assert.Equal(original.Tick + 1, current.Tick);
        }
        finally
        {
            release.Set();
            response = await slow.WaitAsync(timeout, token);
        }

        Assert.Equal(tag, worldContext.Response.Headers.ETag.ToString());
        Assert.Equal("no-store", worldContext.Response.Headers.CacheControl.ToString());
        var frame = JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<IValueHttpResult>(response).Value, JsonSerializerOptions.Web);
        Assert.Equal(60, frame.GetProperty("secondsPerDay").GetInt32());
        var oldWorld = frame.GetProperty("world");
        Assert.Equal(original.Tick, oldWorld.GetProperty("tick").GetInt32());
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(ValleyClock.Recent(original).Events, JsonSerializerOptions.Web),
            oldWorld.GetProperty("events")));
        Assert.Same(current, clock.Recent());
        AssertProjection(clock.Published, current);
    }

    private static void AssertProjection(Snapshot state, Snapshot view)
    {
        var expected = state.Events.Select((incident, index) => (incident, index))
            .GroupBy(entry => entry.incident.PersonId)
            .SelectMany(group => group.TakeLast(6))
            .OrderBy(entry => entry.index)
            .Select(entry => entry.incident);
        Assert.Equal(expected, view.Events);
        Assert.Equal(ValleyClock.Recent(state).Events, view.Events);
        Assert.Equal(state, view with { Events = state.Events });
    }
}
