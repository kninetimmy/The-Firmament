using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SeafaringTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Cell Launch = new(3850, -1983);
    private static readonly Cell Port = new(3881, -1983);

    // Stage a full orchard at a real river mouth. Nothing on the other shore
    // is known to the crew or added to the world before the crossing.
    internal static (World World, Person[] People, int Fruit) AtCoast(bool regrowth = true,
        RuleSet rules = RuleSet.Seafaring, int portions = 4, int adults = 2)
    {
        var world = new World(1422, regrowth, rules);
        var people = (Person[])typeof(World).GetField("people", Private)!.GetValue(world)!;
        var fruit = typeof(World).GetField("patches", Private)!;
        var patches = (Patch[])fruit.GetValue(world)!;
        var orchard = new Patch(patches.Length, "Coastal orchard", Launch, portions, 4, regrowth ? 12 : 0);
        fruit.SetValue(world, (Patch[])[.. patches, orchard]);
        for (int i = 0; i < adults; i++)
        {
            var home = i == 2 ? Launch : new Cell(Launch.X - i, Launch.Y + i - 1);
            people[i] = people[i] with
            {
                At = Launch,
                Home = home,
                Trail = home == Launch ? [Launch] : [home, Launch],
                BornAt = -25 * Frontier.HoursPerYear,
                Hunger = 0,
                Fatigue = 0,
                Thirst = 0,
                Memory = [],
                Seamanship = i == 0 ? 2 : 0,
                Mount = i == 0 ? new(0, 0, 0) : null,
                Pressure = i == 0 ? new(Launch, 0, 2, 0) : null,
                Pursuit = new(Ambition.Build, 0),
                Lesson = new(0, null)
            };
        }
        return (world, people, orchard.Id);
    }

    [Fact]
    public void TwoSailorsPayForAHullAndFoodThenRaiseAHouseholdAcrossTheSea()
    {
        var (world, people, fruit) = AtCoast();
        var land = new Frontier(1422, planet: true, waterways: true);
        var before = world.Observe();
        world.Advance();
        var plan = world.Observe();
        Assert.Equal(1, plan.Patches[fruit].Portions);
        var crossing = Assert.IsType<SeaCrossing>(people[0].Crossing);
        Assert.Equal(people[1].Crossing, crossing);
        Assert.True(Frontier.Fresh(land.Terrain(crossing.WaterFrom)));
        Assert.Equal(fruit, crossing.Food.PatchId);
        Assert.Equal(0, crossing.Drinks);
        Assert.NotNull(people[0].Mount);

        for (int hour = 2; hour <= 43; hour++)
        {
            var previous = people[0].At;
            world.Advance();
            Assert.Equal(people[0].At, people[1].At);
            Assert.Equal(people[0].Crossing, people[1].Crossing);
            Assert.InRange(previous.Distance(people[0].At, true), 0, 1);
            if (people[0].Crossing == null) break;
            Assert.Equal(before.People[0].Trail, people[0].Trail);
            Assert.Equal(before.People[1].Trail, people[1].Trail);
            Assert.Null(people[0].Base);
            if (people[0].At != Launch && people[0].At != Port)
                Assert.Equal('o', land.Terrain(people[0].At));
        }

        var arrived = world.Observe();
        var port = Assert.Single(arrived.Camps!, c => c.Site == Port);
        Assert.Equal(Launch, port.Origin!.From);
        Assert.NotNull(port.Well);
        Assert.False(port.Shelter!.Covered);
        var seed = Assert.Single(arrived.Patches, p => p.Site == Port);
        Assert.Equal(fruit, seed.Orchard!.SeedPatchId);
        Assert.Equal(0, seed.Portions);
        Assert.NotEqual(people[0].Home, people[1].Home);
        Assert.Single(arrived.Events, e => e.Code == Act.FoundedPort);
        Assert.Single(arrived.Events, e => e.PersonId == 0 && e.Code == Act.LostHorse);
        Assert.Equal(2, arrived.Events.Count(e => e.Code == Act.BoardedShip));
        foreach (var p in arrived.People.Take(2))
        {
            Assert.Null(p.Crossing);
            Assert.Null(p.Mount);
            Assert.Equal(before.People[p.Id].Home, p.BirthHome);
            Assert.Equal(new CampBase(Port, seed.Id, arrived.Tick), p.Base);
            Assert.Equal(p.Home, arrived.Shelters![p.Id].Site);
            Assert.Equal([Port, p.Home], p.Trail!);
            Assert.Contains(Port, p.KnownWells);
            Assert.Contains(p.Memory, m => m.PatchId == seed.Id);
            var log = arrived.Events.Where(e => e.PersonId == p.Id).ToArray();
            foreach (var action in new[] { Act.BuiltShip, Act.SeaDrink, Act.SeaMeal, Act.CrewRest, Act.SightedLand })
                Assert.Contains(log, e => e.Code == action);
            Assert.Equal(29, log.Count(e => e.Code == Act.Sailed));
        }

        for (int hour = arrived.Tick; hour < Frontier.HoursPerYear; hour++) world.Advance();
        var family = world.Observe();
        Assert.Contains(family.Events, e => e.Code == Act.OrchardFruited && e.PatchId == seed.Id);
        Assert.Contains(family.Events, e => e.Code == Act.Drank && e.PersonId < 2 && e.Detail.Contains("well"));
        Assert.Contains(family.Events, e => e.Code == Act.Born && e.CampSite == Port);
        Assert.Contains(family.People, p => p.ParentId is 0 or 1 && p.Trail!.Contains(Port) && p.KnownWells.Contains(Port));
        Assert.Contains(family.People, p => p.Base?.Site == Port);
        Assert.Equal(4, before.Patches[fruit].Portions);
        Assert.Equal(0, plan.People[0].Crossing!.Drinks);
    }

    [Fact]
    public void WithoutARecurringFoodSourceBothSailorsRetraceTheCrossing()
    {
        var (world, _, fruit) = AtCoast(regrowth: false);
        var before = world.Observe();
        for (int i = 0; i < 100; i++)
        {
            world.Advance();
            var people = world.Observe().People;
            Assert.Equal(people[0].At, people[1].At);
            if (people[0].Goal.Code == Act.ReturnedShip) break;
        }
        var result = world.Observe();
        Assert.Equal(1, result.Patches[fruit].Portions);
        Assert.DoesNotContain(result.Events, e => e.Code == Act.FoundedPort);
        Assert.DoesNotContain(result.Camps!, c => c.Site == Port && c.Uses > 0);
        foreach (var p in result.People.Take(2))
        {
            Assert.Equal(Act.ReturnedShip, p.Goal.Code);
            Assert.Equal(Launch, p.At);
            Assert.Null(p.Crossing);
            Assert.Equal(before.People[p.Id].Home, p.Home);
            Assert.Equal(before.People[p.Id].Trail, p.Trail);
            var log = result.Events.Where(e => e.PersonId == p.Id).ToArray();
            int turn = Assert.Single(log, e => e.Code == Act.TurnedShip).Tick;
            var outward = log.Where(e => e.Tick < turn && e.Code is Act.BoardedShip or Act.Sailed);
            var back = log.Where(e => e.Tick > turn && e.Code == Act.Sailed);
            Assert.Equal(outward.Select(e => e.RiverStep).Reverse(), back.Select(e => e.RiverStep));
        }
    }

    [Fact]
    public void AMealClaimTakesPriorityOverTheShipsManifest()
    {
        var (world, people, fruit) = AtCoast();
        people[2] = people[2] with
        {
            At = Launch,
            Home = Launch,
            Trail = [Launch],
            Memory = [],
            Hunger = 70,
            Thirst = 0
        };
        world.Advance();
        Assert.Equal(Act.Ate, people[2].Goal.Code);
        Assert.Equal(fruit, people[2].Goal.PatchId);
        Assert.Equal(3, world.Observe().Patches[fruit].Portions);
        Assert.All(people.Take(2), p =>
        {
            Assert.Null(p.Crossing);
            Assert.Equal(Act.FailedCrossing, p.Goal.Code);
        });
        Assert.NotNull(people[0].Mount);
    }

    [Theory]
    [InlineData(true, Act.FoundedPort)]
    [InlineData(false, Act.ReturnedShip)]
    public void ACheckpointAtSeaCanReplayTheOutcome(bool regrowth, Act outcome)
    {
        var (world, _, _) = AtCoast(regrowth);
        const int checkpoint = Frontier.HoursPerYear / 2;
        typeof(World).GetField("tick", Private)!.SetValue(world, checkpoint - 10);
        for (int i = 0; i < 10; i++) world.Advance();
        var afloat = world.Observe();
        Assert.NotNull(afloat.People[0].Crossing);
        Assert.NotEqual(Launch, afloat.People[0].At);
        for (int i = 0; i < 95; i++) world.Advance();
        var after = world.Observe();
        Assert.Contains(after.Events, e => e.PersonId == 0 && e.Code == outcome);
        var replay = World.Revisit(after, after.Tick, TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(replay));
    }

    [Fact]
    public void AStormCanStripTheSailAndForceBothHandsToPaddleHome()
    {
        var (world, _, _) = AtCoast();
        typeof(World).GetField("tick", Private)!.SetValue(world, 60);
        for (int i = 0; i < 12; i++) world.Advance();
        var storm = world.Observe();
        Assert.All(storm.People.Take(2), p =>
        {
            Assert.Equal(WeatherKind.Storm, p.LocalWeather);
            Assert.True(p.Crossing!.Damaged);
            Assert.True(p.Crossing.Returning);
        });
        for (int i = 0; i < 7; i++) world.Advance();
        var back = world.Observe();
        Assert.All(back.People.Take(2), p =>
        {
            Assert.Equal(Launch, p.At);
            Assert.Equal(Act.ReturnedShip, p.Goal.Code);
            Assert.Null(p.Crossing);
            Assert.Contains(back.Events, e => e.PersonId == p.Id && e.Code == Act.Shipwreck);
        });
    }

    [Fact]
    public void LosingTheNavigatorLeavesTheOtherSailorAWayBack()
    {
        var (world, people, _) = AtCoast();
        for (int i = 0; i < 10; i++) world.Advance();
        Assert.NotEqual(Launch, people[1].At);
        people[0] = people[0] with { BornAt = -85 * Frontier.HoursPerYear };
        world.Advance();
        Assert.Equal(Act.Died, people[0].Goal.Code);
        Assert.Null(people[0].Crossing);
        Assert.True(people[1].Crossing!.Returning);
        for (int i = 0; i < 5; i++) world.Advance();
        Assert.Equal(Act.ReturnedShip, people[1].Goal.Code);
        Assert.Null(people[1].Crossing);
        Assert.Equal(Launch, people[1].At);
    }

    [Fact]
    public void ACoastalResidentCanTrainWithLocalDriftwoodAndWellWater()
    {
        var (world, people, fruit) = AtCoast();
        var beach = new Cell(496, -2960);
        var stock = (Patch[])typeof(World).GetField("patches", Private)!.GetValue(world)!;
        stock[fruit] = stock[fruit] with { Site = beach };
        var camps = (List<Camp>)typeof(World).GetField("camps", Private)!.GetValue(world)!;
        camps.Add(new(beach, 0, 0, 0, 1, 72)
        {
            Well = new(0, 0),
            Shelter = new(beach, [], 3, false, [])
        });
        people[0] = people[0] with
        {
            At = beach,
            Home = beach,
            Trail = [beach],
            Base = new(beach, fruit, 0),
            Memory = [new(fruit, 4, 0)],
            Boat = new(Launch, Launch, false, 0),
            Seamanship = 0,
            Pursuit = new(Ambition.Provide, 0),
            LastTrekAt = 0
        };
        for (int i = 0; i < 70; i++) world.Advance();
        var after = world.Observe();
        var log = after.Events.Where(e => e.PersonId == 0).ToArray();
        Assert.Contains(log, e => e.Code == Act.BoatLost && e.Detail.Contains("old boat"));
        Assert.Contains(log, e => e.Code == Act.TriedSkill && e.RiverStep == beach && e.Detail.Contains("driftwood"));
        Assert.Contains(log, e => e.Code == Act.LaunchedBoat && e.Detail.Contains("Filled a skin from fresh water at (496, -2960)"));
        Assert.True(after.People[0].Seamanship >= 2);
    }

    [Fact]
    public void LosingTheBedDoesNotSendASettlerWalkingAcrossTheSea()
    {
        var (world, people, _) = AtCoast();
        for (int i = 0; i < 43; i++) world.Advance();
        Assert.Equal(Port, people[0].Base?.Site);
        people[0] = people[0] with { Base = null, Fatigue = 30, Thirst = 0 };
        world.Advance();
        Assert.Equal(people[0].Home, people[0].At);
        people[0] = people[0] with { Thirst = 48 };
        world.Advance();
        Assert.Equal(Port, people[0].At);
        world.Advance();
        Assert.Equal(Act.Drank, people[0].Goal.Code);
    }

    [Fact]
    public void AThirdAdultAtTheLaunchGivesTheFirstWillingPairAReasonToSail()
    {
        var (world, people, _) = AtCoast(adults: 3);
        people[0] = people[0] with { Pressure = null };
        world.Advance();

        var crossing = Assert.IsType<SeaCrossing>(people[0].Crossing);
        Assert.Equal(1, crossing.MateId);
        Assert.Equal(crossing, people[1].Crossing);
        Assert.Null(people[2].Crossing);
    }

    [Theory]
    [InlineData("no pressure")]
    [InlineData("no navigator")]
    [InlineData("unwilling mate")]
    [InlineData("no surplus")]
    [InlineData("earlier rules")]
    public void ACoastAndAnAmbitionAreNotEnough(string missing)
    {
        var (world, people, _) = AtCoast(rules: missing == "earlier rules" ? RuleSet.TradeRoutes : RuleSet.Seafaring,
            portions: missing == "no surplus" ? 3 : 4);
        if (missing == "no pressure") people[0] = people[0] with { Pressure = null };
        if (missing == "no navigator") people[0] = people[0] with { Seamanship = 1 };
        if (missing == "unwilling mate") people[1] = people[1] with { Pursuit = new(Ambition.Provide, 0), Detour = 0 };
        world.Advance();
        var snapshot = world.Observe();
        Assert.DoesNotContain(snapshot.Events, e => e.Code == Act.PlannedCrossing);
        Assert.DoesNotContain("\"Crossing\":", JsonSerializer.Serialize(snapshot));
    }
}
