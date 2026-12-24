using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Fact]
    public void CompressedSaveRequiresAFreshNameAndOneFormat()
    {
        Assert.True(Launch.Parse(["--new", "demo", "--compressed-save"]).Compressed);
        Assert.True(Launch.Parse(["--open", "old", "--upgrade-copy", "copy", "--compressed-save"]).Compressed);
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "demo", "--compressed-save"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--new", "demo", "--weekly-checkpoints", "--compressed-save"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--compressed-save", "--weekly-checkpoints", "--new", "demo"]));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void CompressedCopyRetainsIdentityAndCanAdvanceAcrossTheNextWeek(bool legacy, bool weekly)
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy, weekly);
            for (int i = 0; i < 167; i++)
            {
                world.Advance();
                store.Save(world);
            }
            store.Record(ClockMode.Paused);
        }

        var original = File.ReadAllBytes(FileName);
        var path = Path.Combine(directory.FullName, "compressed.sqlite3");
        using (var source = new WorldStore(FileName, create: false))
            source.UpgradeCopy(path, compressed: true);
        Assert.Equal(original, File.ReadAllBytes(FileName));
        Assert.Equal(4L, Scalar(path, "PRAGMA user_version"));
        Assert.Equal(Scalar(FileName, "SELECT world_id FROM checkpoint"), Scalar(path, "SELECT world_id FROM checkpoint"));
        using (var store = new WorldStore(path, create: false))
        {
            var (resumed, mode) = store.Load();
            Assert.Equal(ClockMode.Paused, mode);
            for (int i = 0; i < 2; i++)
            {
                world.Advance();
                resumed.Advance();
                store.Save(resumed);
            }
            store.Record(ClockMode.Suspended);
        }
        using var reopened = new WorldStore(path, create: false);
        var result = reopened.Load();
        Assert.Equal(ClockMode.Suspended, result.Mode);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(result.World.Observe()));
    }

    [Fact]
    public void BlockBoundariesDoNotDependOnTheSerializerWriteSize()
    {
        var data = new byte[BlockStream.BlockSize * 2 + 71];
        new Random(72486251).NextBytes(data);
        using var recovered = new MemoryStream();
        int count = 0;
        using var stream = new BlockStream((index, block) =>
        {
            Assert.Equal(count++, index);
            Assert.Equal(index < 2 ? BlockStream.BlockSize : 71, block.Length);
            var buffer = new byte[block.Length];
            JournalCompression.Unpack(JournalCompression.Pack(block.Span), buffer);
            recovered.Write(buffer);
        });
        stream.Write(data.AsSpan(0, 17));
        stream.Write(data.AsSpan(17));
        stream.Finish();
        Assert.Equal(3, count);
        Assert.True(data.AsSpan().SequenceEqual(recovered.ToArray()));
    }

    private static Snapshot WithLongTrails(Snapshot state)
    {
        // Leave more than two blocks and the encoder's queue to write.
        var trail = Enumerable.Range(0, 768).Select(i => new Cell(i, -i)).ToArray();
        var people = Enumerable.Range(0, 1024)
            .Select(id => state.People[0] with { Id = id, Trail = trail }).ToArray();
        return state with { People = people };
    }

    [Fact]
    public void LargeCompressedCheckpointKeepsTheSequentialBlockBytes()
    {
        var state = WithLongTrails(new World().Observe());
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(state, ClockMode.Running, legacy: false, compressed: true);

        var original = new JsonSerializerOptions(JsonSerializerDefaults.Strict)
        {
            IgnoreReadOnlyProperties = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OriginalActionProjection } }
        };
        var expected = JsonSerializer.SerializeToUtf8Bytes(state with { Events = [] }, original);
        Assert.True(expected.Length > 3 * BlockStream.BlockSize);
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = FileName,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT part, size, state FROM state_parts ORDER BY part";
        using var reader = command.ExecuteReader();
        for (int offset = 0; offset < expected.Length; offset += BlockStream.BlockSize)
        {
            Assert.True(reader.Read());
            int length = Math.Min(BlockStream.BlockSize, expected.Length - offset);
            Assert.Equal(offset / BlockStream.BlockSize, reader.GetInt32(0));
            Assert.Equal(length, reader.GetInt32(1));
            Assert.Equal(JournalCompression.Pack(expected.AsSpan(offset, length)), (byte[])reader[2]);
        }
        Assert.False(reader.Read());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedSecondBlockRollsBackTheEntireHour(bool manyPeople)
    {
        var world = new World();
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
            for (int i = 1; i < WorldStore.Week; i++)
            {
                world.Advance();
                store.Save(world);
            }
        }
        Edit("""
            CREATE TRIGGER stop_second BEFORE INSERT ON state_parts WHEN NEW.part = 1
            BEGIN SELECT RAISE(ABORT, 'second block refused'); END;
            """);
        using (var store = new WorldStore(FileName, create: false))
        {
            var resumed = store.Load().World;
            resumed.Advance();
            var large = resumed.Observe() with { Terrain = [new string('x', BlockStream.BlockSize)] };
            if (manyPeople) large = WithLongTrails(large);
            var error = Assert.Throws<SqliteException>(() => store.Save(large));
            Assert.Contains("second block refused", error.Message);
        }
        Assert.Equal(167L, Scalar(FileName, "SELECT max(hour) FROM history"));
        using var check = new WorldStore(FileName, create: false);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(check.Load().World.Observe()));
    }

    [Theory]
    [InlineData("DELETE FROM state_parts")]
    [InlineData("UPDATE state_parts SET size = 2147483647")]
    [InlineData("UPDATE state_parts SET part = 1")]
    [InlineData("UPDATE state_parts SET state = X'00'")]
    [InlineData("INSERT INTO state_parts SELECT hour, part+1, size, state FROM state_parts")]
    [InlineData("UPDATE history SET events = CAST(events || X'00' AS BLOB) WHERE hour = 1")]
    [InlineData("DELETE FROM history WHERE hour = 0")]
    public void CompressedSaveRejectsDamageDuringFullAndCachedRecovery(string sql)
    {
        var world = new World();
        WorldStore.ReplayStart start;
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
            world.Advance();
            store.Save(world);
            start = new(world, store.CapturePrefix(world.Observe()));
        }
        Edit(sql);
        using var check = new WorldStore(FileName, create: false);
        Assert.Throws<InvalidDataException>(() => check.LoadAfter(start));
        Assert.Throws<InvalidDataException>(() => check.Load());
    }

    [Fact]
    public void CompressedArchiveKeepsAndVerifiesThePreviousAge()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
            for (int i = 0; i < 368; i++)
            {
                world.Advance();
                store.Save(world);
            }
            Assert.Null(world.BeginNewAge(1));
            store.Save(world);
        }
        WorldStore.ReplayStart start;
        using (var store = new WorldStore(FileName, create: false))
        {
            var resumed = store.Load().World;
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(resumed.Observe()));
            start = new(resumed, store.CapturePrefix(resumed.Observe()));
        }
        Edit("DELETE FROM state_parts WHERE hour = 368");
        using var check = new WorldStore(FileName, create: false);
        Assert.Throws<InvalidDataException>(() => check.LoadAfter(start));
        Assert.Throws<InvalidDataException>(() => check.Load());
    }
}
