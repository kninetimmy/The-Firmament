using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Theory]
    [InlineData(false, false, 3)]
    [InlineData(true, false, 3)]
    [InlineData(false, true, 0)]
    [InlineData(false, true, 3)]
    [InlineData(false, true, 168)]
    public void AuditedHistoryReplaysOnlyLaterHoursAndRemainsWritable(bool legacy, bool weekly, int hours)
    {
        var start = ExtendSave(legacy, weekly, hours);
        World expected;
        using (var audit = new WorldStore(FileName, create: false))
            expected = audit.Load().World;
        using (var store = new WorldStore(FileName, create: false))
        {
            var (resumed, mode) = store.LoadAfter(start);
            Assert.Equal(hours, start.Advances);
            Assert.Equal(ClockMode.Suspended, mode);
            Assert.Equal(JsonSerializer.Serialize(expected.Observe()), JsonSerializer.Serialize(resumed.Observe()));
            store.Record(ClockMode.Running);
            expected.Advance();
            resumed.Advance();
            store.Save(resumed.Observe());
        }
        using var final = new WorldStore(FileName, create: false);
        var result = final.Load();
        Assert.Equal(ClockMode.Running, result.Mode);
        Assert.Equal(JsonSerializer.Serialize(expected.Observe()), JsonSerializer.Serialize(result.World.Observe()));
    }

    [Theory]
    [InlineData("UPDATE checkpoint SET world_id = '12345678-1234-1234-1234-123456789012'")]
    [InlineData("UPDATE inputs SET mode = 0 WHERE id = 1")]
    [InlineData("UPDATE inputs SET hour = 1 WHERE id = 2")]
    [InlineData("UPDATE history SET events = X'5B7B7D5D' WHERE hour = 1")]
    [InlineData("DELETE FROM history WHERE hour = 2")]
    [InlineData("UPDATE history SET events = X'5B7B7D5D' WHERE hour = 3")]
    [InlineData("DELETE FROM history WHERE hour = 4")]
    [InlineData("UPDATE checkpoint SET event_count = event_count + 1")]
    [InlineData("UPDATE weekly_state SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Hunger', -1) AS BLOB)")]
    [InlineData("UPDATE weekly_state SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Hunger', -1) AS BLOB)", 168)]
    public void AuditedHistoryCannotHideAChangedPrefixOrDamagedTail(string sql, int hours = 3)
    {
        var start = ExtendSave(legacy: false, weekly: true, hours);
        Edit(sql);
        byte[] before = File.ReadAllBytes(FileName);
        using (var store = new WorldStore(FileName, create: false))
            Assert.Throws<InvalidDataException>(() => store.LoadAfter(start));
        Assert.Equal(before, File.ReadAllBytes(FileName));
    }

    private WorldStore.ReplayStart ExtendSave(bool legacy, bool weekly, int hours)
    {
        var original = new World();
        using (var create = new WorldStore(FileName, create: true))
        {
            create.Initialize(original.Observe(), ClockMode.Paused, legacy, weekly);
            for (int i = 0; i < 2; i++)
            {
                original.Advance();
                create.Save(original.Observe());
            }
        }
        using var store = new WorldStore(FileName, create: false);
        var (audited, _) = store.Load();
        var prefix = store.CapturePrefix(audited.Observe());
        store.Record(ClockMode.Running);
        for (int i = 0; i < hours; i++)
        {
            original.Advance();
            store.Save(original.Observe());
        }
        store.Record(ClockMode.Suspended);
        return new(audited, prefix);
    }

    [Fact]
    public void AuditedExtinctionCanFoundANewAgeAndTheNextCacheChecksItsArchive()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Paused, legacy: false, weekly: true);
            for (int i = 0; i < 368; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
        }
        WorldStore.ReplayStart start;
        using (var store = new WorldStore(FileName, create: false))
        {
            var audited = store.Load().World;
            start = new(audited, store.CapturePrefix(audited.Observe()));
            store.Record(ClockMode.Running);
            Assert.Null(world.BeginNewAge(1));
            store.Save(world.Observe());
        }
        using (var store = new WorldStore(FileName, create: false))
        {
            var resumed = store.LoadAfter(start).World;
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(resumed.Observe()));
            start = new(resumed, store.CapturePrefix(resumed.Observe()));
        }
        Edit("DELETE FROM age_checkpoints");
        using var changed = new WorldStore(FileName, create: false);
        Assert.Throws<InvalidDataException>(() => changed.LoadAfter(start));
    }
}
