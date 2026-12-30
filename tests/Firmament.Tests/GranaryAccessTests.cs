using Firmament.Core;
using Xunit;
using static Firmament.Tests.HouseholdCraftTests;

namespace Firmament.Tests;

public class GranaryAccessTests
{
    // At hour 531 the first portion has one hour left. There is no proposal or rack.
    private static Snapshot Bin(RuleSet rules)
    {
        var state = CampAt(rules);
        var camp = state.Camps![0];
        state.Camps[0] = camp with
        {
            Reserve = null,
            Woodpile = null,
            Granary = new(0, 470, new(0, camp.Site, 460),
                [new(0, new(0, 484, 484)), new(0, new(0, 520, 520))])
        };
        state.People[0] = state.People[0] with { Drying = new(2, 480) };
        return state;
    }

    [Fact]
    public void AResidentCanDryOnePortionInItsLastFreshHour()
    {
        var before = Bin(RuleSet.GranaryAccess);
        var food = before.Camps![0].Granary!.Stock[0];
        Assert.Equal(532, food.Food.SpoilsAt);
        var after = Next(before);
        var work = Assert.Single(after.Events, e => e.Code == Act.DriedRation);
        Assert.Equal(531, work.Tick);
        Assert.Equal(0, work.PersonId);
        Assert.Equal(before.Camps[0].Site, work.CampSite);
        Assert.Equal(3, after.People[0].Drying!.Practice);
        var stock = after.Camps![0].Granary!.Stock;
        Assert.Equal(2, stock.Count);
        Assert.Equal(before.Camps[0].Granary!.Stock[1], stock[0]);
        Assert.Equal(food with { Food = food.Food with { DriedAt = 531 } }, stock[1]);
        Assert.Equal(484 + Provision.DriedHours, stock[1].Food.SpoilsAt);
        Assert.Equal(stock, Next(after).Camps![0].Granary!.Stock);
    }

    [Fact]
    public void DryingDoesNotResetTheClockOnAnAlreadyDriedRation()
    {
        var before = Bin(RuleSet.GranaryAccess);
        var camp = before.Camps![0];
        var dried = new CampPortion(0, new(0, 196, 196) { DriedAt = 197 });
        before.Camps[0] = camp with { Granary = camp.Granary! with { Stock = [dried] } };
        var last = Next(before);
        Assert.Equal(dried, Assert.Single(last.Camps![0].Granary!.Stock));
        var expired = Next(last);
        Assert.Empty(expired.Camps![0].Granary!.Stock);
        Assert.Single(expired.Events, e => e.Code == Act.LostGranaryFood && e.Tick == 532);
    }

    [Theory]
    [InlineData(RuleSet.ChildRelief, true)]
    [InlineData(RuleSet.GranaryAccess, false)]
    public void AnUnpreservedPortionStillExpiresOnSchedule(RuleSet rules, bool skilled)
    {
        var state = Bin(rules);
        if (!skilled) state.People[0] = state.People[0] with { Drying = null };
        var expired = Next(Next(state));
        Assert.DoesNotContain(expired.Events, e => e.Code == Act.DriedRation);
        Assert.Single(expired.Events, e => e.Code == Act.LostGranaryFood && e.Tick == 532);
    }

    [Fact]
    public void AMealDueNowTakesPriorityOverPreservingIt()
    {
        var state = Bin(RuleSet.GranaryAccess);
        state.People[0] = state.People[0] with { Hunger = World.Hungry - 1 };
        var after = Next(state);
        Assert.Equal(Act.GranaryMeal, after.People[0].Goal.Code);
        Assert.Equal(0, after.People[0].Hunger);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.DriedRation);
        Assert.Equal(520, Assert.Single(after.Camps![0].Granary!.Stock).Food.PackedAt);
    }
}
