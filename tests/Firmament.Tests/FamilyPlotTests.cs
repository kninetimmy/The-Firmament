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
    public void NellCanReserveKirasBarePlotOnlyUnderTheNewRules()
    {
        var old = Run(2573, 983, RuleSet.Workshops).Observe();
        Assert.Contains(old.Events, e => e.Tick == 983 && e.PersonId == 133 && e.Code == Act.NoFamilyPlot);

        var world = Run(2573, 982, RuleSet.VacantPlots);
        var before = world.Observe();
        var kira = before.People[130];
        var nell = before.People[133];
        Assert.Equal("Kira Brook", kira.Name);
        Assert.Equal(Act.Starved, kira.Goal.Code);
        Assert.Equal(719, kira.Goal.Since);
        Assert.Equal("Nell Brook", nell.Name);
        Assert.Equal(4, before.Shelters![kira.Id].Branches);
        world.Advance();
        var birth = world.Observe();
        var child = Assert.Single(birth.People, p => p.ParentId == nell.Id && p.BornAt == 983);
        Assert.Equal(kira.Home, child.Home);
        Assert.Equal(nell.At, child.At);
        Assert.Equal(3, child.Trail!.Length);
        Assert.All(child.Trail, step => Assert.Contains(step, nell.Trail!));
        Assert.Null(child.Claim);
        Assert.Empty(child.Memory);
        Assert.Empty(birth.Shelters![child.Id].Parts);
        Assert.Equal(4, birth.Shelters[child.Id].Branches);
        Assert.Equal(0, birth.Shelters[kira.Id].Branches);
        Assert.Equal(4, before.Shelters[kira.Id].Branches);
        Assert.Equal(kira.Home, birth.People[kira.Id].Home);
        var entry = Assert.Single(birth.Events, e => e.PersonId == child.Id && e.Code == Act.Born);
        Assert.Contains("abandoned plot", entry.Detail);
        Assert.Contains("(-9226, -4356)", entry.Detail);
        Assert.Contains("via", entry.Detail);
        Assert.Contains("abandoned plot", birth.People[nell.Id].Goal.Reason);
        Assert.DoesNotContain(birth.Events, e => e.Tick == 983 && e.PersonId == nell.Id && e.Code == Act.NoFamilyPlot);
    }

    [Fact]
    public void ReservingAVacantSiteDoesNotReplaceSpentWood()
    {
        var world = Run(2573, 982, RuleSet.VacantPlots);
        var beds = Beds(world);
        beds[130] = beds[130] with { Branches = 1 };
        world.Advance();
        var state = world.Observe();
        var child = Assert.Single(state.People, p => p.ParentId == 133 && p.BornAt == 983);
        Assert.Equal(1, state.Shelters![child.Id].Branches);
        Assert.Equal(1, state.Shelters.Where(b => b.Site == child.Home).Sum(b => b.Branches));
    }

    private static ShelterPlot[] Beds(World world) =>
        (ShelterPlot[])typeof(World).GetField("shelters", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Theory]
    [InlineData(1429, 14)]
    [InlineData(1430, 15)]
    public void OnlyTheFirstEligibleSiblingCanClaimTheSameBeam(int seed, int first)
    {
        var world = new World(seed, rules: RuleSet.Inheritance);
        var people = Residents(world);
        var beds = Beds(world);
        // Both become independent this hour. The seed rotates who considers the plot first.
        int hour = world.Observe().CareHours!.Value + 1;
        typeof(World).GetField("tick", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(world, hour - 1);
        people[0] = people[0] with { Goal = new(Act.Died, "Died before the claim", hour - 1) };
        beds[0] = beds[0] with
        {
            Forks = [Corner.NW, Corner.NE],
            Parts = [new(PartKind.Beam, Corner.NW, Corner.NE, 0, hour - 2)]
        };
        foreach (int id in new[] { 14, 15 })
            people[id] = people[id] with { ParentId = 0, BornAt = 1, At = beds[0].Site, Hunger = 0, Thirst = 0, Fatigue = 0 };

        world.Advance();
        var state = world.Observe();
        Assert.Equal(first, Assert.Single(state.People, p => p.Claim?.PlotId == 0).Id);
        Assert.Equal(first, Assert.Single(state.Events, e => e.Code == Act.Reclaimed).PersonId);
    }

    [Theory]
    [InlineData("post")]
    [InlineData("gathered")]
    [InlineData("resident")]
    [InlineData("unknown")]
    public void NellCannotDisplaceAResidentOrUseUnfinishedWorkOrUnknownLand(string obstacle)
    {
        var world = Run(2573, 982, RuleSet.VacantPlots);
        var people = Residents(world);
        var beds = Beds(world);
        const int kira = 130, nell = 133;
        var plot = beds[kira];
        switch (obstacle)
        {
            case "post":
                beds[kira] = plot with { Parts = [new(PartKind.Post, Corner.NW, Corner.NW, kira, 400)] };
                break;
            case "gathered":
                beds[kira] = plot with { Gathered = true };
                break;
            case "resident":
                people[124] = people[124] with { Claim = new(kira, kira, 900) };
                break;
            case "unknown":
                people[nell] = people[nell] with { Trail = [.. people[nell].Trail!.Except([plot.Site])] };
                break;
        }
        world.Advance();
        var state = world.Observe();
        Assert.Contains(state.Events, e => e.Tick == 983 && e.PersonId == nell && e.Code == Act.NoFamilyPlot);
        Assert.DoesNotContain(state.People, p => p.ParentId == nell && p.BornAt == 983);
        Assert.Equal(plot.Branches, state.Shelters![kira].Branches);
    }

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
