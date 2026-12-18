using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FamilyPlotTests
{
    private static World Run(int seed, int hours, RuleSet rules = RuleSet.Households)
    {
        var world = new World(seed, rules: rules);
        for (int i = 0; i < hours; i++) world.Advance();
        return world;
    }

    private static Person[] Residents(World world) =>
        (Person[])typeof(World).GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void KitLearnsOnlyTheWalkFromZevsCampPastThePearsToTheReservedPlot()
    {
        var birth = Run(1425, 601).Observe();
        var zev = birth.People.Single(p => p.Name == "Zev");
        var kit = Assert.Single(birth.People, p => p.BornAt == birth.Tick);
        var pears = new Cell(25, 18);
        Assert.Equal(zev.Id, kit.ParentId);
        Assert.Equal(zev.Base!.Site, kit.At);
        Assert.Equal(new Cell(25, 19), kit.Home);
        Assert.Contains(birth.Patches, p => p.Site == pears);
        Assert.Equal([kit.At, pears, kit.Home], kit.Trail!);
        Assert.All(kit.Trail!, step => Assert.Contains(step, zev.Trail!));
        Assert.Empty(kit.Memory);
        Assert.Null(kit.Base);
        Assert.Null(kit.Provision);
        Assert.Null(kit.Lesson);
        Assert.Empty(birth.Shelters![kit.Id].Parts);
        var entry = Assert.Single(birth.Events, e => e.PersonId == kit.Id && e.Code == Act.Born);
        Assert.Equal(kit.At, entry.CampSite);
        Assert.Contains("Reserved a plot at (25, 19) via (25, 18).", entry.Detail);
        Assert.Equal(birth.Events, World.Restore(birth).Observe().Events);
    }

    [Fact]
    public void EarlierRulesStillRequireAnAdjacentPlot()
    {
        var world = Run(1425, 601, RuleSet.FamilyDays);
        var state = world.Observe();
        var zev = state.People.Single(p => p.Name == "Zev");
        Assert.Contains(state.Events, e => e.Tick == state.Tick && e.PersonId == zev.Id && e.Code == Act.NoFamilyPlot);
        Assert.Equal(601, zev.NoPlotAt);
        Assert.DoesNotContain(state.People, p => p.BornAt == state.Tick);
        var restored = World.Restore(state);
        for (int i = 602; i < 624; i++)
        {
            world.Advance();
            restored.Advance();
        }
        var end = restored.Observe();
        Assert.Equal(world.Observe().Events, end.Events);
        Assert.Single(end.Events, e => e.PersonId == zev.Id && e.Tick >= 600 && e.Code == Act.NoFamilyPlot);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(19)]
    public void ZevNeedsBothStepsOnHisOwnTrail(int missingY)
    {
        var world = Run(1425, 600);
        var people = Residents(world);
        var zev = people.Single(p => p.Name == "Zev");
        people[zev.Id] = zev with { Trail = [.. zev.Trail!.Except([new Cell(25, missingY)])] };
        world.Advance();
        var state = world.Observe();
        Assert.Contains(state.Events, e => e.Tick == state.Tick && e.PersonId == zev.Id && e.Code == Act.NoFamilyPlot);
        Assert.DoesNotContain(state.People, p => p.BornAt == state.Tick);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DaraPrefersTheAdjacentPlotThenTheFirstFamiliarWalkPastAnotherCamp(bool reserved)
    {
        var world = Run(1422, 504);
        var adjacent = new Cell(9, -7);
        if (reserved)
        {
            // Give the only adjacent plot to an earlier child, still travelling with their parent.
            var people = Residents(world);
            var fen = people.Single(p => p.Name == "Fen");
            people[fen.Id] = fen with { Home = adjacent };
        }

        world.Advance();
        var birth = world.Observe();
        var kit = Assert.Single(birth.People, p => p.BornAt == birth.Tick);
        Assert.Equal("Dara", birth.People[kit.ParentId!.Value].Name);
        Assert.Contains(birth.Camps!, c => c.Site == new Cell(10, -5));
        Assert.Equal(reserved ? new Cell(9, -6) : adjacent, kit.Home);
        Cell[] expected = reserved ? [kit.At, new(10, -6), kit.Home] : [kit.At, adjacent];
        Assert.Equal(expected, kit.Trail);
    }
}
