using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class AgeTests
{
    private static World Extinction()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        for (int i = 0; i < 368; i++) world.Advance();
        return world;
    }

    [Fact]
    public void OnlyAnExtinctAgeCanBeSucceededAndAStaleRequestCannotRepeatIt()
    {
        var world = new World(1427, regrowth: false, rules: RuleSet.Ages);
        Assert.NotNull(world.BeginNewAge(1));
        Assert.Equal(0, world.Observe().Tick);
        for (int i = 0; i < 400; i++) world.Advance();
        var before = world.Observe();
        Assert.Equal(368, before.ExtinctAt);
        Assert.Single(before.Events, e => e.Kind == "Age ended");
        Assert.All(before.People, p => Assert.Equal("Died", p.Goal.Action));
        Assert.Null(world.BeginNewAge(1));
        var after = world.Observe();
        var age = Assert.Single(after.NewAges!);
        Assert.Equal(368, age.ExtinctAt);
        Assert.Equal(before.Tick, age.RequestedAt);
        Assert.Equal(before.Tick + 1000 * Frontier.HoursPerYear, after.Tick);
        Assert.Equal(after.Tick, age.FoundedAt);
        Assert.Null(after.ExtinctAt);
        Assert.Equal(before.Events, after.Events.Take(before.Events.Count));
        Assert.Equal(JsonSerializer.Serialize(before.People), JsonSerializer.Serialize(after.People[..age.FirstId]));
        Assert.NotEmpty(after.Camps!);
        foreach (var camp in after.Camps!)
        {
            Assert.True(camp.IsRuin(after.Tick));
            Assert.Equal(before.Camps!.Single(c => c.Site == camp.Site).BuilderId, camp.BuilderId);
            Assert.Contains(after.Events, e => e.Tick == camp.Founded && e.PersonId == camp.BuilderId &&
                e.CampSite == camp.Site);
        }

        var land = new Frontier(before.Seed, planet: true);
        Assert.Contains(land.Neighbors(age.Bank), c => Frontier.Fresh(land.Terrain(c)));
        Assert.Equal(30, after.People.Length - age.FirstId);
        foreach (var p in after.People[age.FirstId..])
        {
            Assert.True(p.Id >= before.People.Length);
            Assert.All(before.People, old => Assert.True(p.Home.Distance(old.Home, true) > 1000));
            Assert.Empty(p.Memory);
            Assert.Null(p.Sites);
            Assert.Null(p.Lesson);
            Assert.Null(p.Directions);
            Assert.Null(p.ParentId);
            Assert.Null(p.SawFireAt);
            Assert.Equal(age.Bank, p.Trail![^1]);
            Assert.All(p.Trail, c => Assert.True(c.Distance(age.Bank, true) <= 8));
        }

        for (int i = 0; i < 1200; i++) world.Advance();
        var later = world.Observe();
        Assert.Contains(later.Events, e => e.PersonId >= age.FirstId && e.Kind == "Drank");
        Assert.Contains(later.Events, e => e.PersonId >= age.FirstId && e.Kind == "Ate");
        Assert.NotNull(later.ExtinctAt);
        Assert.NotNull(world.BeginNewAge(1));
        Assert.Equal(later.Tick, world.Observe().Tick);
        Assert.Null(world.BeginNewAge(2));
        Assert.Equal(2, world.Observe().NewAges!.Length);
        Assert.Equal(JsonSerializer.Serialize(later), JsonSerializer.Serialize(World.Restore(later).Observe()));
        later.NewAges![0] = age with { Bank = new(0, 0) };
        Assert.Throws<InvalidDataException>(() => World.Restore(later));
    }

    [Fact]
    public void EmptyYearsMatchOrdinaryHoursAndTheOldWorldIsStillInspectable()
    {
        var world = Extinction();
        var before = world.Observe();
        Assert.Null(world.BeginNewAge(1));
        var after = world.Observe();
        var ordinary = World.Restore(before);
        for (int i = before.Tick; i < after.Tick - 1; i++) ordinary.Advance();
        var lastEmpty = World.Revisit(after, after.Tick - 1, TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(ordinary.Observe()), JsonSerializer.Serialize(lastEmpty));
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(World.Revisit(after, before.Tick, TestContext.Current.CancellationToken)));
        var first = after.Camps![0];
        var past = World.Revisit(after, first.Founded, TestContext.Current.CancellationToken);
        Assert.False(past.Camps![0].IsRuin(past.Tick));
        Assert.Empty(past.NewAges!);
    }
}
