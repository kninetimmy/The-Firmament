using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    private sealed class ManualTime : TimeProvider
    {
        public long Seconds { get; set; }
        public override long GetTimestamp() => Seconds * TimestampFrequency;
    }

    [Fact]
    public void LongReplayReportsOnlyTheLastCheckedHourAtIntervals()
    {
        var time = new ManualTime();
        using var output = new StringWriter();
        var progress = new RecoveryProgress(output, time);
        progress.Replay(168, 170);
        time.Seconds = 4;
        progress.Checked(42);
        time.Seconds = 5;
        progress.Checked(53);
        progress.Checked(54);
        var lines = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Contains("checkpoint 168 (2 hours behind)", lines[0]);
        Assert.Contains("00:00:05", lines[1]);
        Assert.Contains("verified hour 53/170", lines[1]);
    }

    [Fact]
    public void ProgressFollowsTheWeeklyCheckpointAndLeavesTheNextDecisionUnchanged()
    {
        var original = new World();
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(original.Observe(), ClockMode.Paused, legacy: false, weekly: true);
            for (int i = 0; i < 170; i++)
            {
                original.Advance();
                store.Save(original.Observe());
            }
        }

        using var output = new StringWriter();
        using var reopened = new WorldStore(FileName, create: false);
        var (restored, mode) = reopened.Load(new RecoveryProgress(output, new ManualTime()));
        Assert.Equal(ClockMode.Paused, mode);
        Assert.Contains("Replaying hours after checkpoint; verified hour 168/170", output.ToString());
        Assert.Contains("Recovery complete; verified hour 170/170", output.ToString());
        Assert.Contains("matching incident batches", output.ToString());
        original.Advance();
        restored.Advance();
        Assert.Equal(JsonSerializer.Serialize(original.Observe()), JsonSerializer.Serialize(restored.Observe()));
    }

    [Theory]
    [InlineData("UPDATE checkpoint SET event_count = event_count + 1")]
    [InlineData("UPDATE history SET events = X'5B5D' WHERE hour = 1")]
    [InlineData("UPDATE weekly_state SET state = CAST(json_set(CAST(state AS TEXT), '$.People[0].Hunger', 91) AS BLOB)")]
    public void DamageNeverReportsACompletedRecovery(string sql)
    {
        var world = new World();
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, weekly: true);
            world.Advance();
            store.Save(world.Observe());
        }
        Edit(sql);
        var damaged = File.ReadAllBytes(FileName);
        using var output = new StringWriter();
        using (var check = new WorldStore(FileName, create: false))
            Assert.Throws<InvalidDataException>(() => check.Load(new RecoveryProgress(output, new ManualTime())));
        Assert.DoesNotContain("verified hour 1/1", output.ToString());
        Assert.DoesNotContain("Recovery complete", output.ToString());
        Assert.Equal(damaged, File.ReadAllBytes(FileName));
    }
}
