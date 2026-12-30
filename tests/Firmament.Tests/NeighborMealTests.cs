using System.Reflection;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class NeighborMealTests
{
    private const int Giver = 0, Parent = 1, Other = 2, Own = 3, Neighbor = 4, OtherChild = 5;
    private static readonly Cell Site = new(-50, 20);
    private static readonly Cell NextDoor = new(-49, 20);

    [Fact]
    public void OrenFeedsIndraAfterReopeningAndTaviCanStillTakeOverCare()
    {
        var world = new World(1429, rules: RuleSet.NeighborMeals);
        for (int i = 0; i < 730; i++) world.Advance();
        var saved = world.Observe();
        var oren = saved.People.Single(p => p.Name == "Oren Reed");
        var indra = saved.People.Single(p => p.Name == "Indra");
        Assert.Equal(Act.SavedForNeighbor, oren.Goal.Code);
        Assert.Equal(indra.Id, oren.Goal.MealPartnerId);
        Assert.Equal(73, indra.Hunger); // Hunger rises once more before the handoff.

        var resumed = World.Restore(saved);
        resumed.Advance();
        world.Advance();
        var fed = resumed.Observe();
        Assert.Equal(world.Observe().Events, fed.Events);
        Assert.Equal(54, fed.People[indra.Id].Hunger);
        Assert.Null(fed.People[indra.Id].Caregiver);
        Assert.Equal(oren.Id, fed.People[indra.Id].Goal.MealPartnerId);
        for (int i = 731; i < 736; i++) resumed.Advance();
        var later = resumed.Observe();
        var tavi = later.People.Single(p => p.Name == "Tavi Pike");
        Assert.Equal(new Caregiver(tavi.Id, 736), later.People[indra.Id].Caregiver);
    }

    [Fact]
    public void OneCampPortionFeedsOnlyTheNamedChildNextHourWithoutAdoption()
    {
        var world = AtCamp();
        var people = Field<Person[]>(world, "people");
        people[Other] = people[Parent] with { Id = Other, Name = people[Other].Name };
        people[OtherChild] = people[Neighbor] with { Id = OtherChild, Name = people[OtherChild].Name, ParentId = Other };
        world.Advance();
        var saved = world.Observe();
        Assert.Null(saved.Camps!.Single(c => c.Site == Site).Reserve);
        Assert.Equal(7, saved.People[Giver].Hunger); // 47 less two thirds.
        Assert.Equal(61, saved.People[Neighbor].Hunger);
        Assert.Equal(Act.WithoutCare, saved.People[Neighbor].Goal.Code);
        Assert.Equal(Neighbor, saved.People[Giver].Goal.MealPartnerId);

        world.Advance();
        var fed = world.Observe();
        var child = fed.People[Neighbor];
        Assert.Equal(41, child.Hunger);
        Assert.Equal(NextDoor, child.At);
        Assert.Equal(Parent, child.ParentId);
        Assert.Null(child.Caregiver);
        Assert.Equal(9, fed.People[Own].Hunger);
        Assert.Equal(Act.InCare, fed.People[Own].Goal.Code);
        Assert.Equal(61, fed.People[OtherChild].Hunger);
        Assert.Equal(Act.WithoutCare, fed.People[OtherChild].Goal.Code);
        Assert.Equal(Act.FedNeighbor, fed.People[Giver].Goal.Code);
        Assert.Equal(Act.ReceivedNeighborShare, child.Goal.Code);

        void Witness(int hour, int person, Act code, int other)
        {
            var entry = Assert.Single(fed.Events, e => e.Tick == hour && e.Code == code);
            Assert.Equal(person, entry.PersonId);
            Assert.Equal(other, entry.MealPartnerId);
            Assert.Equal(2, entry.PatchId);
            Assert.Equal(Site, entry.CampSite);
        }
        Witness(4, Giver, Act.SavedForNeighbor, Neighbor);
        Witness(5, Giver, Act.FedNeighbor, Neighbor);
        Witness(5, Neighbor, Act.ReceivedNeighborShare, Giver);

        world.Advance();
        Assert.Equal(Act.WithoutCare, world.Observe().People[Neighbor].Goal.Code);
    }

    [Theory]
    [InlineData(RuleSet.Livelihoods, 60, 1, 1)]
    [InlineData(RuleSet.NeighborMeals, 38, 1, 1)]
    [InlineData(RuleSet.NeighborMeals, 60, 2, 1)]
    [InlineData(RuleSet.NeighborMeals, 60, 1, 22)]
    public void AFullMealIsKeptWhenSharingIsUnavailable(RuleSet rules, int hunger, int steps, int fatigue)
    {
        var world = AtCamp(rules);
        var people = Field<Person[]>(world, "people");
        people[Giver] = people[Giver] with { Fatigue = fatigue };
        people[Neighbor] = people[Neighbor] with { Hunger = hunger, At = new(Site.X + steps, Site.Y) };
        world.Advance();
        var saved = world.Observe();
        Assert.Equal(Act.CampMeal, saved.People[Giver].Goal.Code);
        Assert.Equal(0, saved.People[Giver].Hunger);
        Assert.DoesNotContain(saved.Events, e => e.Code == Act.SavedForNeighbor);
    }

    [Fact]
    public void AChildReachingTwentyDuringTheWageMealGetsTheirThird()
    {
        var world = AtCamp();
        var people = Field<Person[]>(world, "people");
        people[Own] = people[Own] with { Hunger = 19 };
        people[Giver] = people[Giver] with
        {
            Hunger = 24,
            Goal = new(Act.PreservedStock, "Dried fruit for the camp.", 3),
            Wage = new(Other, new(2, 1, 1))
        };
        world.Advance();
        var meal = world.Observe();
        Assert.Equal(20, meal.People[Own].Hunger);
        Assert.Equal(Act.CampShare, meal.People[Giver].Goal.Code);
        Assert.Null(meal.People[Giver].Wage);
        Assert.Single(meal.Camps!.Single(c => c.Site == Site).Reserve!);
        world.Advance();
        Assert.Equal(Act.Fed, world.Observe().People[Own].Goal.Code);
    }

    [Fact]
    public void AThirdDueToTheGiversOwnChildComesFirst()
    {
        var world = AtCamp();
        var people = Field<Person[]>(world, "people");
        people[Own] = people[Own] with { Hunger = 19 };
        world.Advance();
        Assert.Equal(Act.CampShare, world.Observe().People[Giver].Goal.Code);
        world.Advance();
        var fed = world.Observe();
        Assert.Equal(0, fed.People[Own].Hunger);
        Assert.Equal(61, fed.People[Neighbor].Hunger);
        Assert.Equal(Act.Fed, fed.People[Own].Goal.Code);
    }

    [Fact]
    public void TwoWinningResidentsCannotBothPromiseTheSameChildAThird()
    {
        var world = AtCamp();
        var people = Field<Person[]>(world, "people");
        people[Other] = people[Giver] with { Id = Other, Name = people[Other].Name };
        people[OtherChild] = people[Own] with { Id = OtherChild, Name = people[OtherChild].Name, ParentId = Other };
        var camps = Field<List<Camp>>(world, "camps");
        var index = camps.FindIndex(c => c.Site == Site);
        camps[index] = camps[index] with { Reserve = [new(Giver, new(2, 2, 2)), new(Other, new(2, 3, 3))] };
        world.Advance();
        world.Advance();
        var fed = world.Observe();
        Assert.Single(fed.Events, e => e.Code == Act.SavedForNeighbor);
        Assert.Single(fed.Events, e => e.Code == Act.FedNeighbor);
        Assert.Single(fed.Events, e => e.Code == Act.ReceivedNeighborShare);
        Assert.Equal(41, fed.People[Neighbor].Hunger);
    }

    [Theory]
    [InlineData(RuleSet.NeighborMeals, false)]
    [InlineData(RuleSet.FoundingReserves, false)]
    [InlineData(RuleSet.ChildRelief, true)]
    public void AValidPendingMealTakesPriorityOverPickupOnlyWithChildRelief(RuleSet rules, bool feeds)
    {
        var world = AtCamp(rules);
        world.Advance();
        var people = Field<Person[]>(world, "people");
        people[Other] = people[Other] with
        {
            At = NextDoor,
            Home = NextDoor,
            Claim = null,
            Trail = [NextDoor],
            Hunger = 1,
            Thirst = 1,
            Fatigue = 1,
            Goal = new(Act.Rested, "Awake.", 4)
        };
        world.Advance();
        var saved = world.Observe();
        Assert.Contains(saved.Events, e => e.Code == Act.SavedForNeighbor);
        if (feeds)
        {
            Assert.Null(saved.People[Neighbor].Caregiver);
            Assert.Equal(41, saved.People[Neighbor].Hunger);
            Assert.Equal(Act.FedNeighbor, saved.People[Giver].Goal.Code);
            Assert.Equal(Act.ReceivedNeighborShare, saved.People[Neighbor].Goal.Code);
        }
        else
        {
            Assert.Equal(new Caregiver(Other, 5), saved.People[Neighbor].Caregiver);
            Assert.Equal(61, saved.People[Neighbor].Hunger);
            Assert.DoesNotContain(saved.Events, e => e.Code is Act.FedNeighbor or Act.ReceivedNeighborShare);
        }
    }

    [Theory]
    [InlineData(RuleSet.FoundingReserves)]
    [InlineData(RuleSet.ChildRelief)]
    public void AResidentCanStillShareTheDriedMealTheyAlreadyWon(RuleSet rules)
    {
        var world = AtCamp(rules);
        SetReserve(world, new CampPortion(Giver, new(2, 1, 1) { DriedAt = 2 }));
        world.Advance();
        Assert.Equal(Act.SavedForNeighbor, world.Observe().People[Giver].Goal.Code);
        world.Advance();
        var fed = world.Observe();
        Assert.Equal(Act.ReceivedNeighborShare, fed.People[Neighbor].Goal.Code);
        Assert.Null(fed.Camps!.Single(c => c.Site == Site).Reserve);
    }

    [Fact]
    public void ASpareCampPortionFeedsOneOrphanWithoutChangingCareAfterReplay()
    {
        var world = AtCamp(RuleSet.ChildRelief);
        var people = Field<Person[]>(world, "people");
        people[Giver] = people[Giver] with { Hunger = 12 };
        people[Other] = people[Parent] with { Id = Other, Name = people[Other].Name };
        people[Neighbor] = people[Neighbor] with { Caregiver = new(Other, 2) };
        people[OtherChild] = people[Neighbor] with { Id = OtherChild, Name = people[OtherChild].Name, Caregiver = null };
        var meal = new CampPortion(Giver, new(2, 1, 1));
        var left = new CampPortion(Giver, new(2, 2, 2));
        var later = new CampPortion(Giver, new(2, 3, 3));
        SetReserve(world, meal, left, later);
        var start = world.Observe();
        var reopened = new World(start.Seed, rules: start.Level) { DecisionWorkers = 4, CampSightingGroups = 4 };
        World.ReplayIndex.Resume(reopened, start);
        DeepState.SameAhead(world, reopened, 1);

        var fed = world.Observe();
        Assert.Equal(new[] { left, later }, fed.Camps!.Single(c => c.Site == Site).Reserve);
        Assert.Equal(new Caregiver(Other, 2), fed.People[Neighbor].Caregiver);
        Assert.Equal(Parent, fed.People[Neighbor].ParentId);
        Assert.Equal(41, fed.People[Neighbor].Hunger);
        Assert.Equal(61, fed.People[OtherChild].Hunger);
        Assert.Equal(9, fed.People[Own].Hunger);
        Assert.Equal(Site, fed.People[Giver].At);
        Assert.Equal(NextDoor, fed.People[Neighbor].At);
        Assert.Equal(Act.FedNeighbor, fed.People[Giver].Goal.Code);
        Assert.Equal(Act.ReceivedNeighborShare, fed.People[Neighbor].Goal.Code);
        var gift = Assert.Single(fed.Events, e => e.Code == Act.FedNeighbor);
        var delivery = Assert.Single(fed.Events, e => e.Code == Act.ReceivedNeighborShare);
        Assert.Equal((Giver, Neighbor, 2, Site), (gift.PersonId, gift.MealPartnerId, gift.PatchId, gift.CampSite));
        Assert.Equal((Neighbor, Giver, 2, Site), (delivery.PersonId, delivery.MealPartnerId, delivery.PatchId, delivery.CampSite));
        Assert.DoesNotContain(fed.Events, e => e.Code is Act.SavedForNeighbor or Act.NewCare);
    }

    [Theory]
    [InlineData("older rules")]
    [InlineData("last portion")]
    [InlineData("other contributor")]
    [InlineData("dried food")]
    [InlineData("hungry dependent")]
    [InlineData("paid work")]
    [InlineData("blocked bridge")]
    public void OrdinaryAdoptionStillHappensWithoutSuitableSpareFood(string reason)
    {
        var world = AtCamp(reason == "older rules" ? RuleSet.FoundingReserves : RuleSet.ChildRelief);
        var people = Field<Person[]>(world, "people");
        people[Giver] = people[Giver] with { Hunger = 12 };
        people[Other] = people[Other] with
        {
            At = NextDoor,
            Trail = [NextDoor],
            Hunger = 1,
            Thirst = 1,
            Fatigue = 1,
            Goal = new(Act.Rested, "Awake.", 3)
        };
        var portion = new CampPortion(Giver, new(2, 2, 2));
        SetReserve(world, portion, portion with { Food = new(2, 3, 3) });
        switch (reason)
        {
            case "last portion":
                SetReserve(world, portion);
                break;
            case "other contributor":
                SetReserve(world, portion, new(Other, new(2, 3, 3)));
                break;
            case "dried food":
                var dried = portion with { Food = portion.Food with { DriedAt = 3 } };
                SetReserve(world, dried, dried);
                break;
            case "hungry dependent":
                people[Own] = people[Own] with { Hunger = 19 };
                break;
            case "paid work":
                people[Giver] = people[Giver] with { Wage = portion };
                break;
            case "blocked bridge":
                people[Giver] = people[Giver] with
                {
                    KnownBridges = [new(new(NextDoor.X, NextDoor.Y - 1), NextDoor, new(NextDoor.X, NextDoor.Y + 1))]
                };
                break;
        }
        world.Advance();
        var after = world.Observe();
        Assert.Equal(new Caregiver(Other, 4), after.People[Neighbor].Caregiver);
        Assert.DoesNotContain(after.Events, e => e.Code is Act.FedNeighbor or Act.ReceivedNeighborShare);
    }

    [Theory]
    [InlineData(74, true)]
    [InlineData(75, false)]
    public void ARealSparePortionCanReachAChildOnTheirLastLivingHour(int hour, bool survives)
    {
        var world = AtCamp(RuleSet.ChildRelief, hour);
        var people = Field<Person[]>(world, "people");
        people[Giver] = people[Giver] with { Hunger = 12 };
        people[Neighbor] = people[Neighbor] with { Hunger = 100, Goal = new(Act.OutOfLeads, "Too hungry to walk.", 4) };
        SetReserve(world, new(Giver, new(2, hour - 1, hour - 1)), new(Giver, new(2, hour, hour)));

        world.Advance();
        var child = world.Observe().People[Neighbor];
        Assert.Equal(survives ? Act.ReceivedNeighborShare : Act.Starved, child.Goal.Code);
        Assert.Equal(survives ? 80 : 100, child.Hunger);
        if (survives)
        {
            world.Advance();
            Assert.False(world.Observe().People[Neighbor].Dead);
        }
        else
        {
            Assert.DoesNotContain(world.Observe().Events, e => e.Code is Act.FedNeighbor or Act.ReceivedNeighborShare);
        }
    }

    [Fact]
    public void AReservationCannotRestartTheClockOrFeedAChildWhoDiesBeforeDelivery()
    {
        var world = AtCamp(hour: 74);
        var people = Field<Person[]>(world, "people");
        people[Neighbor] = people[Neighbor] with { Hunger = 100, Goal = new(Act.OutOfLeads, "Too hungry to walk.", 4) };
        world.Advance();
        Assert.Equal(Act.SavedForNeighbor, people[Giver].Goal.Code);
        Assert.Equal(4, people[Neighbor].Goal.Since);
        world.Advance();
        var saved = world.Observe();
        Assert.Equal(Act.Starved, saved.People[Neighbor].Goal.Code);
        Assert.DoesNotContain(saved.Events, e => e.Code is Act.FedNeighbor or Act.ReceivedNeighborShare);
    }

    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static void SetReserve(World world, params CampPortion[] portions)
    {
        var camps = Field<List<Camp>>(world, "camps");
        int at = camps.FindIndex(c => c.Site == Site);
        camps[at] = camps[at] with { Reserve = portions };
    }

    private static World AtCamp(RuleSet rules = RuleSet.NeighborMeals, int hour = 3)
    {
        var world = new World(1421, rules: rules);
        for (int i = 0; i < hour; i++) world.Advance();
        var people = Field<Person[]>(world, "people");
        var camps = Field<List<Camp>>(world, "camps");
        camps.Add(new(Site, Giver, 1, hour, 2, 168)
        {
            Shelter = new(Site, [Corner.NW, Corner.NE], 2, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, Giver, 1), new(PartKind.Roof, Corner.NW, Corner.NE, Giver, 1)]),
            Reserve = [new(Giver, new(2, hour, hour))]
        });

        Person Here(int id, Cell at, int hunger, Act action) => new(id, people[id].Name, people[id].Home,
            at, hunger, 1, 1, [new(2, 1, hour)], new(action, action.ToString(), hour), 0)
        {
            BornAt = people[id].BornAt,
            Pursuit = people[id].Pursuit,
            Trail = [Site, NextDoor]
        };
        people[Giver] = Here(Giver, Site, 46, Act.Rested) with { Base = new(Site, 2, 1) };
        people[Parent] = Here(Parent, NextDoor, 100, Act.Starved);
        people[Own] = Here(Own, Site, 8, Act.InCare) with { BornAt = 1, ParentId = Giver };
        people[Neighbor] = Here(Neighbor, NextDoor, 60, Act.WithoutCare) with { BornAt = 1, ParentId = Parent };
        return world;
    }
}
