using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    private const long GB = 1_000_000_000;

    [Fact]
    public void LowSpaceWarnsThenPausesBeforeTheHourAndCanResume()
    {
        long available = 60 * GB;
        var budget = new StorageBudget(200 * GB, 50 * GB, 4 * GB, _ => available);
        using (var store = new WorldStore(FileName, create: true) { Budget = budget })
        {
            var world = new World();
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
            var clock = new ValleyClock(world, store, ClockMode.Running);
            clock.Advance();
            Assert.Null(clock.StorageWarning);
            available = 54 * GB;
            clock.Advance();
            Assert.Equal(ClockMode.Running, clock.Mode);
            Assert.Contains("approaching", clock.StorageWarning);
            Assert.Equal(2, clock.Published.Tick);
            available = 50 * GB;
            clock.Advance();
            Assert.Contains("reserve", clock.StorageWarning);
            Assert.Null(clock.Failure);
            Assert.Equal(ClockMode.Paused, clock.Mode);
            Assert.Equal(Timeout.InfiniteTimeSpan, clock.TimerPeriod);
            Assert.Equal(2, world.ReadJournal().Tick);
            clock.Set(ClockMode.Running);
            Assert.Equal(ClockMode.Paused, clock.Mode);
            Assert.Equal(2, clock.Published.Tick);
        }
        available = 60 * GB;
        using var reopened = new WorldStore(FileName, create: false) { Budget = budget };
        var (loaded, mode) = reopened.Load();
        Assert.Equal(ClockMode.Paused, mode);
        var resumed = new ValleyClock(loaded, reopened, mode);
        resumed.Set(ClockMode.Running);
        resumed.Advance();
        Assert.Equal(3, resumed.Published.Tick);
        Assert.Null(resumed.StorageWarning);
    }

    [Fact]
    public void MissingSpaceReadingStopsTheClockAndStillAllowsSaveAndExit()
    {
        using (var store = new WorldStore(FileName, create: true)
        {
            Budget = new(200 * GB, 50 * GB, 0, _ => throw new IOException("drive gone"))
        })
        {
            var world = new World();
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
            var clock = new ValleyClock(world, store, ClockMode.Running);
            clock.Advance();
            Assert.Equal(0, world.ReadJournal().Tick);
            Assert.Contains("drive gone", clock.StorageWarning);
            clock.Set(ClockMode.Suspended);
        }
        using var reopened = new WorldStore(FileName, create: false);
        Assert.Equal(ClockMode.Suspended, reopened.Load().Mode);
    }

    [Fact]
    public void BudgetIncludesWorkingFilesAndSidecars()
    {
        File.WriteAllBytes(FileName, new byte[20]);
        File.WriteAllBytes(FileName + "-wal", new byte[10]);
        File.WriteAllBytes(FileName + "-shm", new byte[5]);
        var budget = new StorageBudget(100, 10, 0, _ => 1000);
        Assert.Null(budget.Check(FileName, 54).Message);
        Assert.Contains("approaching", budget.Check(FileName, 55).Message);
        Assert.True(budget.Check(FileName, 65).Pause);
    }

    [Fact]
    public void StorageConfigurationUsesWholeDecimalGigabytes()
    {
        var limits = new Dictionary<string, string>
        {
            ["FIRMAMENT_WORLD_GB"] = "1",
            ["FIRMAMENT_RESERVE_GB"] = "1",
            ["FIRMAMENT_REPLAY_GB"] = "0"
        };
        var budget = StorageBudget.FromEnvironment(k => limits[k]);
        Assert.Equal(0, budget.ReplayBytes);
        Assert.True(budget.Check(FileName, GB).Pause);
        limits["FIRMAMENT_RESERVE_GB"] = "0";
        Assert.Throws<ArgumentException>(() => StorageBudget.FromEnvironment(k => limits[k]));
        limits["FIRMAMENT_RESERVE_GB"] = "50.5";
        Assert.Throws<ArgumentException>(() => StorageBudget.FromEnvironment(k => limits[k]));
    }
}
