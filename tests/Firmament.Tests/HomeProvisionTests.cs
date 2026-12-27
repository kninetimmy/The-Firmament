using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HomeProvisionTests
{
    private static readonly Cell Home = new(15067, -7680);
    private static readonly Cell Bend = new(15064, -7680);

    // A scout won a meal three steps from an established household. Both
    // beds have water. The old plot is still reachable on the scout's trail.
    private static World AfterMeal(RuleSet rules, bool roof = true, int portions = 3, bool rival = false)
    {
        var world = new World(2326, rules: rules) { DecisionWorkers = 2 };
        var state = world.Observe();
        var walker = state.People[0] with
        {
            Home = Home,
            At = Bend,
            Hunger = 0,
            Thirst = 0,
            Fatigue = 3,
            Base = new(Home, 0, 10),
            Trek = new(100, Home, 0, null, null, 2),
            Goal = new(Act.Ate, "A meal at the bend.", 120, 1),
            KnownWells = [Home, Bend],
            Memory = [new(0, 1, 100), new(1, portions, 120)],
            Sites = [new(Home, 100, false) { Roofed = true }],
            Trail = [Home, new(15066, -7680), new(15065, -7680), Bend]
        };
        var visitor = state.People[1] with
        {
            Home = Bend,
            At = Bend,
            Trail = [Bend],
            Hunger = 60,
            Thirst = 0,
            Memory = [new(1, portions, 120)]
        };
        Person[] people = rival ? [walker, visitor] : [walker];
        var land = new Frontier(2326, true, true);
        var camp = new Camp(Home, 0, 10, 100, 5, 168)
        {
            Well = new(0, 9),
            Shelter = new(Home, [Corner.NW, Corner.NE], 0, false, roof
                ? [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 12), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 13)]
                : [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 12)])
        };
        World.ReplayIndex.Resume(world, state with
        {
            Tick = 120,
            Fire = new Hearth(0, 1, 5, 0),
            People = people,
            Shelters = people.Select(p => land.Bed(p.Home)).ToArray(),
            Camps = [camp, new(Bend, 0, 119, 119, 0, 168) { Well = new(0, 119), Shelter = land.Bed(Bend) }],
            Patches = [new(0, "Home pears", Home, 1, 1, 0), new(1, "Bend pears", Bend, portions, portions, 0)]
        });
        return world;
    }

    [Fact]
    public void AHouseholdCanFetchFoodInsteadOfMovingToTheOtherWell()
    {
        var earlier = AfterMeal(RuleSet.DaughterTowns);
        earlier.Advance();
        Assert.Equal(Bend, earlier.Observe().People[0].Base!.Site);

        var world = AfterMeal(RuleSet.HomeProvisions);
        world.Advance();
        var packed = world.Observe();
        Assert.Equal(2, packed.Patches[1].Portions);
        Assert.Equal(121, packed.People[0].Trek!.Food!.PackedAt);
        Assert.Contains(packed.Events, e => e.Code == Act.SoughtProvisions && e.Detail.Contains("3 steps"));
        var resumed = new World(2326, rules: packed.Level);
        World.ReplayIndex.Resume(resumed, packed);
        foreach (var run in new[] { world, resumed })
        {
            for (int i = 1; i <= 3; i++)
            {
                run.Advance();
                Assert.Equal(Bend.X + i, run.Observe().People[0].At.X);
            }
            var end = run.Observe();
            var meal = Assert.Single(end.Camps!.First(c => c.Site == Home).Reserve!);
            Assert.Equal(new Provision(1, 121, 124), meal.Food);
            Assert.Equal(10, end.People[0].Base!.Since);
            Assert.Null(end.People[0].Trek);
            Assert.Contains(end.Events, e => e.Code == Act.BroughtMeal && e.CampSite == Home);
            Assert.DoesNotContain(end.Events, e => e.Code == Act.Leave);
        }
    }

    [Fact]
    public void DiscoveringAFallenRoofOnReturnCostsTheWalk()
    {
        var world = AfterMeal(RuleSet.HomeProvisions, roof: false);
        for (int i = 0; i < 4; i++) world.Advance();
        var end = world.Observe();
        Assert.Contains(end.Events, e => e.Code == Act.PackedForHome);
        Assert.Contains(end.Events, e => e.Code == Act.AteRation && e.Tick == 124);
        Assert.Null(end.Camps![0].Reserve);
        Assert.Null(end.People[0].Trek);
    }

    [Fact]
    public void AMealClaimComesBeforePackingAndLeavesTheLastPortion()
    {
        var world = AfterMeal(RuleSet.HomeProvisions, portions: 2, rival: true);
        world.Advance();
        var view = world.Observe();
        Assert.Equal(Act.Ate, view.People[1].Goal.Code);
        Assert.Equal(Act.NoSurplus, view.People[0].Goal.Code);
        Assert.Null(view.People[0].Trek);
        Assert.Equal(1, view.Patches[1].Portions);
        Assert.DoesNotContain(view.Events, e => e.Code == Act.PackedForHome);
    }
}
