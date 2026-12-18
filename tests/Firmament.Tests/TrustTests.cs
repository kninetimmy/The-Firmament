using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class TrustTests
{
    [Fact]
    public void DaraRemembersTheKeeperWhoRefusedHerAndEatsFromTheTreeInstead()
    {
        var world = new World(1406, rules: RuleSet.Trust);
        var control = new World(1406, rules: RuleSet.FoodAndWater);
        for (int i = 0; i < 320; i++) world.Advance();
        var denied = world.Observe();
        var dara = denied.People.Single(p => p.Name == "Dara");
        var cora = denied.People.Single(p => p.Name == "Cora");
        var refusal = Assert.Single(dara.Encounters!, m => m.OtherId == cora.Id);
        Assert.True(refusal.Refused);
        Assert.Equal(320, refusal.Tick);
        Assert.Equal("Claim refused", dara.Goal.Action);
        Assert.DoesNotContain(denied.People.Where(p => p.Id != dara.Id),
            p => p.Encounters?.Contains(refusal) == true);
        var reopened = World.Restore(denied);
        dara.Encounters![^1] = refusal with { Refused = false };
        Assert.Throws<InvalidDataException>(() => World.Restore(denied));
        for (int i = 320; i < 361; i++)
        {
            world.Advance();
            reopened.Advance();
        }
        for (int i = 0; i < 361; i++) control.Advance();
        var after = reopened.Observe();
        var reason = Assert.Single(after.Events, e => e.Tick == 361 && e.Kind == "Passed up the reserve");
        Assert.Equal(dara.Id, reason.PersonId);
        Assert.Equal(new[] { "Saw", "Passed up the reserve", "Ate" },
            after.Events.Where(e => e.Tick == 361 && e.PersonId == dara.Id).Select(e => e.Kind));
        Assert.Contains("Cora denied my request for food at hour 320", reason.Detail);
        Assert.Equal("Ate", after.People[dara.Id].Goal.Action);
        Assert.Equal(0, after.People[dara.Id].Hunger);
        Assert.Equal("Claim refused", control.Observe().People[dara.Id].Goal.Action);
        Assert.Null(control.Observe().People[dara.Id].Encounters);
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(after));
    }

    [Fact]
    public void RaeReciprocatesAnActualMealAndQuinRemembersTheHandoff()
    {
        var world = new World(1405, rules: RuleSet.Trust);
        for (int i = 0; i < 367; i++) world.Advance();
        var state = world.Observe();
        var rae = state.People.Single(p => p.Name == "Rae");
        var quin = state.People.Single(p => p.Name == "Quin");
        Assert.Contains(rae.Encounters!, e => e.OtherId == quin.Id && e.Tick == 208 && !e.Refused);
        Assert.Contains(state.Events, e => e.Kind == "Returned a favor" && e.PersonId == rae.Id &&
            e.Tick == 367 && e.Detail.Contains("hour 208"));
        Assert.Equal(quin.Id, rae.Goal.MealPartnerId);
        world.Advance();
        Assert.Contains(world.Observe().People[quin.Id].Encounters!,
            e => e.OtherId == rae.Id && e.Tick == 368 && !e.Refused);
    }
}
