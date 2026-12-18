using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Firmament.Tests;

public class WorldStoreTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-store-");
    private string FileName => Path.Combine(directory.FullName, "valley.sqlite3");

    public void Dispose() => directory.Delete(recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OlderRulesCannotRecordAMealChoice(bool campStores)
    {
        var world = new World(1427, rules: campStores ? RuleSet.CampStores : RuleSet.Valley);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Paused);
            for (int i = 0; i < 18; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
        }
        using (var clean = new WorldStore(FileName, create: false)) clean.Load();

        Edit("""
            UPDATE history SET events = CAST(json_set(CAST(events AS TEXT), '$[0].MealChoice',
                json_object('Hunger',43,'Thirst',48,'Portions',5,'WaterSteps',7,
                            'ReturnSteps',5,'WalkCost',14,'StopCost',2)) AS BLOB)
            WHERE hour = 18
            """);
        var before = File.ReadAllBytes(FileName);
        using (var reopened = new WorldStore(FileName, create: false))
            Assert.Throws<InvalidDataException>(() => reopened.Load());
        Assert.Equal(before, File.ReadAllBytes(FileName));
    }

    [Fact]
    public void AHarvestOutsideTheValeSurvivesReopeningAndAgesWithoutAViewer()
    {
        var control = new World(rules: RuleSet.Camps);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(control.Observe(), ClockMode.Running);
            for (int hour = 1; hour <= 199; hour++)
            {
                control.Advance();
                store.Save(control.Observe());
            }
        }

        using var reopened = new WorldStore(FileName, create: false);
        var (resumed, _) = reopened.Load();
        var wild = Assert.Single(resumed.Observe().Patches, p => p.Site == new Cell(29, 8));
        Assert.Equal(1, wild.Portions);
        for (int hour = 200; hour <= 260; hour++)
        {
            control.Advance();
            resumed.Advance();
        }
        Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(resumed.Observe()));
    }

    [Theory]
    [InlineData(RuleSet.Valley, true, 27)]
    [InlineData(RuleSet.Valley, false, 44)]
    [InlineData(RuleSet.FirstWeek, true, 3)]
    [InlineData(RuleSet.FirstWeek, false, 46)]
    [InlineData(RuleSet.Seasonal, true, 625, 1407)]
    public void ReopenReachesTheSameFutureIncludingEveryIncident(RuleSet rules, bool regrowth, int interruption,
        int seed = 1408)
    {
        var control = new World(seed, regrowth, rules);
        var original = new World(seed, regrowth, rules);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(original.Observe(), ClockMode.Running);
            var clock = new ValleyClock(original, store, ClockMode.Running);
            for (int i = 0; i < interruption; i++)
            {
                control.Advance();
                clock.Advance();
            }
            clock.Set(ClockMode.Paused);
            clock.Advance();
            Assert.Null(clock.Failure);
        }

        using (var store = new WorldStore(FileName, create: false))
        {
            var (resumed, mode) = store.Load();
            Assert.Equal(ClockMode.Paused, mode);
            Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(resumed.Observe()));
            var clock = new ValleyClock(resumed, store, mode);
            clock.Set(ClockMode.Running);
            for (int i = 0; i < 60; i++)
            {
                control.Advance();
                clock.Advance();
            }
            clock.Set(ClockMode.Suspended);
            Assert.Null(clock.Failure);
            var view = clock.Recent();
            foreach (var p in view.People)
            {
                var trail = clock.Published.Events.Where(e => e.PersonId == p.Id).TakeLast(6);
                Assert.Equal(trail, view.Events.Where(e => e.PersonId == p.Id));
            }
        }

        using var reopened = new WorldStore(FileName, create: false);
        var (final, state) = reopened.Load();
        Assert.Equal(ClockMode.Suspended, state);
        Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(final.Observe()));
    }

    [Fact]
    public void ASecondWriterCannotOpenOrReplaceTheWorld()
    {
        using var store = new WorldStore(FileName, create: true);
        store.Initialize(new World().Observe(), ClockMode.Running);
        Assert.Throws<IOException>(() => new WorldStore(FileName, create: true));
        var busy = Assert.Throws<SqliteException>(() => new WorldStore(FileName, create: false));
        Assert.Equal(5, busy.SqliteErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstWriteUsesTheLogAndCleanShutdownLeavesACopyableWorld(bool legacy)
    {
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(new World().Observe(), ClockMode.Paused);
        if (legacy) Edit("PRAGMA journal_mode = DELETE");

        var before = File.ReadAllBytes(FileName);
        using (var read = new WorldStore(FileName, create: false)) read.Load();
        Assert.Equal(before, File.ReadAllBytes(FileName));

        Snapshot committed;
        using (var store = new WorldStore(FileName, create: false))
        {
            var (world, _) = store.Load();
            world.Advance();
            committed = world.Observe();
            store.Save(committed);
            Assert.True(File.Exists(FileName + "-wal"));
            var busy = Assert.Throws<SqliteException>(() => new WorldStore(FileName, create: false));
            Assert.Equal(5, busy.SqliteErrorCode);
        }

        Assert.False(File.Exists(FileName + "-wal"));
        var copy = Path.Combine(directory.FullName, "backup.sqlite3");
        File.Copy(FileName, copy);
        using var backup = new WorldStore(copy, create: false);
        var (restored, mode) = backup.Load();
        Assert.Equal(ClockMode.Paused, mode);
        Assert.Equal(JsonSerializer.Serialize(committed), JsonSerializer.Serialize(restored.Observe()));
    }

    [Fact]
    public void AFailedWriteRollsBackHistoryAndStopsBeforePublishingTheTick()
    {
        var world = new World();
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(world.Observe(), ClockMode.Running);
        Edit("""
            CREATE TRIGGER fail_checkpoint BEFORE UPDATE ON checkpoint
            BEGIN SELECT RAISE(ABORT, 'checkpoint refused'); END;
            """);
        using (var store = new WorldStore(FileName, create: false))
        {
            var (loaded, mode) = store.Load();
            var clock = new ValleyClock(loaded, store, mode);
            var committed = clock.Published.Events.ToArray();
            clock.Advance();
            Assert.Equal(committed, clock.Published.Events);
            Assert.Contains("checkpoint refused", clock.Failure);
            clock.Advance();
            Assert.Equal(0, clock.Published.Tick);
        }
        using var recovered = new WorldStore(FileName, create: false);
        Assert.Equal(0, recovered.Load().World.Observe().Tick);
    }

    [Theory]
    [InlineData("PRAGMA user_version = 999")]
    [InlineData("PRAGMA journal_mode = DELETE; PRAGMA user_version = 999")]
    [InlineData("DELETE FROM inputs")]
    [InlineData("DELETE FROM history")]
    [InlineData("UPDATE inputs SET mode = 99")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].At.X', -5) AS BLOB)")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Goal.Action', 'Resting') AS BLOB)")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[1].Memory[0].PatchId', 55) AS BLOB)")]
    public void RejectedSavesArePreserved(string damage)
    {
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(new World().Observe(), ClockMode.Paused);
        Edit(damage);
        var before = File.ReadAllBytes(FileName);
        using (var store = new WorldStore(FileName, create: false))
            Assert.Throws<InvalidDataException>(() => store.Load());
        Assert.Equal(before, File.ReadAllBytes(FileName));
    }

    [Fact]
    public void FoundingRollsBackAsOneUnitAndRetainsARecoverableCheckpoint()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running);
            var clock = new ValleyClock(world, store, ClockMode.Running);
            while (clock.Published.Tick < 368 && clock.Failure == null) clock.Advance();
            Assert.Null(clock.Failure);
            clock.Set(ClockMode.Paused);
        }
        var before = world.Observe();
        Edit("""
            CREATE TRIGGER fail_age BEFORE UPDATE ON checkpoint
            BEGIN SELECT RAISE(ABORT, 'founding refused'); END;
            """);
        using (var store = new WorldStore(FileName, create: false))
        {
            var (loaded, mode) = store.Load();
            var clock = new ValleyClock(loaded, store, mode);
            Assert.Contains("founding refused", clock.BeginNewAge(1));
            Assert.Equal(before.Tick, clock.Published.Tick);
            Assert.Empty(clock.Published.NewAges!);
        }
        Edit("DROP TRIGGER fail_age");
        Snapshot committed;
        using (var store = new WorldStore(FileName, create: false))
        {
            var (loaded, mode) = store.Load();
            var clock = new ValleyClock(loaded, store, mode);
            Assert.Equal(before.Tick, clock.Published.Tick);
            Assert.Null(clock.BeginNewAge(1));
            clock.Set(ClockMode.Running);
            clock.Advance();
            Assert.Null(clock.Failure);
            committed = clock.Published;
            Assert.Single(committed.NewAges!);
        }
        using (var store = new WorldStore(FileName, create: false))
        {
            var (loaded, mode) = store.Load();
            var clock = new ValleyClock(loaded, store, mode);
            Assert.NotNull(clock.BeginNewAge(1));
            Assert.Equal(JsonSerializer.Serialize(committed), JsonSerializer.Serialize(clock.Published));
        }

        // Exercise recovery on this disposable database, including the clock cursor.
        Edit("""
            UPDATE checkpoint SET (state, event_count, input_id) =
                (SELECT state, event_count, input_id FROM age_checkpoints);
            DELETE FROM inputs WHERE id > (SELECT input_id FROM checkpoint);
            DELETE FROM history WHERE hour > (SELECT hour FROM age_checkpoints);
            DELETE FROM age_checkpoints;
            """);
        using var recovered = new WorldStore(FileName, create: false);
        var (original, paused) = recovered.Load();
        Assert.Equal(ClockMode.Paused, paused);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(original.Observe()));
    }

    private void Edit(string sql)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = FileName,
            Pooling = false
        }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
