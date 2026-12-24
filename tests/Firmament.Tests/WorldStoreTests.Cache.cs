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
    public void CachedPagesSurviveRefreshWithoutRebuildingTheJournal()
    {
        var world = new World(68320491, rules: RuleSet.Workshops);
        var cache = new RecoveryCache(CacheDirectory);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(world.Observe(), ClockMode.Running, legacy: false, compressed: true);
            for (int i = 0; i < 340; i++)
            {
                world.Advance();
                store.Save(world.Observe());
            }
            Assert.True(world.Observe().IncidentCount > PagedJournal.PageSize);
            cache.Write(store, world);
        }

        var originalBytes = new FileInfo(cache.PathName).Length;
        using var log = new StringWriter();
        foreach (int hours in new[] { 0, WorldStore.Week, 0 })
        {
            using var archive = new IncidentArchive();
            using var store = new WorldStore(FileName, create: false) { Archive = archive };
            var result = cache.Open(store, log);
            Assert.Equal(hours, result.Replayed);
            if (hours == 0) Assert.Equal(0, archive.DiskBytes);
            else Assert.True(archive.DiskBytes >= originalBytes, log.ToString());
            Assert.Equal(new FileInfo(cache.PathName).Length, store.CacheBytes);
            var clock = new ValleyClock(result.World, store, result.Mode);
            var expected = world.Observe();
            CheckBoatWithdrawals(expected, result.World);
            Assert.Equal(ValleyClock.Recent(expected).Events, clock.Recent().Events);
            var pages = Assert.IsType<PagedJournal>(clock.Published.Events);
            Assert.Equal(expected.Events, pages);
            Assert.Equal(expected.Events.Where(e => e.PersonId == 0), pages.ForPerson(0));
            var site = expected.People[0].Home;
            Assert.Equal(ValleyClock.CampEvents(expected, site, expected.Tick),
                ValleyClock.CampEvents(clock.Published, site, expected.Tick));
            if (expected.Tick != 340) continue;
            for (int i = 0; i < WorldStore.Week; i++)
            {
                world.Advance();
                clock.Advance();
            }
            Assert.Null(clock.Failure);
            Assert.Equal(expected.Events, pages);
        }

        // Damage the first page, leaving the receipt and current state intact.
        using (var file = File.Open(cache.PathName, FileMode.Open, FileAccess.ReadWrite))
        {
            file.Position = 4096 + 100;
            int value = file.ReadByte();
            Assert.NotEqual(-1, value);
            file.Position--;
            file.WriteByte((byte)(value ^ 1));
        }
        using var recovered = new IncidentArchive();
        using var check = new WorldStore(FileName, create: false) { Archive = recovered };
        var fallback = cache.Open(check, log, refresh: false);
        Assert.Null(fallback.Replayed);
        Assert.Equal(world.Observe().Events, fallback.World.Observe().Events);
    }

    private static void CheckBoatWithdrawals(Snapshot expected, World resumed)
    {
        var materials = new Dictionary<Cell, int>();
        var fish = new Dictionary<Cell, int>();
        foreach (var e in expected.Events)
        {
            if (e.RiverStep is not Cell site) continue;
            if (e.Code is Act.TriedSkill or Act.FittedCasks or Act.CutReeds) materials[site] = e.Tick;
            if (e.Code == Act.Fished) fish[site] = e.Tick;
        }
        var saved = resumed.CaptureBoatWithdrawals();
        Assert.Equal(materials, saved.Materials.ToDictionary());
        Assert.Equal(fish, saved.Fish.ToDictionary());
    }

    [Fact]
    public void FirstBoatAndFishingDecisionsAfterCachedRecoveryNeedNoArchivedPages()
    {
        var control = new World(2326, rules: RuleSet.GrowerFirst);
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(control.Observe(), ClockMode.Running, legacy: false, compressed: true);
            for (int i = 0; i < 64; i++)
            {
                control.Advance();
                store.Save(control);
            }
        }

        var cache = new RecoveryCache(CacheDirectory);
        using var log = new StringWriter();
        using (var audit = new WorldStore(FileName, create: false))
            Assert.Null(cache.Open(audit, log).Replayed);

        World resumed;
        using (var archive = new IncidentArchive())
        using (var store = new WorldStore(FileName, create: false) { Archive = archive })
        {
            var result = cache.Open(store, log);
            Assert.Equal(0, result.Replayed);
            resumed = result.World;
            Assert.IsType<PagedJournal>(resumed.ReadJournal().Events);
        }

        // With the archive closed, even one lookup into the old pages would fail.
        var original = control.Observe();
        CheckBoatWithdrawals(original, resumed);
        long start = original.IncidentCount;
        for (int i = 0; i < 48; i++)
        {
            control.Advance();
            resumed.Advance();
        }
        Snapshot Extension(Snapshot state) => state with { Events = state.IncidentsFrom(start).ToArray() };
        var expected = Extension(control.Observe());
        Assert.Contains(expected.Events, e => e.Code == Act.TriedSkill && e.RiverStep != null);
        Assert.Contains(expected.Events, e => e.Code == Act.Fished);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(Extension(resumed.Observe())));
    }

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
