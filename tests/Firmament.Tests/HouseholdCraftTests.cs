using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class HouseholdCraftTests
{
    // A riverside camp with one experienced potter and two portions of her own fruit.
    private static readonly Cell Site = new(15088, -7628);

    internal static Snapshot CampAt(RuleSet rules)
    {
        var start = new World(2326, rules: rules).Observe();
        var potter = start.People[0] with
        {
            At = Site,
            Home = Site,
            Base = new(Site, 0, 4),
            Trail = [Site],
            Hunger = 29,
            Thirst = 0,
            Fatigue = 0,
            LastPotFiredAt = 101,
            Pursuit = new(Ambition.Provide, 0),
            Memory = [new(0, 6, 530)],
            Goal = new(Act.StockedCamp, "Stored fruit.", 530)
        };
        var bed = new ShelterPlot(Site, [Corner.NW, Corner.NE], 2, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 6)]);
        var camp = new Camp(Site, 0, 4, 530, 8, 168)
        {
            Shelter = bed,
            Reserve = [new(0, new(0, 529, 529)), new(0, new(0, 530, 530))],
            Woodpile = [new(0, Site, 504), new(0, Site, 525)]
        };
        return start with
        {
            Tick = 530,
            People = [potter],
            Shelters = [bed],
            Camps = [camp],
            Patches = [new(0, "Wild pears", Site, 6, 6, 12)],
            Fire = new(0, 3, 7, 2),
            Events = []
        };
    }

    internal static Snapshot Next(Snapshot state)
    {
        var world = new World(state.Seed, rules: state.Level);
        World.ReplayIndex.Resume(world, state);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void AHouseholdCanPrepareItsOwnPitWithoutPayingItself()
    {
        var before = CampAt(RuleSet.HouseholdCrafts);
        var after = Next(before);
        var pit = Assert.IsType<PotteryWorkshop>(after.Camps![0].Workshop);
        Assert.Equal((0, 531, 101), (pit.BuilderId, pit.BuiltAt, pit.PracticeAt));
        Assert.Equal(before.Camps![0].Reserve, after.Camps[0].Reserve);
        Assert.Null(after.People[0].Wage);
        Assert.Equal(Act.OpenedWorkshop, after.People[0].Goal.Code);
        var onePole = before.Camps[0] with { Woodpile = [before.Camps[0].Woodpile![0]] };
        Assert.Null(Next(before with { Camps = [onePole] }).Camps![0].Workshop);
        Assert.Null(Next(CampAt(RuleSet.SettlementStreets)).Camps![0].Workshop);
    }

    [Fact]
    public void KeepingAnExistingPitCostsTimeButLeavesTheRepairPole()
    {
        var before = CampAt(RuleSet.HouseholdCrafts);
        var camp = before.Camps![0];
        var pot = new ClayPot(0, Site, 99, 101, camp.Woodpile![1], 529, camp.Reserve![0]);
        var stocked = camp with { Pot = pot, Reserve = [camp.Reserve[1]], Woodpile = [camp.Woodpile[0]] };
        var after = Next(before with { Camps = [stocked] });
        Assert.Equal(Act.OpenedWorkshop, after.People[0].Goal.Code);
        Assert.Equal(stocked.Woodpile, after.Camps![0].Woodpile);
        Assert.Equal(pot, after.Camps[0].Pot);
        Assert.Null(Next(before with { Camps = [stocked with { Reserve = null }] }).Camps![0].Workshop);
    }

    [Fact]
    public void AColdPotterCanLightAnotherFireAndUseItsWarmth()
    {
        var before = CampAt(RuleSet.HouseholdCrafts);
        var maker = before.People[0] with { Fatigue = 22 };
        before = before with { People = [maker], Camps = [before.Camps![0] with { Reserve = null }] };
        var after = Next(before);
        var hearth = Assert.Single(after.Kindled!);
        Assert.Equal((531, 535), (hearth.LitAt, hearth.OutAt));
        Assert.Equal(Site, hearth.CampSite);
        Assert.Equal(1, after.Camps![0].Shelter!.Branches);
        var lit = Assert.Single(after.Events, e => e.Code == Act.LitHearth);
        Assert.Equal(Site, lit.CampSite);
        Assert.Equal(1, lit.FireId);
        Assert.Contains("101", lit.Detail);
        Assert.True(World.IsFireEvent(lit.Code));
        Assert.True(World.IsFireEvent(Act.FiredPot));
        Assert.True(World.IsFireEvent(Act.LearnedFiring));
        Assert.Null(Next(before with { People = [maker with { LastPotFiredAt = null }] }).Kindled);
        Assert.Null(Next(before with { Rules = RuleSet.SettlementStreets.Label() }).Kindled);
        var sleepy = after with { People = [after.People[0] with { Fatigue = 30 }] };
        var warm = Next(sleepy);
        var cold = Next(sleepy with { Kindled = null });
        Assert.True(warm.People[0].Fatigue < cold.People[0].Fatigue);
    }
}
