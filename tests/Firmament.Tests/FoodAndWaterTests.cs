using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FoodAndWaterTests
{
    private static Snapshot Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
        return world.Observe();
    }

    private static Incident Decision(Snapshot state, Person person, int hour) =>
        Assert.Single(state.Events, e => e.PersonId == person.Id && e.Tick == hour && e.MealChoice != null);

    [Theory]
    [InlineData(RuleSet.FoodAndWater)]
    [InlineData(RuleSet.Trust)]
    [InlineData(RuleSet.Trade)]
    [InlineData(RuleSet.Traditions)]
    public void AriCanEatBeforeTheWalkButWouldLeaveAtHigherThirst(RuleSet rules)
    {
        var world = new World(1427, rules: rules);
        var before = Advance(world, 17);
        var ari = before.People.Single(p => p.Name == "Ari");
        var meal = Advance(world, 1);
        var plan = Decision(meal, ari, 18);
        Assert.Equal(new[] { "Saw", "Food or water", "Ate" },
            meal.Events.Where(e => e.Tick == 18 && e.PersonId == ari.Id).Select(e => e.Kind));
        var choice = Assert.IsType<MealChoice>(plan.MealChoice);
        Assert.Equal(new MealChoice(43, 48, 5, 7, 5, 14, 2), choice);
        Assert.Equal(62, choice.ThirstDirect);
        Assert.Equal(64, choice.ThirstAfterStop);
        Assert.True(choice.FoodFirst);
        Assert.Equal("Ate", meal.People[ari.Id].Goal.Action);
        Assert.Equal(ari.At, meal.People[ari.Id].At);
        Assert.Equal(0, meal.People[ari.Id].Hunger);
        Assert.Equal(4, meal.Patches[plan.PatchId!.Value].Portions);
        Assert.Equal(48, meal.People[ari.Id].Thirst);

        var thirsty = choice with { Thirst = 84 };
        Assert.Equal(98, thirsty.ThirstDirect);
        Assert.Equal(100, thirsty.ThirstAfterStop);
        Assert.False(thirsty.FoodFirst);
        Assert.True((thirsty with { Thirst = 83 }).FoodFirst);
        Assert.True((thirsty with { Hunger = 94 }).FoodFirst);

        var resumed = World.Restore(meal);
        var water = Advance(world, 8);
        Assert.Equal("Drank", water.People[ari.Id].Goal.Action);
        Assert.Equal(0, water.People[ari.Id].Thirst);
        Assert.Equal(JsonSerializer.Serialize(water), JsonSerializer.Serialize(Advance(resumed, 8)));
        Assert.Equal(plan, Decision(World.Revisit(water, 18, TestContext.Current.CancellationToken), ari, 18));
        var altered = meal.Events.Select(e => e == plan ? e with { MealChoice = thirsty } : e).ToArray();
        Assert.Throws<InvalidDataException>(() => World.Restore(meal with { Events = altered }));

        var control = Advance(new World(1427, rules: RuleSet.PoleSharing), 18);
        Assert.Equal("Seeking water", control.People[ari.Id].Goal.Action);
        Assert.DoesNotContain(control.Events, e => e.MealChoice != null);
    }

    [Fact]
    public void CoraPassesVisibleFruitWhenAnExtraHourWouldUseTheLastOfHerMargin()
    {
        var world = new World(1422, rules: RuleSet.FoodAndWater);
        var before = Advance(world, 187);
        var cora = before.People.Single(p => p.Name == "Cora");
        var next = Advance(world, 1);
        var choice = Decision(next, cora, 188).MealChoice!;
        Assert.Equal(4, choice.Portions);
        Assert.Equal(97, choice.ThirstDirect);
        Assert.Equal(100, choice.ThirstAfterStop);
        Assert.False(choice.FoodFirst);
        Assert.Equal("Seeking water", next.People[cora.Id].Goal.Action);
        Assert.Equal(1, cora.At.Distance(next.People[cora.Id].At, true));
        Assert.Equal("Drank", Advance(world, choice.WaterSteps).People[cora.Id].Goal.Action);
    }

    [Fact]
    public void CaiAccountsForCoolerGroundAlongTheWayToWater()
    {
        var world = new World(1429, rules: RuleSet.FoodAndWater);
        var meal = Advance(world, 241);
        var cai = meal.People.Single(p => p.Name == "Cai");
        var choice = Decision(meal, cai, 241).MealChoice!;
        Assert.Equal(5, choice.StopCost);
        Assert.Equal(11, choice.WaterSteps);
        Assert.Equal(37, choice.WalkCost);
        Assert.True(choice.FoodFirst);
        var bank = Advance(world, choice.WaterSteps);
        Assert.Equal(choice.ThirstAfterStop, bank.People[cai.Id].Thirst + 3);
        Assert.Equal("Drank", Advance(world, 1).People[cai.Id].Goal.Action);
    }

    [Fact]
    public void ChoosingFoodDoesNotGuaranteeWrenTheLastPear()
    {
        var world = new World(1425, rules: RuleSet.FoodAndWater);
        var contest = Advance(world, 153);
        var wren = contest.People.Single(p => p.Name == "Wren");
        var plan = Decision(contest, wren, 153);
        Assert.True(plan.MealChoice!.FoodFirst);
        Assert.Equal(1, plan.MealChoice.Portions);
        Assert.Equal("Missed out", wren.Goal.Action);
        Assert.Equal(plan.MealChoice.Hunger, wren.Hunger);
        Assert.Equal(0, contest.Patches[plan.PatchId!.Value].Portions);
        var winner = Assert.Single(contest.Events, e => e.Tick == 153 && e.PatchId == plan.PatchId && e.Kind == "Ate");
        Assert.Equal("Dina", contest.People[winner.PersonId].Name);
        Assert.Equal("Seeking water", Advance(world, 1).People[wren.Id].Goal.Action);
    }
}
