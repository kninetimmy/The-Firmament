using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FamilyDayTests
{
    [Theory]
    [InlineData(RuleSet.FamilyDays)]
    [InlineData(RuleSet.Households)]
    public void FinnGetsWaterEarlyAndWalksHomeBeforeWelcomingFen(RuleSet level)
    {
        var world = new World(1427, rules: level);
        var earlier = new World(1427, rules: RuleSet.Boats);
        for (int hour = 1; hour <= 325; hour++)
        {
            world.Advance();
            earlier.Advance();
        }
        var saved = world.Observe();
        var finn = saved.People.Single(p => p.Name == "Finn");
        Assert.Equal(36, finn.Thirst);
        Assert.Equal(Act.SeekWater, finn.Goal.Code);
        Assert.Contains(saved.Events, e => e.PersonId == finn.Id && e.Tick == 325 && e.Code == Act.PrepareForFamily);

        var resumed = World.Restore(saved);
        for (int hour = 326; hour <= 328; hour++)
        {
            world.Advance();
            resumed.Advance();
            earlier.Advance();
        }
        var birth = resumed.Observe();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(birth));
        var actions = birth.Events.Where(e => e.PersonId == finn.Id && e.Tick > 325).Select(e => e.Code);
        Assert.Equal([Act.Drank, Act.ReturnForFamily, Act.FamilyHour, Act.Welcome], actions);
        var fen = Assert.Single(birth.People, p => p.BornAt == 328);
        Assert.Equal(finn.Id, fen.ParentId);
        Assert.Equal(finn.Home, fen.At);
        Assert.Equal(fen.At, birth.People[finn.Id].At);
        Assert.True(birth.Shelters![finn.Id].Covered);
        Assert.DoesNotContain(earlier.Observe().People, p => p.BornAt > 0);
    }

    [Fact]
    public void AnEarlyDrinkDoesNotGuaranteeAChild()
    {
        var world = new World(1426, rules: RuleSet.Households);
        for (int i = 0; i < 192; i++) world.Advance();
        var state = world.Observe();
        var oren = state.People.Single(p => p.Name == "Oren");
        Assert.Contains(state.Events, e => e.PersonId == oren.Id && e.Tick == 170 && e.Code == Act.PrepareForFamily);
        Assert.Contains(state.Events, e => e.PersonId == oren.Id && e.Tick == 178 && e.Code == Act.Drank);
        Assert.DoesNotContain(state.People, p => p.ParentId == oren.Id && p.BornAt > 0);
    }
}
