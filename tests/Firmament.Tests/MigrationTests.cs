using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class MigrationTests
{
    private static World Run(int hour, int seed = 1430, bool migrate = true)
    {
        var world = new World(seed, rules: migrate ? RuleSet.Migration : RuleSet.Planet);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void TheSameMealCanLeadToAStopOrANewBase()
    {
        var world = Run(356);
        var start = world.Observe();
        var vale = start.People.Single(p => p.Name == "Vale");
        var camp = Assert.IsType<CampBase>(vale.Base);
        Assert.Equal(vale.At, camp.Site);
        Assert.Equal(356, camp.Since);
        Assert.NotEqual(vale.Home, camp.Site);
        Assert.Equal(vale.Home, start.Shelters![vale.Id].Site);
        Assert.Contains("3 portions", vale.Goal.Reason);
        Assert.Contains("3 steps", vale.Goal.Reason);
        var old = Run(357, migrate: false).Observe();
        Assert.Contains(old.Events, e => e.PersonId == vale.Id && e.Tick == 356 && e.CampSite == camp.Site);
        Assert.Equal("Returning to cover", old.People[vale.Id].Goal.Action);
        Assert.Null(old.People[vale.Id].Base);

        world.Advance();
        var rested = world.Observe().People[vale.Id];
        Assert.Equal(camp.Site, rested.At);
        Assert.Equal(8, vale.Fatigue - rested.Fatigue);
        for (int hour = 358; hour <= 371; hour++) world.Advance();
        var away = world.Observe().People[vale.Id];
        Assert.Equal("Drank", away.Goal.Action);
        Assert.NotEqual(camp.Site, away.At);
        world.Advance();
        Assert.Equal("Returning to camp", world.Observe().People[vale.Id].Goal.Action);
        for (int hour = 373; hour <= 375; hour++) world.Advance();
        var returned = world.Observe().People[vale.Id];
        Assert.Equal(camp.Site, returned.At);
        Assert.Equal(camp, returned.Base);
        Assert.Equal(vale.Home, returned.Home);
    }

    [Fact]
    public void EachForagerMustSeeTheEmptyTreeEvenAcrossAReopening()
    {
        var world = new World(1430, rules: RuleSet.Migration);
        var root = Directory.CreateTempSubdirectory("firmament-base-");
        var file = Path.Combine(root.FullName, "migration.sqlite3");
        try
        {
            using (var store = new WorldStore(file, create: true))
            {
                store.Initialize(world.Observe(), ClockMode.Running);
                for (int i = 0; i < 592; i++)
                {
                    world.Advance();
                    store.Save(world.Observe());
                }
            }

            using var reopened = new WorldStore(file, create: false);
            var (resumed, _) = reopened.Load();
            var split = resumed.Observe();
            var una = split.People.Single(p => p.Name == "Una");
            var camp = Assert.IsType<CampBase>(una.Base);
            var patch = split.Patches[camp.PatchId];
            Assert.Equal(0, patch.Portions);
            Assert.True(una.At.Distance(patch.Site) > 1);
            Assert.True(una.Memory.Single(m => m.PatchId == camp.PatchId).Portions > 0);
            Assert.Equal("Returning to camp", una.Goal.Action);
            foreach (var p in split.People.Where(p => p.Name is "Vale" or "Wren"))
            {
                Assert.Null(p.Base);
                Assert.Contains(split.Events, e => e.PersonId == p.Id && e.Kind == "Left camp" &&
                    e.Tick == 592 && e.CampSite == camp.Site);
            }

            for (int i = 593; i <= 595; i++)
            {
                world.Advance();
                resumed.Advance();
            }
            var after = resumed.Observe();
            Assert.Null(after.People[una.Id].Base);
            Assert.Contains(after.Events, e => e.PersonId == una.Id && e.Tick == 595 && e.Kind == "Left camp");
            Assert.Equal("Returning to cover", after.People[una.Id].Goal.Action);
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(after));
            var before = World.Revisit(after, 580, TestContext.Current.CancellationToken);
            var members = before.People.Where(p => p.Base?.Site == camp.Site).Select(p => p.Name);
            Assert.Equal(["Una", "Vale", "Wren"], members.Order());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void AMealAloneDoesNotJustifyMoving()
    {
        var trial = Run(638).Observe();
        var ivo = trial.People.Single(p => p.Name == "Ivo");
        var tavi = trial.People.Single(p => p.Name == "Tavi");
        Assert.Contains(trial.Events, e => e.PersonId == ivo.Id && e.Kind == "Camped" &&
            e.Tick == 613 && e.Detail.Contains("No known fresh water"));
        Assert.Equal("Camped", tavi.Goal.Action);
        Assert.Contains("empty", tavi.Goal.Reason);
        Assert.Null(tavi.Base);
        var dry = Run(672, 1429).Observe();
        Assert.Contains(dry.Events, e => e.Kind == "Drank" && e.Detail.Contains("spring"));
        Assert.Empty(dry.Camps!);
        Assert.DoesNotContain(dry.Events, e => e.Kind == "Adopted camp");
    }

    [Fact]
    public void TheCheckpointCannotGrantAnUnrecordedOrBorrowedBase()
    {
        var state = Run(375).Observe();
        var vale = state.People.Single(p => p.Name == "Vale");
        var other = state.People.First(p => p.Base == null);
        state.People[other.Id] = other with { Base = vale.Base };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
        state.People[other.Id] = other;
        state.People[vale.Id] = vale with { Base = null };
        Assert.Throws<InvalidDataException>(() => World.Restore(state));
        state.People[vale.Id] = vale;
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { Rules = RuleSet.Planet.Label() }));
    }
}
