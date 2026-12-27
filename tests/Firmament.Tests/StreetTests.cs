using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class StreetTests
{
    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Theory]
    [InlineData(RuleSet.Streets)]
    [InlineData(RuleSet.DaughterTowns)]
    public void ThreeLoadsFromOneTreeLeaveALaneThatSurvivesReopening(RuleSet rules)
    {
        var world = new World(2339, rules: rules);
        var site = new Cell(-30918, -5704);
        Camp Here(Snapshot view) => view.Camps!.Single(c => c.Site == site);
        var before = Reach(world, 30);
        Assert.Equal([16, 21, 29], before.Events.Where(e => e.CampSite == site &&
            e.Code == Act.StockedCamp && e.PatchId == 6).Select(e => e.Tick));
        Assert.Equal(new Street(before.Patches[6].Site, 3, 29), Here(before).Street);
        Assert.Equal(30, Here(before).Roadworks!.GradedAt);
        var paved = Reach(world, 31);
        var worker = paved.People[49];
        Assert.Equal(Act.PavedLane, worker.Goal.Code);
        Assert.Equal(before.People[49].Fatigue + 3, worker.Fatigue);
        Assert.Equal(31, Here(paved).Street!.PavedAt);
        Assert.Contains("hour 29", worker.Goal.Reason);
        Assert.Contains("hour 30", worker.Goal.Reason);
        var loaded = Reach(world, 33);
        Assert.Equal(Act.StockedCamp, loaded.People[49].Goal.Code);
        Assert.Equal(4, Here(loaded).Street!.Trips);
        Assert.Contains(loaded.Events, e => e.Code == Act.UsedLane && e.CampSite == site &&
            e.PersonId == 49 && e.PatchId == 6 && e.Tick == 33 && e.Detail.Contains("hour 31"));
        Assert.Equal(JsonSerializer.Serialize(loaded), JsonSerializer.Serialize(Reach(World.Restore(paved), 33)));
    }

    [Fact]
    public void ModularHomesStillGradesTheApproachWithoutTrackingStreets()
    {
        var before = Reach(new World(2339, rules: RuleSet.ModularHomes), 33);
        var camp = before.Camps!.Single(c => c.Site == new Cell(-30918, -5704));
        Assert.Equal(30, camp.Roadworks!.GradedAt);
        Assert.Null(camp.Street);
        Assert.DoesNotContain("\"Street\"", JsonSerializer.Serialize(camp));
        Assert.DoesNotContain(before.Events, e => e.Code is >= Act.PavedLane and <= Act.OpenedGate);
    }

    // One roof and a fruit tree across the longitude seam. The driver can
    // also see the west face of the private house beside the tree.
    private static readonly Cell Bed = new(Frontier.Circumference / 2 - 1, -7500);
    private static readonly Cell Tree = new(-Frontier.Circumference / 2, -7500);
    private static readonly Street Lane = new(Tree, 3, 17, 21);

    private static Snapshot Yard(Street? lane, int hour = 35)
    {
        var world = new World(2326, rules: RuleSet.Streets);
        var initial = world.Observe();
        var resident = initial.People[0] with
        {
            At = Bed,
            Home = Tree,
            Trail = [Tree, Bed],
            Base = new(Bed, 0, 4),
            Goal = new(Act.Rested, "Awake at the shared bed.", hour),
            Lesson = new(2, null),
            Pursuit = new(Ambition.Build, 1, Building: new(2, 6)),
            Hunger = 0,
            Fatigue = 0,
            Thirst = 0,
            Memory = [new(0, 6, hour)]
        };
        var roof = new ShelterPlot(Bed, [Corner.NW, Corner.NE], 1, false,
            [new(PartKind.Beam, Corner.NW, Corner.NE, 0, 5), new(PartKind.Roof, Corner.NW, Corner.NE, 0, 6)]);
        var camp = new Camp(Bed, 0, 4, hour, 8, 168)
        {
            Shelter = roof,
            Freight = new(3, 12, 14),
            Roadworks = new(18, StationAt: 19),
            Street = lane
        };
        return initial with
        {
            Tick = hour,
            People = [resident],
            Patches = [new(0, "Wild pears", Tree, 6, 6, 12)],
            Shelters = [new(Tree, [], 2, false, [])],
            Camps = [camp],
            Fire = new(0, 3, 7, 2),
            Events = []
        };
    }

    private static Snapshot Next(Snapshot before)
    {
        var world = new World(before.Seed, rules: before.Level);
        World.ReplayIndex.Resume(world, before);
        world.Advance();
        return world.Observe();
    }

    [Fact]
    public void TheSameTwoPortionsCostLessOnTheRightEdgeAndMoreInMud()
    {
        var graded = Next(Yard(null));
        var paved = Next(Yard(Lane));
        var mud = Next(Yard(Lane with { RunoffAt = 24 }));
        var elsewhere = Next(Yard(Lane with { Approach = Bed with { Y = Bed.Y + 1 } }));
        foreach (var view in new[] { graded, paved, mud, elsewhere })
        {
            Assert.Equal(Act.HauledFreight, view.People[0].Goal.Code);
            Assert.Equal(4, view.Patches[0].Portions);
            Assert.Equal(2, view.Camps![0].Reserve!.Length);
            Assert.Equal(1, view.Camps[0].Freight!.Loads);
        }
        Assert.Equal(1, graded.Camps![0].Street!.Trips);
        Assert.Equal(4, paved.Camps![0].Street!.Trips);
        Assert.Equal(3, elsewhere.Camps![0].Street!.Trips);
        Assert.Equal(graded.People[0].Fatigue, elsewhere.People[0].Fatigue);
        Assert.Equal(graded.People[0].Fatigue - 1, paved.People[0].Fatigue);
        Assert.Equal(graded.People[0].Fatigue + 1, mud.People[0].Fatigue);
        Assert.Contains(mud.Events, e => e.Code == Act.CartDetour && e.Detail.Contains("hour 24"));
        Assert.DoesNotContain(elsewhere.Events, e => e.Code is Act.UsedLane or Act.CartDetour);
        var drained = Next(mud);
        Assert.Equal(Act.DugDrain, drained.People[0].Goal.Code);
        Assert.Equal(mud.People[0].Fatigue + 3, drained.People[0].Fatigue);
        Assert.Equal(37, drained.Camps![0].Street!.DrainedAt);
        Assert.Null(drained.Camps[0].Street!.RunoffAt);
        Assert.Equal(mud.Camps![0].Reserve, drained.Camps[0].Reserve);
    }

    [Fact]
    public void APlanDoesNotBlockACartButAStandingWallNeedsACostedGate()
    {
        var before = Yard(Lane);
        var house = before.Shelters![0];
        var plan = new HomePlan(HomeMethod.Build, 0, 8, Corner.NW, Corner.SW, null, 7, "Wall facing the lane.",
            new(Corner.SW, Corner.NW, 0, 9, "Tamped earth", 1));
        before.Shelters[0] = house with { Plan = plan };
        var planned = Next(before);
        Assert.Contains(planned.Events, e => e.Code == Act.UsedLane);
        var wall = new HomePiece(Corner.SW, Corner.NW, 0, 10, "Rammed earth", 1);
        before.Shelters[0] = house with { Plan = plan with { Wall = wall } };
        var blocked = Next(before);
        Assert.Equal(36, blocked.Camps![0].Street!.DetourAt);
        Assert.Equal(planned.People[0].Fatigue + 2, blocked.People[0].Fatigue);
        Assert.Contains(blocked.Events, e => e.Code == Act.CartDetour && e.Detail.Contains("wall raised at hour 10"));
        var opened = Next(blocked);
        Assert.Equal(Act.OpenedGate, opened.People[0].Goal.Code);
        Assert.Equal(37, opened.Camps![0].Street!.GateAt);
        Assert.Equal(0, opened.Camps[0].Shelter!.Branches);
        Assert.Equal(wall, opened.Shelters![0].Plan!.Wall);
        // Repeat the delivery with an empty shelf and the gate in place.
        opened.Camps[0] = opened.Camps[0] with { Reserve = null };
        var through = Next(opened);
        Assert.Contains(through.Events, e => e.Tick == 38 && e.Code == Act.UsedLane && e.Detail.Contains("gate from hour 37"));
        var bed = blocked.Camps[0].Shelter! with { Branches = 0 };
        blocked.Camps[0] = blocked.Camps[0] with { Shelter = bed, Woodpile = [new(0, Tree, 18)] };
        var waiting = Next(blocked);
        Assert.Null(waiting.Camps![0].Street!.GateAt);
        Assert.Single(waiting.Camps[0].Woodpile!);
    }

    [Fact]
    public void OneStormSiltsTheDrainAndTheNextCostsAnHourToClear()
    {
        var flooded = Next(Yard(Lane, 47));
        Assert.Equal(WeatherKind.Storm, flooded.Ecology!.At(Bed).Weather);
        Assert.Equal(48, flooded.Camps![0].Street!.RunoffAt);

        var protectedBed = Next(Yard(Lane with { DrainedAt = 25 }, 47));
        var silted = protectedBed.Camps![0].Street!;
        Assert.Equal(48, silted.SiltAt);
        Assert.Null(silted.RunoffAt);
        Assert.Contains(protectedBed.Events, e => e.Code == Act.UsedLane);
        var later = Next(Yard(silted, 407));
        var overflow = later.Camps![0].Street!;
        Assert.Equal(WeatherKind.Storm, later.Ecology!.At(Bed).Weather);
        Assert.Equal(408, overflow.RunoffAt);
        Assert.Contains(later.Events, e => e.Code == Act.CartDetour);

        // Once the weather clears, leave the loaded cart's two portions on the shelf.
        var dry = Yard(overflow, 433);
        dry.Camps![0] = dry.Camps[0] with { Reserve = later.Camps[0].Reserve };
        var cleared = Next(dry);
        Assert.Equal(Act.ClearedDrain, cleared.People[0].Goal.Code);
        Assert.Equal(3, cleared.People[0].Fatigue);
        Assert.Contains("silt from hour 48", cleared.People[0].Goal.Reason);
        Assert.Contains("hour 408", cleared.People[0].Goal.Reason);
        Assert.Equal(overflow with { RunoffAt = null, SiltAt = null, ClearedAt = 434 }, cleared.Camps![0].Street);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNextBuilderFacesTheLaneAndLeavesItOpen(bool well)
    {
        var before = Yard(Lane);
        before.Camps![0] = before.Camps[0] with { Well = well ? new(0, 7) : null, Commons = new(0, 22) };
        before.People[0] = before.People[0] with { Base = null, At = Tree };
        var after = Next(before);
        var plan = Assert.IsType<HomePlan>(after.Shelters![0].Plan);
        Assert.Equal(Corner.SW, plan.DoorEdge);
        Assert.NotEqual(Corner.SW, plan.WallEdge);
        Assert.Contains(well ? "to the well" : "to the meeting place", plan.Reason);
        Assert.Contains("hour 21", plan.Reason);
    }

    [Fact]
    public void ABuilderDeclinesAnOtherwiseShareableWallAcrossTheLane()
    {
        var before = Yard(null);
        var builder = before.People[0] with { Base = null, Home = Bed };
        var owner = before.People[0] with { Base = null, Id = 1, At = Tree };
        var house = before.Camps![0].Shelter! with
        {
            Site = Tree,
            Plan = new(HomeMethod.Build, 1, 8, Corner.NW, Corner.SW, null, 7, "The doorway faces north.",
                new(Corner.SW, Corner.NW, 1, 9, "Tamped earth", 1),
                new(Corner.SW, Corner.NW, 1, 10, "Rammed earth", 1),
                new(Corner.NW, Corner.NE, 1, 11, "Open passage", 1))
        };
        before = before with
        {
            People = [builder, owner],
            Shelters = [new(Bed, [], 2, false, []), house]
        };
        Assert.Equal(HomeMethod.Extend, Next(before).Shelters![0].Plan!.Method);
        before.Camps![0] = before.Camps[0] with { Street = Lane };
        var after = Next(before);
        var plan = Assert.IsType<HomePlan>(after.Shelters![0].Plan);
        Assert.Equal(HomeMethod.Build, plan.Method);
        Assert.NotEqual(Corner.NE, plan.WallEdge);
        Assert.DoesNotContain(after.Events, e => e.Code == Act.SharedWall);
    }

    [Fact]
    public void RestoreRejectsImpossibleApproachesAndWorkOutOfOrder()
    {
        var before = Yard(Lane);
        foreach (var impossible in new[]
        {
            Lane with { Approach = Bed }, Lane with { Approach = new(int.MinValue, 0) },
            Lane with { PavedAt = 18 }, Lane with { Trips = 1 }, Lane with { LastTripAt = 36 },
            Lane with { PavedAt = null, RunoffAt = 24 }, Lane with { ClearedAt = 25 },
            Lane with { SiltAt = 24 }, Lane with { DrainedAt = 23, RunoffAt = 24 },
            Lane with { DetourAt = 23 }, Lane with { GateAt = 30 }
        })
        {
            before.Camps![0] = before.Camps[0] with { Street = impossible };
            Assert.Contains("Invalid street", Assert.Throws<InvalidDataException>(() => World.Restore(before)).Message);
        }
        before.Camps![0] = before.Camps[0] with { Street = Lane };
        Assert.Throws<InvalidDataException>(() => World.ReplayIndex.Resume(
            new World(before.Seed, rules: RuleSet.ModularHomes), before));
    }
}
