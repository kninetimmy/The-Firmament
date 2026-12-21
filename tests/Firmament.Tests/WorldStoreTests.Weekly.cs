using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Fact]
    public void StoredCropSurvivesAWeeklyCheckpointAndKeepsItsOriginalExpiry()
    {
        var world = new World(2339, rules: RuleSet.CropStorage);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Paused, legacy: false, weekly: true);
            for (int h = 1; h <= 169; h++)
            {
                world.Advance();
                store.Save(world);
            }
        }
        using var reopened = new WorldStore(FileName, create: false);
        var resumed = reopened.Load().World;
        var picked = World.Revisit(resumed.Observe(), 152, TestContext.Current.CancellationToken);
        Assert.Contains(picked.Camps!.SelectMany(c => c.Reserve ?? []),
            s => s.Food is { Crop: { StoredAt: 152, RipeAt: 138 }, SpoilsAt: 186 });
        for (int h = 170; h <= 186; h++)
        {
            world.Advance();
            resumed.Advance();
        }
        Assert.Equal(world.Observe().Events, resumed.Observe().Events);
        Assert.Single(resumed.Observe().Events, e => e is { Code: Act.CampLoss, Tick: 186, Crop.StoredAt: 152 });
    }

    [Fact]
    public void AWaitingRowSurvivesAWeeklyCheckpointUntilTheGrowerKeepsSeed()
    {
        var site = new Cell(30468, -3430);
        var world = new World(2473, rules: RuleSet.GrowerFirst);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Paused, legacy: false, weekly: true);
            for (int h = 1; h <= 170; h++)
            {
                world.Advance();
                store.Save(world);
            }
        }
        using var reopened = new WorldStore(FileName, create: false);
        var resumed = reopened.Load().World;
        Assert.Equal(3, resumed.Observe().Camps!.Single(c => c.Site == site).Field!.Portions);
        for (int h = 171; h <= 207; h++)
        {
            world.Advance();
            resumed.Advance();
        }
        var state = resumed.Observe();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(state));
        Assert.Single(state.Events, e => e is { Tick: 172, Code: Act.KeptSeed } && e.CampSite == site);
        Assert.Equal(172, state.Camps!.Single(c => c.Site == site).Field!.TwinSeed!.KeptAt);
    }

    [Fact]
    public void WeeklyReplayKeepsTheReassignedPlotAndItsEarlierHistory()
    {
        var world = new World(2573, rules: RuleSet.VacantPlots);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
            for (int h = 1; h <= 983; h++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
        }
        using var reopened = new WorldStore(FileName, create: false);
        var (resumed, _) = reopened.Load();
        var state = resumed.Observe();
        var child = Assert.Single(state.People, p => p.ParentId == 133 && p.BornAt == 983);
        Assert.Equal(state.People[130].Home, child.Home);
        Assert.Equal(4, state.Shelters![child.Id].Branches);
        Assert.Equal(0, state.Shelters[130].Branches);
        var past = World.Revisit(state, 982, TestContext.Current.CancellationToken);
        Assert.Equal(4, past.Shelters![130].Branches);
        Assert.DoesNotContain(past.People, p => p.Id == child.Id);
        world.Advance();
        resumed.Advance();
        Assert.Equal(world.Observe().Events, resumed.Observe().Events);
    }

    [Fact]
    public void WeeklyCheckpointsRequireANewName()
    {
        Assert.True(Launch.Parse(["--new", "demo", "--weekly-checkpoints"]).Weekly);
        Assert.True(Launch.Parse(["--open", "old", "--upgrade-copy", "new", "--weekly-checkpoints"]).Weekly);
        Assert.False(Launch.Parse(["--new", "demo"]).Weekly);
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--weekly-checkpoints"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "old", "--weekly-checkpoints"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "old", "--upgrade-copy", "OLD", "--weekly-checkpoints"]));
    }

    [Fact]
    public void WeeklyCheckpointRecoversEveryHourAndClockChangeAcrossTheBoundary()
    {
        var world = new World(2326, rules: RuleSet.Pottery);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
            for (int i = 0; i < 167; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
            store.Record(ClockMode.Paused);
        }
        Assert.Equal(3L, Scalar(FileName, "PRAGMA user_version"));
        Assert.Equal(0L, SnapshotHour());
        using (var store = new WorldStore(FileName, create: false))
        {
            var (resumed, mode) = store.Load();
            Assert.Equal(ClockMode.Paused, mode);
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(resumed.Observe()));
            store.Record(ClockMode.Running);
            for (int i = 0; i < 4; i++)
            {
                world.Advance();
                resumed.Advance();
                store.Save(resumed.Observe());
            }
            store.Record(ClockMode.Suspended);
        }
        Assert.Equal(168L, SnapshotHour());
        Assert.Equal(171L, Scalar(FileName, "SELECT hour FROM checkpoint"));
        using var reopened = new WorldStore(FileName, create: false);
        var result = reopened.Load();
        Assert.Equal(ClockMode.Suspended, result.Mode);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(result.World.Observe()));
    }

    [Theory]
    [InlineData("DELETE FROM history WHERE hour = 2")]
    [InlineData("UPDATE history SET events = X'5B5D' WHERE hour = 1")]
    [InlineData("UPDATE checkpoint SET hour = 1")]
    [InlineData("UPDATE checkpoint SET event_count = event_count + 1")]
    [InlineData("UPDATE weekly_state SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Hunger', 91) AS BLOB)")]
    public void RejectDamagedWeeklyCheckpointOrTail(string sql)
    {
        var world = new World();
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
            for (int i = 0; i < 2; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
        }
        Edit(sql);
        using var check = new WorldStore(FileName, create: false);
        Assert.Throws<InvalidDataException>(() => check.Load());
    }

    [Fact]
    public void RefusedWeeklyCheckpointRollsBackItsHourAndEvents()
    {
        var world = new World();
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
            for (int hour = 1; hour < WorldStore.Week; hour++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
        }
        Edit("""
            CREATE TRIGGER fail_week BEFORE UPDATE ON weekly_state
            BEGIN SELECT RAISE(ABORT, 'week refused'); END;
            """);
        using (var store = new WorldStore(FileName, create: false))
        {
            var (resumed, mode) = store.Load();
            var clock = new ValleyClock(resumed, store, mode);
            clock.Advance();
            Assert.Contains("week refused", clock.Failure);
            Assert.Equal(WorldStore.Week - 1, clock.Published.Tick);
        }
        Assert.Equal(0L, SnapshotHour());
        using var check = new WorldStore(FileName, create: false);
        Assert.Equal(world.Observe().Events, check.Load().World.Observe().Events);
    }

    [Fact]
    public void FailedWeeklyWriteLeavesBothJournalAndClockAtTheLastPublishedHour()
    {
        var world = new World();
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
        Edit("""
            CREATE TRIGGER fail_tail BEFORE UPDATE ON checkpoint
            BEGIN SELECT RAISE(ABORT, 'tail refused'); END;
            """);
        using (var store = new WorldStore(FileName, create: false))
        {
            var (resumed, mode) = store.Load();
            var clock = new ValleyClock(resumed, store, mode);
            clock.Advance();
            Assert.Contains("tail refused", clock.Failure);
            Assert.Equal(0, clock.Published.Tick);
        }
        Assert.Equal(1L, Scalar(FileName, "SELECT count(*) FROM history"));
        using var check = new WorldStore(FileName, create: false);
        Assert.Equal(0, check.Load().World.Observe().Tick);
    }

    [Fact]
    public void WeeklyCopyPreservesIdentityAndArchivesTheLastExtinctHourBeforeFounding()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running);
            for (int i = 0; i < 367; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
        }
        var original = File.ReadAllBytes(FileName);
        var path = Path.Combine(directory.FullName, "weekly.sqlite3");
        using (var source = new WorldStore(FileName, create: false))
            source.UpgradeCopy(path, weekly: true);
        Assert.Equal(original, File.ReadAllBytes(FileName));
        Assert.Equal(Scalar(FileName, "SELECT world_id FROM checkpoint"), Scalar(path, "SELECT world_id FROM checkpoint"));
        Assert.Equal(3L, Scalar(path, "PRAGMA user_version"));
        using (var store = new WorldStore(path, create: false))
        {
            (world, _) = store.Load();
            world.Advance();
            store.Save(world.Observe());
            store.Record(ClockMode.Paused);
        }
        using (var store = new WorldStore(path, create: false))
        {
            (world, _) = store.Load();
            Assert.Null(world.BeginNewAge(1));
            store.Save(world.Observe());
        }
        Assert.Equal(368L, Scalar(path, "SELECT hour FROM age_checkpoints"));
        using var check = new WorldStore(path, create: false);
        var result = check.Load();
        Assert.Equal(ClockMode.Paused, result.Mode);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(result.World.Observe()));
        Edit("DELETE FROM history WHERE hour = 1");
        var bad = Path.Combine(directory.FullName, "bad.sqlite3");
        using var corrupt = new WorldStore(FileName, create: false);
        Assert.Throws<InvalidDataException>(() => corrupt.UpgradeCopy(bad, weekly: true));
        Assert.False(File.Exists(bad));
    }

    private object SnapshotHour() =>
        Scalar(FileName, "SELECT json_extract(CAST(state AS TEXT), '$.Tick') FROM weekly_state");
}
