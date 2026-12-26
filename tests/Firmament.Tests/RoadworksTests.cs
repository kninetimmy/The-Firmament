using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RoadworksTests
{
    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static T State<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static void ChangeCamp(World world, Cell at, Func<Camp, Camp> change)
    {
        var camps = State<List<Camp>>(world, "camps");
        int index = camps.FindIndex(c => c.Site == at);
        camps[index] = change(camps[index]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void StartingOnWaterIsNotAnUnfinishedBridgeCrossing(bool? returning)
    {
        var world = new World(1667, rules: RuleSet.Roadworks);
        var people = State<Person[]>(world, "people");
        var water = new Cell(2036, -3436);
        var bank = new Cell(2037, -3436);
        var road = new Road(60, 0, returning == true ? [water, bank] : [bank, water]);
        var caravan = new Caravan("Starting a new journey.", [water], [])
        {
            Trade = returning is bool back ? new(back ? 0 : 1, back) : null
        };
        people[60] = people[60] with
        {
            At = water,
            Trail = [bank, water],
            Road = returning == null ? null : road,
            Trek = new(0, water, 60, null, null, 0) { Caravan = caravan }
        };
        var after = Reach(world, 1);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.CrossedBridge);
        Assert.True(after.People[60].At.Distance(water, true) <= 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATaughtBridgeNeedsBothApproachesAndAChildCanRetraceIt(bool stopsOnDeck)
    {
        var world = new World(1667, rules: RuleSet.Roadworks);
        var land = State<Frontier>(world, "frontier");
        var bank = new Cell(2037, -3436);
        var deck = new Cell(2036, -3436);
        var far = new Cell(2035, -3436);
        var side = new Cell(2036, -3435);
        var corner = new Cell(2037, -3435);
        Assert.True(Frontier.Fresh(land.Terrain(deck)));
        Assert.All(new[] { bank, far, side, corner }, cell => Assert.False(Frontier.Water(land.Terrain(cell))));
        var camps = State<List<Camp>>(world, "camps");
        camps.Add(new(bank, 0, 0, 0, 1, 72)
        {
            Shelter = land.Bed(bank),
            Roadworks = new(0, new(deck, far, 0))
        });
        var people = State<Person[]>(world, "people");
        var caravan = new Caravan("Following a taught route.", [bank], [], Drinks: 3) { Trade = new(2) };
        people[60] = people[60] with
        {
            Home = bank,
            At = bank,
            Trail = [bank, corner, side],
            Hunger = 0,
            Thirst = 0,
            Road = new(0, 0, [far, deck, bank], TeacherId: 0, LearnedAt: 0) { Stop = new(stopsOnDeck ? 1 : 0, 0) },
            Trek = new(0, bank, 60, null, null, 2) { Caravan = caravan }
        };
        people[^1] = people[^1] with
        {
            ParentId = 60,
            BornAt = 1,
            Home = bank,
            At = bank,
            Trail = [bank],
            Hunger = 0,
            Thirst = 0
        };
        Assert.True(people[60].KnownBridges.IsDefault);
        Assert.Null(Valley.Route([], people[60], far, 0, true));
        var onDeck = Reach(world, 1);
        if (stopsOnDeck)
        {
            Assert.Equal(Act.AbandonedRoad, onDeck.People[60].Goal.Code);
            Assert.Equal(bank, onDeck.People[60].At);
            Assert.Equal(bank, onDeck.People[^1].At);
            Assert.DoesNotContain(deck, onDeck.People[60].Trail!);
            return;
        }
        var resume = new World(1667, rules: RuleSet.Roadworks) { DecisionWorkers = 2 };
        World.ReplayIndex.Resume(resume, onDeck);
        var crossed = Reach(world, 2);
        var replay = Reach(resume, 2);
        Assert.Equal(crossed.Events, replay.Events);
        foreach (int id in new[] { 60, people.Length - 1 })
        {
            var walker = onDeck.People[id];
            Assert.Equal(deck, walker.At);
            Assert.Equal(new BridgePath(bank, deck, far), Assert.Single(walker.KnownBridges));
            Assert.DoesNotContain(far, walker.Trail!);
            Assert.Null(Valley.Route([], walker, far, 0, true));
            var arrived = crossed.People[id];
            Assert.Equal(JsonSerializer.Serialize(arrived), JsonSerializer.Serialize(replay.People[id]));
            Assert.Equal(far, arrived.At);
            Assert.Equal((deck, 2), Valley.Route([], arrived, bank, 0, true));
        }
        var adult = crossed.People[60];
        Assert.Equal((deck, 4), Valley.Route([], adult, side, 0, true));
        Assert.Equal((corner, 3), Valley.Route([], adult with { At = side }, deck, 0, true));
        var child = crossed.People[^1];
        Assert.Null(Valley.Route([], child, side, 0, true));
        Assert.NotEqual(side, Valley.Explore([], child with { At = deck }, land));
    }

    [Fact]
    public void ATravelerRestsOnThePlatformHaleBuiltAfterThreeDeliveries()
    {
        var site = new Cell(15106, -7643);
        Camp Bed(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        var world = new World(2326, rules: RuleSet.Roadworks);
        var before = Reach(world, 45);
        Assert.Equal(3, Bed(before).Freight!.Trips);
        Assert.Null(Bed(before).Roadworks);
        var graded = Reach(world, 46);
        Assert.Equal(Act.ImprovedRoad, graded.People[8].Goal.Code);
        Assert.Equal(new Roadworks(46), Bed(graded).Roadworks);
        Assert.Equal(before.People[8].Fatigue + 3, graded.People[8].Fatigue);
        var station = Reach(world, 47);
        Assert.Equal(Act.BuiltWaystation, station.People[8].Goal.Code);
        Assert.Equal(new Roadworks(46, StationAt: 47), Bed(station).Roadworks);
        Assert.Equal(Bed(graded).Shelter!.Branches - 1, Bed(station).Shelter!.Branches);

        var arrival = Reach(world, 65);
        var visitor = arrival.People[102];
        Assert.Equal(site, visitor.At);
        Assert.Equal(18, visitor.Fatigue);
        var rested = Reach(world, 66).People[102];
        Assert.Equal(Act.UsedWaystation, rested.Goal.Code);
        Assert.Equal(0, rested.Fatigue);
        Assert.Equal(visitor.Trek!.Caravan!.Course, rested.Trek!.Caravan!.Course);
        var bare = World.Restore(arrival);
        ChangeCamp(bare, site, camp => camp with { Roadworks = new(46) });
        var without = Reach(bare, 66).People[102];
        Assert.NotEqual(Act.UsedWaystation, without.Goal.Code);
        Assert.True(without.Fatigue > rested.Fatigue);

        var old = Reach(new World(2326, rules: RuleSet.Freight), 66);
        Assert.DoesNotContain(old.Events, e => e.Code is >= Act.ImprovedRoad and <= Act.UsedWaystation);
        Assert.DoesNotContain("\"Roadworks\"", JsonSerializer.Serialize(Bed(old)));
        Assert.DoesNotContain("\"KnownBridges\"", JsonSerializer.Serialize(old.People[102]));
    }

    [Fact]
    public void GradingSavesEffortOnTheSameLoadWithoutCreatingMoreFruit()
    {
        var world = new World(2326, rules: RuleSet.Roadworks);
        var before = Reach(world, 125);
        var site = before.People[118].At;
        var rough = World.Restore(before);
        ChangeCamp(rough, site, camp => camp with { Roadworks = null });
        var level = Reach(world, 126);
        var ruts = Reach(rough, 126);
        Assert.Equal(Act.HauledFreight, level.People[118].Goal.Code);
        Assert.Equal(Act.HauledFreight, ruts.People[118].Goal.Code);
        Assert.Equal(ruts.People[118].Fatigue - 1, level.People[118].Fatigue);
        Assert.Equal(ruts.Patches[20], level.Patches[20]);
        Assert.Equal(ruts.Camps!.Single(c => c.Site == site).Reserve, level.Camps!.Single(c => c.Site == site).Reserve);
    }

    [Fact]
    public void DaraKeepsTheRoofPoleAndAnaCrossesFromTheOtherBankOneStepAtATime()
    {
        var site = new Cell(-26819, 1087);
        Camp Bed(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        var world = new World(1667, rules: RuleSet.Roadworks);
        var before = Reach(world, 163);
        Assert.Null(Bed(before).Roadworks!.Bridge);
        Assert.Equal(2, Bed(before).Woodpile!.Length);
        var built = Reach(world, 164);
        Assert.Equal(Act.BuiltBridge, built.People[64].Goal.Code);
        Assert.Equal(Bed(before).Woodpile![0], Assert.Single(Bed(built).Woodpile!));
        var bridge = Assert.IsType<RoadBridge>(Bed(built).Roadworks!.Bridge);
        var land = new Frontier(1667, true, true);
        Assert.True(Frontier.Fresh(land.Terrain(bridge.Deck)));
        Assert.False(Frontier.Water(land.Terrain(bridge.Landing)));
        Assert.Equal(1, bridge.Landing.Distance(bridge.Deck, true));
        Assert.Equal(1, bridge.Deck.Distance(site, true));

        var approach = Reach(world, 301);
        Assert.Equal(bridge.Landing, approach.People[60].At);
        var unbuilt = World.Restore(approach);
        ChangeCamp(unbuilt, site, camp => camp with { Roadworks = camp.Roadworks! with { Bridge = null } });
        Assert.NotEqual(bridge.Deck, Reach(unbuilt, 302).People[60].At);
        var deck = Reach(world, 302);
        Assert.Equal(bridge.Deck, deck.People[60].At);
        Assert.Equal(bridge.Landing, deck.People[60].Trek!.Previous);
        Assert.Contains(bridge.Deck, deck.People[60].Trail!);
        var across = Reach(world, 303);
        var ana = across.People[60];
        Assert.Equal(site, ana.At);
        Assert.Equal(Act.CrossedBridge, ana.Goal.Code);
        Assert.Null(ana.Trek!.Previous);
        Assert.Equal([bridge.Landing, bridge.Deck, site], ana.Trek!.Caravan!.Course.TakeLast(3));
        Assert.Contains(across.Events, e => e.Code == Act.CrossedBridge && e.Tick == 303 &&
            e.PersonId == 60 && e.CampSite == site && e.Detail.Contains("hour 164"));
        var resumed = Reach(World.Restore(deck), 303);
        Assert.Equal(across.Events, resumed.Events);
        Assert.Equal(JsonSerializer.Serialize(ana), JsonSerializer.Serialize(resumed.People[60]));
    }

    [Fact]
    public void AMerchantCanRetraceTheMappedBridgeInBothDirections()
    {
        var world = new World(1667, rules: RuleSet.Roadworks);
        var across = Reach(world, 303);
        var ana = across.People[60];
        var trek = ana.Trek!;
        var caravan = trek.Caravan!;
        var path = caravan.Course;
        // Try the bank she just left as a market. An empty landing sends her back.
        var road = new Road(ana.Id, across.Tick, path) { Stop = new(path.Count - 3, 301) };
        State<Person[]>(world, "people")[ana.Id] = ana with
        {
            Road = road,
            Trek = trek with { Caravan = caravan with { Trade = new(path.Count - 1) } }
        };
        Assert.Equal(path[^2], Reach(world, 305).People[60].At);
        Assert.Equal(path[^3], Reach(world, 306).People[60].At);
        Assert.Equal(Act.MissedTrade, Reach(world, 307).People[60].Goal.Code);
        Assert.Equal(path[^2], Reach(world, 308).People[60].At);
        var home = Reach(world, 309).People[60];
        Assert.Equal(path[^1], home.At);
        Assert.Equal(Act.CrossedBridge, home.Goal.Code);
        Assert.Equal(path.Count - 1, home.Trek!.Caravan!.Trade!.Index);
        Assert.Equal(caravan.Stores, home.Trek.Caravan.Stores);
    }
}
