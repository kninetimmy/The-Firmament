using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class CampTests
{
    [Fact]
    public void ASharedBedOutlastsEveryMemoryUntilAnAdultChildFindsTheStones()
    {
        var world = new World(1407, rules: RuleSet.Camps);
        var directory = Directory.CreateTempSubdirectory("firmament-camp-");
        var path = Path.Combine(directory.FullName, "camps.sqlite3");
        try
        {
            using (var store = new WorldStore(path, create: true))
            {
                store.Initialize(world.Observe(), ClockMode.Running);
                for (int i = 1; i <= 268; i++)
                {
                    world.Advance();
                    store.Save(world.Observe());
                }
            }

            var site = new Cell(28, 8);
            var empty = world.Observe();
            var camp = Assert.Single(empty.Camps!, c => c.Site == site);
            var cai = empty.People.Single(p => p.Name == "Cai");
            var dina = empty.People.Single(p => p.Name == "Dina");
            Assert.Equal(cai.Id, dina.ParentId);
            Assert.Equal(cai.Id, camp.BuilderId);
            Assert.Equal(2, camp.Uses);
            Assert.Equal(218, camp.LastUsed);
            Assert.False(camp.IsRuin(empty.Tick));
            Assert.All(empty.People, p => Assert.DoesNotContain(p.Sites ?? [], s => s.Site == site));

            using var reopened = new WorldStore(path, create: false);
            var (resumed, _) = reopened.Load();
            var land = new Frontier(empty.Seed);
            var region = land.Region(0, 0);
            for (int i = 269; i <= 515; i++)
            {
                resumed.Advance();
                world.Advance();
            }
            Assert.Equal(region, new Frontier(empty.Seed).Region(0, 0));
            var before = resumed.Observe();
            Assert.True(before.Camps!.Single(c => c.Site == site).IsRuin(before.Tick));
            Assert.True(before.People[dina.Id].At.Distance(site) > 1);
            Assert.Null(before.People[dina.Id].Sites);
            resumed.Advance();
            world.Advance();
            var found = resumed.Observe();
            Assert.Equal(1, found.People[dina.Id].At.Distance(site));
            Assert.Contains(new CampSight(site, found.Tick, true), found.People[dina.Id].Sites!);
            var discovery = Assert.Single(found.Events, e => e.PersonId == dina.Id && e.Kind == "Found ruins");
            Assert.DoesNotContain(cai.Name, discovery.Detail);
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(found));
            for (int i = 517; i <= 519; i++) resumed.Advance();
            var reused = resumed.Observe().Camps!.Single(c => c.Site == site);
            Assert.Equal(camp with { Uses = 3, LastUsed = 519 }, reused);
            Assert.False(reused.IsRuin(519));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void NearbyCampsAndOlderSightingsStayInFoundingOrder()
    {
        var world = new World(1427, rules: RuleSet.FoodAndWater);
        const int hour = 541;
        for (int i = 0; i < hour; i++) world.Advance();
        var expected = world.Observe();
        var ari = expected.People.Single(p => p.Name == "Ari");
        Assert.Equal(
            [(new Cell(23, 21), hour), (new Cell(28, 10), 517), (new Cell(24, 20), hour),
                (new Cell(28, 6), 510), (new Cell(29, 9), 512)],
            ari.Sites!.Select(s => (s.Site, s.Tick)));
        Assert.Equal([Act.SawCamp, Act.FoundRuins], expected.Events
            .Where(e => e.Tick == hour && e.PersonId == ari.Id && e.Code is Act.SawCamp or Act.FoundRuins)
            .Select(e => e.Code));

        world.Advance();
        var replay = World.Revisit(world.Observe(), hour, TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(replay));
    }

    [Theory]
    [InlineData(2047, 8, 1)]
    [InlineData(2048, 8, 2)]
    [InlineData(8192, 1, 1)]
    [InlineData(8192, 4, 4)]
    [InlineData(14188, 16, 8)]
    public void CampGroupsRespectPopulationAndProcessorLimits(int residents, int processors, int expected) =>
        Assert.Equal(expected, World.CampGroupCount(residents, processors));

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(8)]
    public void PartitionedSightingsMatchTheUninterruptedJournalAndPeopleAfterAShortcut(int groups)
    {
        var serial = new World(2326, rules: RuleSet.Pottery) { CampSightingGroups = 1 };
        for (int i = 0; i < 62; i++) serial.Advance();
        var shortcut = serial.Observe();
        for (int i = shortcut.Tick; i < 96; i++) serial.Advance();
        var expected = serial.Observe();
        var sightings = expected.IncidentsFrom(shortcut.IncidentCount)
            .Where(e => e.Code is Act.FoundWater or Act.SawCamp or Act.SawRoof or Act.FoundRuins);
        int middle = shortcut.People.Length / 2;
        Assert.Contains(sightings.GroupBy(e => e.Tick),
            hour => hour.Any(e => e.PersonId < middle) && hour.Any(e => e.PersonId >= middle));
        Assert.Contains(expected.People, p => p.Sites?.Any(s => s.Tick == expected.Tick) == true);

        var replay = new World(shortcut.Seed, rules: shortcut.Level) { CampSightingGroups = groups };
        World.ReplayIndex.Resume(replay, shortcut);
        for (int i = shortcut.Tick; i < expected.Tick; i++) replay.Advance();
        var actual = replay.Observe();
        Assert.Equal(expected.Events, actual.Events);
        Assert.Equal(JsonSerializer.Serialize(expected.People), JsonSerializer.Serialize(actual.People));
    }

    [Fact]
    public void RestoreRejectsInventedBuildersAndUnwitnessedSites()
    {
        var world = new World(1407, rules: RuleSet.Camps);
        for (int i = 0; i < 200; i++) world.Advance();
        var edited = world.Observe();
        var camp = Assert.Single(edited.Camps!);
        edited.Camps![0] = camp with { BuilderId = 0 };
        Assert.Throws<InvalidDataException>(() => World.Restore(edited));
        var borrowed = world.Observe();
        var ana = borrowed.People[0];
        borrowed.People[0] = ana with { Sites = [new(camp.Site, borrowed.Tick, false)] };
        Assert.Throws<InvalidDataException>(() => World.Restore(borrowed));
        Assert.Equal(camp, Assert.Single(World.Restore(world.Observe()).Observe().Camps!));
    }

    [Fact]
    public void BackToBackMealsAtTheSameTreeKeepTheEvidenceForCamping()
    {
        var world = new World(1417, rules: RuleSet.Camps);
        for (int i = 0; i < 555; i++) world.Advance();
        var state = world.Observe();
        var ivo = state.People.Single(p => p.Name == "Ivo");
        Assert.Equal("Camped", ivo.Goal.Action);
        Assert.Equal([553, 554], state.Events
            .Where(e => e.PersonId == ivo.Id && e.Kind == "Ate" && e.Tick >= 553)
            .Select(e => e.Tick));
        Assert.Equal(state.Camps, World.Restore(state).Observe().Camps);
    }
}
