using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HomeChoiceTests
{
    private const int DecisionHour = Frontier.HoursPerYear + 120;
    private static readonly HomePiece Footing = new(Corner.NW, Corner.NE, 1, 6, "Tamped earth", 1);
    private static readonly ShelterPart Beam = new(PartKind.Beam, Corner.NW, Corner.NE, 1, 14);

    private static Snapshot Decide(int vacantHours, int branches)
    {
        var world = new World(2339, rules: RuleSet.ModularHomes);
        var initial = world.Observe();
        var home = initial.People[0].Home;
        var next = initial.People[1].Home;
        var builder = initial.People[0] with
        {
            At = home,
            Hunger = 0,
            Thirst = 0,
            Fatigue = 21,
            Trail = [home, next],
            Lesson = new(20, null),
            Goal = new(Act.AtCover, "Awake under the trees.", DecisionHour - 1)
        };
        var former = initial.People[1] with
        {
            Goal = new(Act.Starved, "Died of hunger.", DecisionHour - vacantHours)
        };
        var frame = new ShelterPlot(next, [], 1, false,
            [new(PartKind.Post, Corner.NW, Corner.NW, 1, 10), new(PartKind.Post, Corner.NE, Corner.NE, 1, 12), Beam])
        {
            Plan = new(HomeMethod.Build, 1, 5, Corner.SW, Corner.NW, null, 14, "Door on the west side.",
                Footing, new(Corner.NW, Corner.NE, 1, 7, "Rammed earth", 1),
                new(Corner.SW, Corner.NW, 1, 8, "Open passage", 1))
        };
        World.ReplayIndex.Resume(world, initial with
        {
            Tick = DecisionHour - 1,
            Fire = new(0, 1, 5, 0), // The founding lightning strike has already burned out.
            People = [builder, former],
            Shelters = [new(home, [Corner.NW, Corner.NE], branches, false, []), frame]
        });
        // Follow the decision through the first chance to replace a sound beam's covering.
        for (int i = 0; i < 4; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void OneHourShortOfAYearTheNewResidentKeepsTheBeamAndRepairsTheRoof()
    {
        var after = Decide(Frontier.HoursPerYear - 1, branches: 0);
        Assert.Equal(new HomeClaim(1, 1, DecisionHour), after.People[0].Claim);
        var bed = after.Shelters![1];
        Assert.Equal(HomeMethod.Repair, bed.Plan!.Method);
        Assert.Contains(Beam, bed.Parts);
        Assert.True(bed.Covered);
        Assert.Equal(Act.Repaired, after.People[0].Goal.Code);
    }

    [Fact]
    public void AfterAYearTheNewResidentDismantlesTheBeamButKeepsTheFooting()
    {
        var after = Decide(Frontier.HoursPerYear, branches: 0);
        Assert.Equal(new HomeClaim(1, 1, DecisionHour), after.People[0].Claim);
        var bed = after.Shelters![1];
        Assert.Equal(HomeMethod.Salvage, bed.Plan!.Method);
        Assert.Equal(Footing, bed.Plan.Foundation);
        Assert.Contains("Build at", bed.Plan.Reason);
        Assert.DoesNotContain(Beam, bed.Parts);
        Assert.Single(after.Events, e => e.PersonId == 0 && e.Code == Act.Dismantled);
    }

    [Fact]
    public void EnoughWoodAtHomeMakesBuildingCheaperThanSalvagingTheSameFrame()
    {
        var after = Decide(Frontier.HoursPerYear, branches: 3);
        Assert.Null(after.People[0].Claim);
        var plan = Assert.IsType<HomePlan>(after.Shelters![0].Plan);
        Assert.Equal(HomeMethod.Build, plan.Method);
        Assert.Equal(0, plan.Foundation!.BuilderId);
        Assert.Contains("Salvage at", plan.Reason);
        Assert.Contains(Beam, after.Shelters[1].Parts);
        Assert.Equal(1, after.Shelters[1].Plan!.BuilderId);
    }
}
