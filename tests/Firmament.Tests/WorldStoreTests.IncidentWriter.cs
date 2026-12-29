using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void HourlyJournalKeepsEveryIncidentFieldInItsOriginalOrder(int version)
    {
        var site = new Cell(int.MinValue, int.MaxValue);
        var pole = new CampPole(1, site, 3);
        var food = new CampPortion(2, new(3, 4));
        var full = new Incident(0, 1, Act.SmeltedCopper, "Worked the copper.", int.MinValue)
        {
            Exchange = new(1, 2, site, new(3, 4), food.Food, pole),
            DryingJob = new(1, food, food, null, null),
            Pot = new(1, site, 2),
            MealChoice = new(1, 2, 3, 4, 5, 6, 7),
            MealPartnerId = 0,
            CampSite = site,
            Tree = new(-1, -2),
            RiverStep = new(3, 4),
            FireId = int.MaxValue,
            TwinSeed = new(1, 2, 3, 4),
            Crop = new(site, 1, 2, 3, 4, 5, 6),
            Blade = new(new(1, 2), new(3, 4), 5),
            Diversion = new(new(site, new(3, 4), 1, new(2, 3)), 4, 5, 6, null, null),
            Smelt = new(1, 2, new(1, new(site, 2), 3, site), pole, null, null, null, true)
        };
        // A new optional fact must also be exercised against the original serializer.
        Assert.All(typeof(Incident).GetProperties(), property => Assert.NotNull(property.GetValue(full)));
        var start = new World().Observe() with { Events = [new(0, 0, Act.Saw, "Saw fruit."), full] };
        using var archive = new IncidentArchive();
        using (var store = new WorldStore(FileName, create: true)
        {
            Archive = archive,
            Keyframes = version == 5 ? new(Path.Combine(directory.FullName, "frames")) : null
        })
        {
            store.Initialize(start, ClockMode.Running, legacy: version == 1, weekly: version == 3,
                compressed: version == 4, keyed: version == 5);
            store.Save(start with { Tick = 1 });
        }

        var original = new JsonSerializerOptions(JsonSerializerDefaults.Strict) { IgnoreReadOnlyProperties = true };
        if (version != 1)
            original.TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OriginalActionProjection } };
        var expected = JsonSerializer.SerializeToUtf8Bytes(start.Events, original);
        Assert.Equal(version < 4 ? expected : JournalCompression.Pack(expected),
            (byte[])Scalar(FileName, "SELECT events FROM history WHERE hour = 0"));
        Assert.Equal(version < 4 ? "[]"u8.ToArray() : JournalCompression.Pack("[]"u8),
            (byte[])Scalar(FileName, "SELECT events FROM history WHERE hour = 1"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultiBlockJournalCommitsTheOriginalBytesOrNone(bool failSecondBlock)
    {
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(new World().Observe(), ClockMode.Running, legacy: false, compressed: true);
        if (failSecondBlock)
            Edit("""
                CREATE TRIGGER stop_second BEFORE INSERT ON history WHEN NEW.part = 1
                BEGIN SELECT RAISE(ABORT, 'journal block refused'); END;
                """);

        var entries = Enumerable.Repeat(new Incident(1, 0, Act.Saw, "Saw fruit.") { CampSite = new(-1, 1) }, 65_536).ToArray();
        using (var store = new WorldStore(FileName, create: false))
        {
            var start = store.Load().World.Observe();
            var next = start with { Tick = 1, Events = [.. start.Events, .. entries] };
            if (failSecondBlock)
                Assert.Contains("journal block refused", Assert.Throws<SqliteException>(() => store.Save(next)).Message);
            else store.Save(next);
        }
        if (failSecondBlock)
        {
            Assert.Equal(0L, Scalar(FileName, "SELECT count(*) FROM history WHERE hour = 1"));
            using var reopened = new WorldStore(FileName, create: false);
            Assert.Equal(0, reopened.Load().World.Observe().Tick);
            return;
        }

        var original = new JsonSerializerOptions(JsonSerializerDefaults.Strict)
        {
            IgnoreReadOnlyProperties = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OriginalActionProjection } }
        };
        var expected = JsonSerializer.SerializeToUtf8Bytes(entries, original);
        Assert.Equal(2L, Scalar(FileName, "SELECT count(*) FROM history WHERE hour = 1"));
        Assert.Equal(JournalCompression.Pack(expected.AsSpan(0, BlockStream.BlockSize)),
            (byte[])Scalar(FileName, "SELECT events FROM history WHERE hour = 1 AND part = 0"));
        Assert.Equal(JournalCompression.Pack(expected.AsSpan(BlockStream.BlockSize)),
            (byte[])Scalar(FileName, "SELECT events FROM history WHERE hour = 1 AND part = 1"));
    }
}
