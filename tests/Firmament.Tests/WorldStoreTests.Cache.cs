using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Fact]
    public void CacheRequiresAnExplicitOpenAndNeverAppliesToConversion()
    {
        Assert.False(Launch.Parse(["--open", "valley"]).RecoveryCache);
        Assert.True(Launch.Parse(["--open", "valley", "--paused", "--recovery-cache"]).RecoveryCache);
        Assert.True(Launch.Parse(["--open", "valley", "--boot", "--recovery-cache"]).RecoveryCache);
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--recovery-cache"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--new", "valley", "--recovery-cache"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "valley", "--upgrade-copy", "copy", "--recovery-cache"]));
        Assert.Throws<ArgumentException>(() => Launch.Parse(["--open", "valley", "--recovery-cache", "--recovery-cache"]));
    }

    private string CacheDirectory => Path.Combine(directory.FullName, "recovery");

    [Fact]
    public void CachedOpenFollowsTheClockAndRefreshesOnlyAfterAWeek()
    {
        var original = new World();
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(original.Observe(), ClockMode.Paused, legacy: false, weekly: true);
        using var log = new StringWriter();
        using (var store = new WorldStore(FileName, create: false))
        {
            var cold = new RecoveryCache(CacheDirectory).Open(store, log);
            Assert.Null(cold.Replayed);
            store.Record(ClockMode.Running);
            original.Advance();
            store.Save(original.Observe());
        }
        using (var store = new WorldStore(FileName, create: false))
        {
            var warm = new RecoveryCache(CacheDirectory).Open(store, log);
            Assert.Equal(1, warm.Replayed);
            Assert.Equal(ClockMode.Running, warm.Mode);
            for (int i = 1; i < 168; i++)
            {
                original.Advance();
                warm.World.Advance();
                store.Save(warm.World.Observe());
            }
            store.Record(ClockMode.Suspended);
        }
        foreach (int expected in new[] { 168, 0 })
        {
            using var store = new WorldStore(FileName, create: false);
            var warm = new RecoveryCache(CacheDirectory).Open(store, log);
            Assert.Equal(expected, warm.Replayed);
            Assert.Equal(ClockMode.Suspended, warm.Mode);
            Assert.Equal(JsonSerializer.Serialize(original.Observe()), JsonSerializer.Serialize(warm.World.Observe()));
        }
    }

    [Fact]
    public void ARefusedCacheWriteDoesNotBlockOpeningOrModifyTheSave()
    {
        var original = new World();
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(original.Observe(), ClockMode.Paused);
        var before = File.ReadAllBytes(FileName);
        File.WriteAllText(CacheDirectory, "occupied");
        using var log = new StringWriter();
        using (var store = new WorldStore(FileName, create: false))
        {
            var cold = new RecoveryCache(CacheDirectory).Open(store, log);
            Assert.Null(cold.Replayed);
            Assert.Equal(JsonSerializer.Serialize(original.Observe()), JsonSerializer.Serialize(cold.World.Observe()));
        }
        Assert.Contains("Could not write recovery cache", log.ToString());
        Assert.Equal("occupied", File.ReadAllText(CacheDirectory));
        Assert.Equal(before, File.ReadAllBytes(FileName));
    }

    [Fact]
    public void CorruptCacheFallsBackButCannotRepairOrMaskADamagedSave()
    {
        using (var store = new WorldStore(FileName, create: true))
            store.Initialize(new World().Observe(), ClockMode.Paused);
        var cache = new RecoveryCache(CacheDirectory);
        using var log = new StringWriter();
        using (var store = new WorldStore(FileName, create: false))
            cache.Open(store, log);
        var before = File.ReadAllBytes(FileName);
        File.WriteAllBytes(cache.PathName, [1, 2, 3]);
        using (var store = new WorldStore(FileName, create: false))
            Assert.Null(cache.Open(store, log).Replayed);
        Assert.Contains("auditing from founding", log.ToString());
        Assert.Equal(before, File.ReadAllBytes(FileName));
        using (var store = new WorldStore(FileName, create: false))
            Assert.Equal(0, cache.Open(store, log).Replayed);
        Edit("DELETE FROM history");
        var damaged = File.ReadAllBytes(FileName);
        using (var store = new WorldStore(FileName, create: false))
            Assert.Throws<InvalidDataException>(() => cache.Open(store, log));
        Assert.Equal(damaged, File.ReadAllBytes(FileName));
    }
}
