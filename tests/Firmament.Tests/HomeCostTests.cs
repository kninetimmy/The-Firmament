using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HomeCostTests
{
    private static readonly Cell Site = new(4, 4);
    private static readonly Cell East = new(5, 4);

    [Theory]
    [InlineData(Frontier.HoursPerYear - 1, 3, HomeMethod.Repair, 8)]
    [InlineData(Frontier.HoursPerYear, 3, HomeMethod.Build, 10)]
    [InlineData(Frontier.HoursPerYear, 1, HomeMethod.Salvage, 13)]
    public void AYearOfVacancyChangesWhichFrameIsWorthKeeping(int vacant, int branches, HomeMethod method, int hours)
    {
        const int hour = Frontier.HoursPerYear + 48;
        var world = new World(2326, rules: RuleSet.ModularHomes);
        var initial = world.Observe();
        var builder = initial.People[0] with
        {
            Home = Site,
            At = Site,
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Memory = [],
            Trail = [Site],
            Goal = new(Act.Rested, "Awake at home.", hour - 1),
            Lesson = new(2, null)
        };
        var former = initial.People[1] with { Home = East, At = East, Goal = new(Act.Died, "Died.", hour - vacant) };
        var own = new ShelterPlot(Site, [Corner.NW, Corner.NE], branches, false, []);
        var old = new ShelterPlot(East, [Corner.NW], 2, false,
            [new(PartKind.Post, Corner.NE, Corner.NE, 1, 12), new(PartKind.Beam, Corner.NW, Corner.NE, 1, 14)]);
        World.ReplayIndex.Resume(world, initial with
        {
            Tick = hour - 1,
            People = [builder, former],
            Shelters = [own, old],
            Fire = new(1, 6, 10, 4),
            Patches = [new(0, "Wild pears", new(4, 5), 4, 4, 12)]
        });

        world.Advance();
        var after = world.Observe();
        var plan = Assert.IsType<HomePlan>(after.Shelters![after.People[0].PlotId].Plan);
        Assert.Equal(method, plan.Method);
        Assert.Equal(hours, plan.EstimatedHours);
        Assert.DoesNotContain("at least 0", plan.Reason);
        Assert.True(own.Matches(after.Shelters[0] with { Plan = null }));
        Assert.True(old.Matches(after.Shelters[1] with { Plan = null }));
        Assert.Empty(after.Fellings!);
    }

    [Fact]
    public void ADeliveredPoleNeedsNoGatheringAndOnlyTheFirstCutNeedsAWedgeLesson()
    {
        var world = new World(2326, rules: RuleSet.ModularHomes);
        var builder = world.Observe().People[0] with { At = Site, Home = Site, Lesson = new(2, null) };
        var frame = new ShelterPlot(Site, [Corner.NW, Corner.NE], 0, true, []);

        // One hour to plan, three for earth, two to fit, four to fetch a pole
        // and five to fetch and fit next year's covering.
        var skilled = builder with { WedgeAt = 3 };
        Assert.Equal(15, world.HomeEstimate(frame, HomeMethod.Build, false, skilled).Hours);
        var novice = world.HomeEstimate(frame, HomeMethod.Build, false, builder);
        Assert.Equal(16, novice.Hours);
        Assert.Contains("5 h for next year's covering", novice.Costs);
        Assert.Equal(9, world.HomeEstimate(frame with { Branches = 2 }, HomeMethod.Build, false, builder).Hours);

        // One standing stem saves the outward and loaded steps, not the cut or delivery.
        var tree = new Cell(29, 19);
        var here = world.HomeEstimate(frame with { Site = tree }, HomeMethod.Build, false,
            skilled with { Home = tree, At = tree });
        Assert.Equal(13, here.Hours);
        Assert.Empty(world.Observe().Fellings!);
    }

    [Fact]
    public void AVisibleSpareCanCoverOneGapButAQuoteCannotTakeIt()
    {
        var world = new World(2326, rules: RuleSet.ModularHomes);
        var initial = world.Observe();
        var camp = new Camp(East, 1, 4, 20, 10, 72)
        {
            Shelter = new(East, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 1, 6), new(PartKind.Roof, Corner.NW, Corner.NE, 1, 8)]),
            Woodpile = [new(1, new(23, 20), 12), new(1, new(28, 20), 20)]
        };
        World.ReplayIndex.Resume(world, initial with { Tick = 24, Camps = [camp] });
        var builder = initial.People[0] with
        {
            At = Site,
            Home = Site,
            Sites = [new(East, 24, false)],
            Lesson = new(2, null),
            WedgeAt = 3
        };
        var frame = new ShelterPlot(Site, [Corner.NW, Corner.NE], 1, false, []);
        var near = world.HomeEstimate(frame, HomeMethod.Build, false, builder);
        var distant = world.HomeEstimate(frame, HomeMethod.Repair, false, builder with { At = new(3, 4) });
        Assert.Equal(12, near.Hours);
        Assert.Equal(16, distant.Hours);
        Assert.Equal(camp.Woodpile, Assert.Single(world.Observe().Camps!).Woodpile);
    }
}
