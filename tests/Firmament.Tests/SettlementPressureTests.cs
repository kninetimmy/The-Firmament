using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SettlementPressureTests
{
    private static readonly Cell Bank = new(15064, -7680);

    private static Snapshot Decide(RuleSet level, int? denied = null, int? dirty = null, int fruit = 4,
        bool family = false, bool hungryNeighbors = false, bool sick = false, bool twoFamilies = false)
    {
        var world = new World(2326, rules: level);
        var start = world.Observe();
        var land = new Frontier(start.Seed, true, true);
        int hour = family ? (7 + land.Sample(Bank.X, Bank.Y, 33) % 21) * 24 + 1 : 203;
        var adult = start.People[0] with
        {
            Home = Bank,
            At = Bank,
            Base = new(Bank, 0, 5),
            Memory = [new(0, fruit, hour - 1)],
            Trail = [Bank],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Detour = 0,
            Goal = new(Act.UnderRoof, "Checking the orchard.", hour - 1),
            BornAt = -25 * Frontier.HoursPerYear,
            Pursuit = new(Ambition.Provide, 0),
            Pressure = hungryNeighbors ? new(Bank, hour - 2, 2, 1) : null,
            LastTrekAt = family ? hour - 5 : null,
            Illness = sick ? new(Bank, hour - 5, hour + 19) : null,
            NoPlotAt = denied
        };
        var camp = new Camp(Bank, 0, 5, hour - 1, 10, 168)
        {
            Commons = new(0, 10, CrowdedAt: dirty),
            Shelter = new(Bank, [Corner.NW, Corner.NE], 0, false,
                [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 12), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 13)])
        };
        World.ReplayIndex.Resume(world, start with
        {
            Tick = hour - 1,
            People = twoFamilies ? [adult, adult with { Id = 1, Name = start.People[1].Name }] : [adult],
            Fire = new Hearth(0, 1, 5, 0),
            Patches = [new(0, "Bank pears", Bank, fruit, 4, 0)],
            Shelters = twoFamilies ? [land.Bed(Bank), land.Bed(Bank)] : [land.Bed(Bank)],
            Camps = [camp]
        });
        world.Advance();
        return world.Observe();
    }

    [Theory]
    [InlineData(195, null, Act.SoughtPlot)]
    [InlineData(null, 197, Act.LeftDirtyWater)]
    public void AProviderCanSeekRoomWithoutABuilderOrACompanion(int? denied, int? dirty, Act reason)
    {
        var earlier = Decide(RuleSet.HomeProvisions, denied, dirty);
        Assert.Null(earlier.People[0].Trek);
        var world = Decide(RuleSet.SettlementPressure, denied, dirty);
        Assert.Contains(world.Events, e => e.Code == reason && e.CampSite == Bank);
        Assert.Equal(Act.SoughtRoom, world.People[0].Goal.Code);
        Assert.Equal(3, world.Patches[0].Portions);
        Assert.Equal(203, world.People[0].Trek!.Food!.PackedAt);
    }

    [Fact]
    public void AStaleWarningOrTheLastPearCannotStartATrek()
    {
        Assert.Null(Decide(RuleSet.SettlementPressure, dirty: 179).People[0].Trek);
        Assert.Null(Decide(RuleSet.SettlementPressure, denied: 195, fruit: 1).People[0].Trek);
    }

    [Fact]
    public void TheMeetingPlaceNeedsAnExtraPortionEvenWithoutAnEarlierShortage()
    {
        var before = Decide(RuleSet.TownWork, family: true, fruit: 1);
        Assert.Contains(before.Events, e => e.Code == Act.Born);
        var shortfall = Decide(RuleSet.FoodTallies, family: true, fruit: 1);
        Assert.Single(shortfall.People);
        Assert.Contains(shortfall.Events, e => e.Code == Act.DeferredFamily && e.CampSite == Bank);
        var surplus = Decide(RuleSet.FoodTallies, family: true, fruit: 2);
        Assert.Contains(surplus.Events, e => e.Code == Act.Born && e.CampSite == Bank);
    }

    [Fact]
    public void TwoFamiliesCannotBothCountTheSameExtraPortion()
    {
        var state = Decide(RuleSet.FoodTallies, family: true, fruit: 3, twoFamilies: true);
        Assert.Single(state.Events, e => e.Code == Act.Born);
        Assert.Contains(state.Events, e => e.PersonId == 1 && e.Code == Act.DeferredFamily);
        Assert.Equal(3, state.People.Length);
    }

    [Fact]
    public void TwoBirthsInOneHourReserveSeparatePlotsInParentOrder()
    {
        var state = Decide(RuleSet.SettlementStreets, family: true, fruit: 4, twoFamilies: true);
        Assert.Equal([2, 3], state.Events.Where(e => e.Code == Act.Born).Select(e => e.PersonId));
        Assert.Equal(0, state.People[2].ParentId);
        Assert.Equal(1, state.People[3].ParentId);
        Assert.NotEqual(state.People[2].Home, state.People[3].Home);
        Assert.Equal(state.People[2].Home, state.Shelters![2].Site);
        Assert.Equal(state.People[3].Home, state.Shelters[3].Site);
    }

    [Fact]
    public void AFamilyCanReconsiderWhenFreshFoodArrives()
    {
        var earlier = Decide(RuleSet.HomeProvisions, fruit: 1, family: true, hungryNeighbors: true);
        Assert.Contains(earlier.Events, e => e.Code == Act.Born);
        var waiting = Decide(RuleSet.SettlementPressure, fruit: 1, family: true, hungryNeighbors: true);
        Assert.Contains(waiting.Events, e => e.Code == Act.DeferredFamily);
        Assert.Single(waiting.People);
        var enough = Decide(RuleSet.SettlementPressure, family: true, hungryNeighbors: true);
        Assert.Contains(enough.Events, e => e.Code == Act.Born);
        var illness = Decide(RuleSet.SettlementPressure, family: true, sick: true);
        Assert.Contains(illness.Events, e => e.Code == Act.DeferredFamily);
        Assert.Single(illness.People);
    }
}
