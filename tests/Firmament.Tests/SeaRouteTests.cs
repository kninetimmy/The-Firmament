using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class SeaRouteTests
{
    private static readonly Cell Launch = new(3850, -1983);
    private static readonly Cell Port = new(3881, -1983);

    // The original two sailors must make the crossing and find their own water.
    internal static Snapshot FoundPort(RuleSet level)
    {
        var (world, _, _) = SeafaringTests.AtCoast(rules: level);
        var start = world.Observe();
        var land = new Frontier(start.Seed, true, true);
        var crew = start.People.Take(2).ToArray();
        World.ReplayIndex.Resume(world, start with
        {
            People = crew,
            Events = [],
            Fire = new Hearth(0, 1, 5, 0),
            Shelters = crew.Select(p => land.Bed(p.Home)).ToArray()
        });
        for (int h = 0; h < 65; h++)
        {
            world.Advance();
            if (world.Observe().People[0].Base?.Site == Port) break;
        }
        var end = world.Observe();
        Assert.Equal(Port, end.People[0].Base?.Site);
        return end;
    }

    // Give the port two covered shelves, a spare bough and a local hull.
    // The second sailor now navigates. Only the founding record gives a bearing.
    internal static World Harbour(Snapshot start, int surplus = 6, bool dry = true, int timber = 1, int ready = 96)
    {
        var world = new World(start.Seed, rules: start.Level) { DecisionWorkers = 2 };
        var bed = new ShelterPlot(Port, [Corner.NW, Corner.NE], timber, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, start.Tick + 1),
                new(PartKind.Roof, Corner.NW, Corner.NE, 0, start.Tick + 2)]);
        var port = start.Camps!.Single(c => c.Site == Port) with
        {
            LastUsed = ready,
            DecayHours = 168,
            Shelter = bed
        };
        var neighbor = start.People[0].Home;
        var next = new Camp(neighbor, 0, start.Tick + 3, ready, 1, 168)
        {
            Shelter = bed with { Site = neighbor }
        };
        var crew = start.People.Select(p => p with
        {
            At = Port,
            Thirst = 0,
            Hunger = 0,
            Fatigue = 0,
            Goal = new(Act.AtCamp, "Under the new roof.", ready),
            Seamanship = p.Id == 1 ? 2 : 0,
            Drying = dry ? new(2, 1) : null,
            Boat = p.Id == 1 ? new(Port, Port, true, 0) : null,
            Pressure = null,
            Pursuit = new(Ambition.Provide, 1)
        }).ToArray();
        var patches = start.Patches.Select(p => p.Site == Launch
            ? p with { Capacity = 6, Portions = surplus, RegrowHours = 0 }
            : p.Site == Port ? new Patch(p.Id, p.Name, Port, 3, 6, 0) : p).ToArray();
        World.ReplayIndex.Resume(world, start with
        {
            Tick = ready,
            People = crew,
            Patches = patches,
            Camps = [port, next]
        });
        return world;
    }

    internal static Snapshot Cross(World world)
    {
        for (int i = 0; i < 120; i++)
        {
            world.Advance();
            if (world.Observe().People[1].Crossing == null) break;
        }
        return world.Observe();
    }

    internal static World LoadedFreighter()
    {
        var start = FoundPort(RuleSet.SeaRoutes);
        Assert.Contains(start.Events, e => e.Code == Act.ChartedPassage && e.CampSite == Port);
        var world = Harbour(start);
        world.Advance();
        var departure = world.Observe();
        var ship = Assert.IsType<SeaCrossing>(departure.People[1].Crossing);
        Assert.Equal(Launch, ship.SupplyShore);
        Assert.Equal(1, ship.LeaderId);
        Assert.Equal(0, departure.Camps![0].Shelter!.Branches);
        Assert.Equal(1, departure.Patches.Single(p => p.Site == Port).Portions);
        Assert.Contains(departure.Events, e => e.Code == Act.FramedHold);
        var loaded = departure;
        for (int i = 0; i < 60 && loaded.People[1].Cargo == null; i++)
        {
            world.Advance();
            loaded = world.Observe();
        }
        Assert.True(loaded.People[1].At == Launch,
            string.Join("\n", loaded.Events.Where(e => e.Tick > start.Tick && e.PersonId == 1 && e.Code != Act.Sailed)
                .Select(e => $"{e.Tick} {e.Code}: {e.Detail}")));
        var load = Assert.IsType<SeaCargo>(loaded.People[1].Cargo);
        Assert.Equal(5, load.Count);
        Assert.Equal(1, loaded.Patches.Single(p => p.Site == Launch).Portions);
        Assert.Null(loaded.People[0].Cargo);

        return world;
    }

    [Fact]
    public void AFoundersChartCanSupplyTwoRoofsWithoutMovingTheCrew()
    {
        var world = LoadedFreighter();
        var loaded = world.Observe();
        var resumed = new World(loaded.Seed, rules: loaded.Level);
        World.ReplayIndex.Resume(resumed, loaded);
        var end = Cross(world);
        var replay = Cross(resumed);
        Assert.Equal(JsonSerializer.Serialize(end), JsonSerializer.Serialize(replay));
        Assert.All(end.People, p =>
        {
            Assert.Equal(Port, p.At);
            Assert.Null(p.Cargo);
            Assert.Null(p.Crossing);
            Assert.Equal(Port, p.Base?.Site);
            Assert.DoesNotContain(Launch, p.Trail!);
        });
        var delivered = end.Camps!.SelectMany(c => c.Reserve ?? []).ToArray();
        Assert.Equal(5, delivered.Length);
        Assert.All(delivered, s =>
        {
            Assert.Equal(1, s.GathererId);
            Assert.Equal(loaded.Tick, s.Food.PackedAt);
            Assert.Equal(loaded.Tick + 3, s.Food.DriedAt);
            Assert.Equal(end.Tick, s.Food.StoredAt);
        });
        Assert.Equal(2, end.Events.Count(e => e.Code == Act.SuppliedPort));
        Assert.Single(end.Events, e => e.Code == Act.FoundedPort);
        Assert.DoesNotContain(end.Events, e => e.Code == Act.LostShipment);
        for (int i = 0; i < 24; i++) world.Advance();
        Assert.Contains(world.Observe().Events, e => e.Code == Act.CampMeal && e.Tick > end.Tick &&
            e.PatchId == loaded.People[1].Cargo!.Food.PatchId && e.CampSite == Port);
    }

    [Fact]
    public void AStormDuringConstructionStopsTheFreighter()
    {
        var end = Cross(Harbour(FoundPort(RuleSet.SeaRoutes), ready: 68));
        Assert.Contains(end.Events, e => e.Code == Act.FramedHold);
        Assert.Contains(end.Events, e => e.Code == Act.FailedCrossing && e.Tick == 72);
        Assert.DoesNotContain(end.Events, e => e.Code == Act.LoadedShip);
        Assert.Equal(Port, end.People[1].At);
    }

    [Fact]
    public void EarlierSettlersLeaveNoChartAndAChartCannotReplaceWood()
    {
        var old = FoundPort(RuleSet.SettlementPressure);
        Assert.Null(old.Camps!.Single(c => c.Site == Port).Origin!.ReturnHeading);
        var world = Harbour(FoundPort(RuleSet.SeaRoutes), timber: 0);
        world.Advance();
        Assert.DoesNotContain(world.Observe().Events, e => e.Code == Act.PlannedSupplyRun);
    }

    [Theory]
    [InlineData(1, true, Act.NoSurplus)]
    [InlineData(6, false, Act.LostShipment)]
    public void AChartPromisesNeitherSurplusNorFreshCargo(int portions, bool dry, Act failure)
    {
        var end = Cross(Harbour(FoundPort(RuleSet.SeaRoutes), portions, dry));
        Assert.Contains(end.Events, e => e.Code == failure);
        Assert.Contains(end.Events, e => e.Code == Act.ReturnedShip);
        Assert.DoesNotContain(end.Events, e => e.Code == Act.SuppliedPort);
        Assert.Equal(1, end.Patches.Single(p => p.Site == Launch).Portions);
    }
}
