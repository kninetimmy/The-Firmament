using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-store-");
    private string FileName => Path.Combine(directory.FullName, "valley.sqlite3");

    public void Dispose() => directory.Delete(recursive: true);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void OlderRulesCannotRecordAMealChoice(bool campStores, bool legacy)
    {
        var world = new World(1427, rules: campStores ? RuleSet.CampStores : RuleSet.Valley);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Paused, legacy);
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
    [InlineData(RuleSet.TimberReturn, true, 175, 1422)]
    [InlineData(RuleSet.Blackberries, true, 167, 1423)]
    [InlineData(RuleSet.Farming, true, 205, 1423)]
    [InlineData(RuleSet.Husbandry, true, 62, 1407)]
    [InlineData(RuleSet.Weather, true, 311, 1422)]
    [InlineData(RuleSet.HarvestFirst, true, 222, 1421)]
    [InlineData(RuleSet.Tallies, true, 963, 1508)]
    [InlineData(RuleSet.ExpeditionParties, true, 1020, 1430)]
    [InlineData(RuleSet.Boats, true, 64, 1422)]
    [InlineData(RuleSet.Households, true, 300, 1422)]
    [InlineData(RuleSet.Livelihoods, true, 38, 1551)]
    [InlineData(RuleSet.RackStudy, true, 78, 2173)]
    [InlineData(RuleSet.Pottery, true, 102, 2326)]
    [InlineData(RuleSet.Workshops, true, 428, 2326)]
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
    [InlineData("UPDATE history SET events = CAST(json_set(CAST(events AS TEXT), '$[0].Code', 0) AS BLOB)")]
    [InlineData("UPDATE history SET events = CAST(json_set(CAST(events AS TEXT), '$[0].PersonId', 99) AS BLOB)")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Goal.Code', 0) AS BLOB)")]
    [InlineData("UPDATE inputs SET mode = 99")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].At.X', -5) AS BLOB)")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Goal.Action', 'Resting') AS BLOB)")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[1].Memory[0].PatchId', 55) AS BLOB)")]
    [InlineData("UPDATE checkpoint SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Goal.Action', 'Resting') AS BLOB)", true)]
    [InlineData("UPDATE history SET events = CAST(json_set(CAST(events AS TEXT), '$[0].Detail', 'Changed') AS BLOB)", true)]
    public void RejectedSavesArePreserved(string damage, bool legacy = false)
    {
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(new World().Observe(), ClockMode.Paused, legacy);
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

    [Fact]
    public void OnlyAnExplicitOpenCanUpgradeToANewName()
    {
        var options = Launch.Parse(["--open", "old", "--upgrade-copy", "new"]);
        Assert.Equal("new", options.UpgradeCopy);
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--new", "old", "--upgrade-copy", "new"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "old", "--upgrade-copy", "OLD"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "old", "--upgrade-copy", "../new"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "old", "--upgrade-copy", "new", "--boot"]));
    }

    [Fact]
    public void NewWorldsStoreOnlyNumericActionsAndRecoverTheOriginalAccounts()
    {
        var world = new World(1406, rules: RuleSet.Trust);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running);
            for (int i = 0; i < 320; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
        }
        var expected = world.Observe();
        Assert.Equal(2L, Scalar(FileName, "PRAGMA user_version"));
        var state = JsonElement.Parse((byte[])Scalar(FileName, "SELECT state FROM checkpoint"));
        var dara = expected.People.Single(p => p.Name == "Dara");
        var person = state.GetProperty("People")[dara.Id];
        var goal = person.GetProperty("Goal");
        Assert.Equal((int)dara.Goal.Code, goal.GetProperty("Code").GetInt32());
        Assert.False(goal.TryGetProperty("Action", out _));
        Assert.False(goal.TryGetProperty("Reason", out _));
        var encounter = person.GetProperty("Encounters")[0];
        Assert.Equal((int)dara.Encounters![0].Code, encounter.GetProperty("Code").GetInt32());
        Assert.False(encounter.TryGetProperty("Action", out _));
        var first = JsonElement.Parse((byte[])Scalar(FileName, "SELECT events FROM history WHERE hour = 0"))[0];
        Assert.Equal((int)expected.Events[0].Code, first.GetProperty("Code").GetInt32());
        Assert.False(first.TryGetProperty("Kind", out _));
        Assert.False(first.TryGetProperty("Detail", out _));
        using var reopened = new WorldStore(FileName, create: false);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(reopened.Load().World.Observe()));
    }

    [Fact]
    public void AChangeInWordingDoesNotChangeTheRecordedDecision()
    {
        var world = new World(1427, rules: RuleSet.FoodAndWater);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Paused);
            for (int i = 1; i < 18; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
            world.Advance();
            var state = world.Observe();
            var ari = state.People.Single(p => p.Name == "Ari");
            Assert.Equal(Act.Ate, ari.Goal.Code);
            state.People[ari.Id] = ari with { Goal = ari.Goal with { Action = "Had pears", Reason = "Stopped to eat." } };
            var retold = state.Events.Select(e => e.PersonId == ari.Id && e.Tick == 18 && e.Code == Act.Ate
                ? e with { Kind = "Had pears", Detail = "Stopped to eat." } : e).ToArray();
            store.Save(state with { Events = retold });
        }
        using (var reopened = new WorldStore(FileName, create: false))
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(reopened.Load().World.Observe()));

        Edit("""
            UPDATE history SET events = CAST(json_set(CAST(events AS TEXT), '$[0].Code', 1) AS BLOB)
            WHERE hour = 18
            """);
        using var altered = new WorldStore(FileName, create: false);
        Assert.Throws<InvalidDataException>(() => altered.Load());
    }

    [Fact]
    public void UpgradePreservesTheWorldClockAndPreFoundingArchiveWithoutChangingTheOriginal()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: true);
            for (int i = 0; i < 368; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
            store.Record(ClockMode.Paused);
        }
        using (var store = new WorldStore(FileName, create: false))
        {
            (world, _) = store.Load();
            Assert.Null(world.BeginNewAge(1));
            store.Save(world.Observe());
            store.Record(ClockMode.Suspended);
        }
        Assert.Equal(1L, Scalar(FileName, "PRAGMA user_version"));
        var original = File.ReadAllBytes(FileName);
        var copy = Path.Combine(directory.FullName, "upgrade.sqlite3");
        using (var source = new WorldStore(FileName, create: false))
        {
            source.UpgradeCopy(copy);
            Assert.Throws<IOException>(() => source.UpgradeCopy(copy));
        }
        Assert.Equal(original, File.ReadAllBytes(FileName));
        Assert.Equal(2L, Scalar(copy, "PRAGMA user_version"));
        foreach (string sql in new[]
        {
            "SELECT world_id FROM checkpoint",
            "SELECT group_concat(id || ':' || hour || ':' || mode ORDER BY id) FROM inputs",
            "SELECT group_concat(hour ORDER BY hour) FROM history",
            "SELECT hour || ':' || founded || ':' || event_count || ':' || input_id FROM age_checkpoints"
        })
            Assert.Equal(Scalar(FileName, sql), Scalar(copy, sql));
        using (var upgraded = new WorldStore(copy, create: false))
        {
            var (restored, mode) = upgraded.Load();
            Assert.Equal(ClockMode.Suspended, mode);
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(restored.Observe()));
        }

        Edit("UPDATE age_checkpoints SET input_id = 1");
        using var damaged = new WorldStore(FileName, create: false);
        var invalid = Path.Combine(directory.FullName, "invalid.sqlite3");
        Assert.Throws<InvalidDataException>(() => damaged.UpgradeCopy(invalid));
        Assert.False(File.Exists(invalid));
    }

    private static object Scalar(string path, string sql)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar()!;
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
