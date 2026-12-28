using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HerdMeatTests
{
    private const int Bela = 26, Esme = 29, Gale = 333;
    private static readonly Cell Site = new(-30912, -5710);

    // Branch at the same empty tree so earlier changes to farms and roads cannot decide the comparison.
    private static readonly Snapshot Before = DeepState.Control(2339, RuleSet.FoodTallies, 483).Observe();

    private static Snapshot AtPen() => Before with
    {
        Rules = RuleSet.TownCenters.Label(),
        People = [.. Before.People],
        Camps = [.. Before.Camps!],
        Patches = [.. Before.Patches]
    };

    private static World Resume(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        return world;
    }

    private static Camp Pen(Snapshot state) => state.Camps!.Single(c => c.Site == Site);

    [Fact]
    public void BelaStillHasToStalkAndCatchAWildGoat()
    {
        var world = DeepState.Control(2339, RuleSet.TownCenters, 6);
        var hunter = world.Observe().People[Bela];
        Assert.Equal(Act.Stalk, hunter.Goal.Code);
        world.Advance();
        var caught = world.Observe();
        Assert.Equal((Act.Hunted, 0), (caught.People[Bela].Goal.Code, caught.People[Bela].Hunger));
        Assert.Single(caught.Ecology!.Taken, take => take.Site == hunter.At && !take.Horse);
    }

    [Fact]
    public void BelaFeedsGaleFromTheHerdInsteadOfWalkingToAnEmptySighting()
    {
        var earlier = Resume(Before);
        earlier.Advance();
        var walk = earlier.Observe();
        Assert.Equal((Act.CheckFood, 40), (walk.People[Bela].Goal.Code, walk.People[Bela].Hunger));
        Assert.Equal(4, Pen(walk).Herd!.Count);
        Assert.DoesNotContain(walk.Events, e => e.Code == Act.ButcheredGoat);

        var world = Resume(AtPen());
        world.Advance();
        var meal = world.Observe();
        var entry = Assert.Single(meal.Events, e => e.Code == Act.ButcheredGoat && e.CampSite == Site);
        var herd = Pen(Before).Herd!;
        Assert.Equal((Bela, 484, herd.PatchId), (entry.PersonId, entry.Tick, entry.PatchId));
        Assert.True(World.IsSettlementEvent(entry));
        Assert.True(World.IsCampFoodEvent(entry.Code));
        Assert.Contains(Before.Events, e => e.CampSite == Site && e.Code == Act.KidBorn && e.Tick == herd.GrewAt);
        Assert.Contains(Before.Events, e => e.CampSite == Site && e.Code == Act.FedHerd &&
            e.PersonId == herd.KeeperId && e.Tick == herd.FedAt);
        Assert.Contains("kid joined the herd at hour 316", entry.Detail);
        Assert.Contains("Bela Reed fed the herd at hour 475", entry.Detail);
        Assert.Contains("milked at hour 478", entry.Detail);
        Assert.Contains("breeding pair", entry.Detail);
        Assert.Contains("third for Gale Reed", entry.Detail);
        Assert.Equal(herd with { Count = 3, ButcheredAt = 484 }, Pen(meal).Herd);
        Assert.Equal(Pen(Before).Uses + 1, Pen(meal).Uses);
        Assert.Null(Pen(meal).Reserve);
        Assert.Equal(walk.Ecology!.At(Site).Goats, meal.Ecology!.At(Site).Goats);
        Assert.Equal((Site, 0), (meal.People[Bela].At, meal.People[Bela].Hunger));
        Assert.Equal(Gale, meal.People[Bela].Goal.MealPartnerId);
        Assert.Equal(28, meal.People[Gale].Hunger);

        var resumed = Resume(meal);
        resumed.Advance();
        var fed = resumed.Observe();
        Assert.Equal(Act.Feed, fed.People[Bela].Goal.Code);
        Assert.Equal((Act.Fed, 9), (fed.People[Gale].Goal.Code, fed.People[Gale].Hunger));
        Assert.Equal(3, Pen(fed).Herd!.Count);
        Assert.DoesNotContain(fed.Events, e => e.Tick == 485 && e.Code == Act.KidBorn && e.CampSite == Site);
    }

    [Theory]
    [InlineData("breeding pair", Act.CheckFood)]
    [InlineData("feeding due", Act.CheckFood)]
    [InlineData("milk", Act.HerdMeal)]
    [InlineData("fruit", Act.SavedShare)]
    [InlineData("shelf", Act.CampShare)]
    public void AGoatIsNotTheFirstChoiceOrAnUnconditionalMeal(string change, Act expected)
    {
        var state = AtPen();
        int index = Array.FindIndex(state.Camps!, c => c.Site == Site);
        var camp = state.Camps![index];
        var herd = camp.Herd!;
        switch (change)
        {
            case "breeding pair": herd = herd with { Count = 2, GrewAt = 483 }; break;
            case "feeding due": herd = herd with { FedAt = 466 }; break;
            case "milk": herd = herd with { MilkedAt = 472 }; break;
            case "fruit": state.Patches[herd.PatchId] = state.Patches[herd.PatchId] with { Portions = 6 }; break;
            case "shelf": camp = camp with { Reserve = [new(Bela, new(herd.PatchId, 483, 483))] }; break;
            default: throw new ArgumentOutOfRangeException(nameof(change));
        }
        state.Camps[index] = camp with { Herd = herd };
        var world = Resume(state);
        world.Advance();
        var next = world.Observe();
        Assert.Equal(expected, next.People[Bela].Goal.Code);
        Assert.Equal(herd.Count, Pen(next).Herd!.Count);
        Assert.DoesNotContain(next.Events, e => e.Code == Act.ButcheredGoat && e.CampSite == Site);
    }

    [Fact]
    public void AReturningTraderCanFinishTheTripBeforeChoosingFromHomeStores()
    {
        var state = AtPen();
        int index = Array.FindIndex(state.Camps!, c => c.Site == Site);
        var camp = state.Camps![index];
        var store = new CampPortion(Bela, new(camp.Herd!.PatchId, 483, 483));
        state.Camps[index] = camp with { Reserve = [store] };
        var origin = Site with { X = Site.X - 1 };
        var route = new Road(Bela, 400, [origin, Site]);
        var trip = new Caravan("Returning to my roof.", [Site, origin], [], Drinks: 3);
        state.People[Bela] = state.People[Bela] with
        {
            Thirst = 0,
            Fatigue = 0,
            Road = route,
            Trek = new Trek(470, Site, Bela, null, null, 0)
            {
                Caravan = trip with { Trade = new TradeJourney(1, Returning: true) }
            }
        };
        var world = Resume(state);
        world.Advance();
        var arrival = world.Observe();
        Assert.Equal(Act.ReturnedFromTrade, arrival.People[Bela].Goal.Code);
        Assert.Equal(4, Pen(arrival).Herd!.Count);
        Assert.DoesNotContain(arrival.Events, e => e.Tick == 484 && e.Code == Act.ButcheredGoat && e.PersonId == Bela);
    }

    [Fact]
    public void TwoHungryResidentsCanOnlyUseThePenOnceThisHour()
    {
        var state = AtPen();
        state.People[Esme] = state.People[Esme] with { Hunger = World.Hungry - 1 };
        var world = Resume(state);
        world.Advance();
        var next = world.Observe();
        var meal = Assert.Single(next.Events, e => e.Code == Act.ButcheredGoat && e.CampSite == Site);
        Assert.Equal(Bela, meal.PersonId);
        Assert.Equal(World.Hungry, next.People[Esme].Hunger);
        Assert.Equal(3, Pen(next).Herd!.Count);
    }

    [Fact]
    public void AStarvingAdultKeepsThePairButCannotSpareAThird()
    {
        var state = AtPen();
        int index = Array.FindIndex(state.Camps!, c => c.Site == Site);
        var camp = state.Camps![index];
        state.Camps[index] = camp with { Herd = camp.Herd! with { Count = 3, GrewAt = 475 } };
        state.People[Bela] = state.People[Bela] with { Hunger = 99 };
        var world = Resume(state);
        world.Advance();
        var next = world.Observe();
        Assert.Equal(2, Pen(next).Herd!.Count);
        var adult = next.People[Bela];
        Assert.Equal((Act.ButcheredGoat, 40), (adult.Goal.Code, adult.Hunger));
        Assert.Null(adult.Goal.MealPartnerId);
        Assert.Equal(28, next.People[Gale].Hunger);
    }

    [Fact]
    public void ACheckpointCannotClaimTheNextHoursGoat()
    {
        var state = AtPen();
        int index = Array.FindIndex(state.Camps!, c => c.Site == Site);
        var camp = state.Camps![index];
        state.Camps[index] = camp with { Herd = camp.Herd! with { Count = 3, ButcheredAt = 484 } };
        Assert.Throws<InvalidDataException>(() => Resume(state));
    }
}
