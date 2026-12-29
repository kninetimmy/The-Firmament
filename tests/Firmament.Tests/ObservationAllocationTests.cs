using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ObservationAllocationTests
{
    [Fact]
    public void NeighborsReuseOnlyTheSameDatedFruitCountAndCampSighting()
    {
        var world = new World(2326, rules: RuleSet.SettlementStreets) { DecisionWorkers = 1, CampSightingGroups = 1 };
        for (int i = 0; i < 167; i++) world.Advance();
        var before = world.Observe();
        world.Advance();
        var after = world.Observe();

        static Sighting Fruit(Snapshot state, int id, int patch) =>
            state.People[id].Memory.Single(s => s.PatchId == patch);
        var fresh = Fruit(after, 23, 13);
        Assert.Equal(new Sighting(13, 6, 168), fresh);
        Assert.Same(fresh, Fruit(after, 74, 13));
        Assert.True(Fruit(before, 23, 13).Tick < fresh.Tick);
        Assert.Equal(new Sighting(11, 2, 168), Fruit(after, 11, 11));
        Assert.Equal(new Sighting(11, 1, 168), Fruit(after, 67, 11));

        var site = new Cell(15088, -7627);
        static CampSight Camp(Snapshot state, int id, Cell site) =>
            state.People[id].Sites!.Single(s => s.Site == site);
        var camp = Camp(after, 23, site);
        Assert.Equal(168, camp.Tick);
        Assert.True(Camp(before, 23, site).Tick < camp.Tick);
        Assert.Same(camp, Camp(after, 74, site));
    }

    [Fact]
    public void AWaterWalkKeepsTheOriginalReasonUntilThePersonDrinks()
    {
        var world = DeepState.Control(2326, RuleSet.SettlementStreets, 9);
        var start = world.Observe().People[12];
        const string reason = "Thirst reached 48. My route to fresh water takes 4 steps.";
        Assert.Equal(new Goal(Act.SeekWater, reason, 9), start.Goal);

        for (int hour = 10; hour <= 12; hour++)
        {
            world.Advance();
            var next = world.Observe().People[12];
            Assert.Equal(1, next.At.Distance(start.At, wraps: true));
            Assert.Equal(start.Goal, next.Goal);
            start = next;
        }
        world.Advance();
        var arrived = world.Observe();
        Assert.Equal(Act.Drank, arrived.People[12].Goal.Code);
        var walk = Assert.Single(arrived.Events, e => e.PersonId == 12 && e.Code == Act.SeekWater);
        Assert.Equal(new Incident(9, 12, Act.SeekWater, reason), walk);
    }

    [Fact]
    public void WaitingForRepairsReportsTheDeadlineWithoutReportingDeparture()
    {
        var world = new World(2326, rules: RuleSet.Towns);
        var initial = world.Observe();
        var site = new Cell(15064, -7680);
        var shelter = new ShelterPlot(site, [Corner.NW, Corner.NE], 0, false, []);
        var resident = initial.People[0] with
        {
            At = site,
            Home = site,
            Trail = [site],
            Base = new(site, 0, 5),
            Memory = [new(0, 0, 23)],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Goal = new(Act.Rested, "Ready for the day.", 23)
        };
        World.ReplayIndex.Resume(world, initial with
        {
            Tick = 23,
            People = [resident],
            Patches = [new(0, "Riverbank pears", site, 0, 4, 0)],
            Camps = [new(site, 0, 5, 23, 12, 168) { Shelter = shelter, Commons = new(0, 18) }],
            Shelters = [shelter]
        });

        world.Advance();
        world.Advance();
        var next = world.Observe();
        Assert.Equal(72, next.People[0].Base!.RepairBy);
        var awaited = Assert.Single(next.Events, e => e.Code is Act.AwaitedRepair or Act.Leave);
        Assert.Equal(new Incident(24, 0, Act.AwaitedRepair,
            "Our roof is open and I last saw the tree empty. I'll give the neighbors until hour 72 to put things right.", 0)
        { CampSite = site }, awaited);
    }
}
