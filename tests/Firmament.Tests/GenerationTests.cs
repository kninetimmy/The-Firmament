using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class GenerationTests
{
    [Theory]
    [InlineData(RuleSet.Generations)]
    [InlineData(RuleSet.Homesteads)]
    public void SixteenYoungFoundersKeepTheirHomesKinAndSightings(RuleSet rules)
    {
        var earlier = new World(1436, rules: RuleSet.Households).Observe();
        var founders = new World(1436, rules: rules).Observe().People;
        Assert.Equal(30, founders.Length);
        var parents = founders.Where(p => p.ParentId != null).Select(p => p.ParentId!.Value).ToHashSet();
        Assert.Equal(14, parents.Count);
        foreach (var p in founders)
        {
            var original = earlier.People[p.Id];
            Assert.Equal((original.Name, original.Home, original.ParentId), (p.Name, p.Home, p.ParentId));
            Assert.Equal(original.Memory, p.Memory);
            if (!parents.Contains(p.Id))
                Assert.InRange(-p.BornAt!.Value / Frontier.HoursPerYear, 20, 31);
            if (p.ParentId is int id)
                Assert.InRange(p.BornAt!.Value - founders[id].BornAt!.Value,
                    20 * Frontier.HoursPerYear, 29 * Frontier.HoursPerYear);
        }
        Assert.True(founders.Select(p => p.BornAt % Frontier.HoursPerYear).Distinct().Count() > 1);
    }

    [Fact]
    public void CoraWelcomesKitInSpringAtFortyThree()
    {
        var world = new World(1436, rules: RuleSet.Generations);
        var earlier = new World(1436, rules: RuleSet.Households);
        for (int hour = 1; hour <= 121; hour++)
        {
            world.Advance();
            earlier.Advance();
        }
        var birth = world.Observe();
        var cora = birth.People.Single(p => p.Name == "Cora");
        var kit = Assert.Single(birth.People, p => p.BornAt == birth.Tick);
        Assert.Equal("Spring", birth.Season);
        Assert.Equal(43, (birth.Tick - cora.BornAt) / Frontier.HoursPerYear);
        Assert.Equal("Kit", kit.Name);
        Assert.Equal(cora.Id, kit.ParentId);
        Assert.Contains(birth.Events, e => e.PersonId == cora.Id && e.Tick == birth.Tick && e.Code == Act.FamilyHour);
        Assert.DoesNotContain(earlier.Observe().People, p => p.BornAt > 0);
        Assert.Equal(birth.Events, World.Restore(birth).Observe().Events);
    }

    [Fact]
    public void CoraStillNeedsFoodOnHerSpringFamilyDay()
    {
        var world = new World(1436, regrowth: false, rules: RuleSet.Generations);
        for (int hour = 1; hour <= 121; hour++) world.Advance();
        var state = world.Observe();
        var cora = state.People.Single(p => p.Name == "Cora");
        Assert.True(cora.Hunger >= World.Hungry);
        Assert.Equal(Act.CheckFood, cora.Goal.Code);
        Assert.DoesNotContain(state.People, p => p.ParentId == cora.Id && p.BornAt > 0);
    }

    [Fact]
    public void HaleIsStillCaringForFenOnTheRegularFamilyDay()
    {
        var world = new World(1436, rules: RuleSet.Generations);
        for (int hour = 1; hour <= 408; hour++) world.Advance();
        var state = world.Observe();
        var hale = state.People.Single(p => p.Name == "Hale");
        var fen = Assert.Single(state.People, p => p.ParentId == hale.Id && p.BornAt > 0);
        Assert.Equal(20, (fen.BornAt - hale.BornAt) / Frontier.HoursPerYear);
        Assert.Equal(14, state.Tick / 24 - fen.BornAt / 24);
        Assert.Equal(Act.InCare, fen.Goal.Code);
        Assert.Equal(Act.AtCover, hale.Goal.Code);
        Assert.True(state.Shelters![hale.Id].Covered);
        Assert.True(hale.Hunger < 30 && hale.Thirst < 36);
    }
}
