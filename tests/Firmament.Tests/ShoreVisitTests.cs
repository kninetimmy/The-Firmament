using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class ShoreVisitTests
{
    private static World Run(int seed, int hours)
    {
        var world = new World(seed, rules: RuleSet.Boats);
        for (int i = 0; i < hours; i++) world.Advance();
        return world;
    }

    [Fact]
    public void APracticedSailorBringsRealFruitBackAcrossTheRiver()
    {
        var world = Run(1421, 435);
        var ashore = world.Observe();
        var visit = Assert.Single(ashore.Events, e => e.Tick == ashore.Tick && e.Code == Act.WentAshore);
        int id = visit.PersonId;
        var sailor = ashore.People[id];
        var trip = sailor.Voyage!;
        var patch = ashore.Patches[trip.Ashore!.Value];
        var launch = sailor.Boat!.Launch;
        Assert.True(sailor.Seamanship >= 2);
        Assert.Equal(new Cell(17, 14), launch);
        Assert.Equal(new Cell(14, 19), patch.Site);
        Assert.Equal(patch.Site, sailor.At);
        Assert.Equal(patch.Id, visit.PatchId);
        Assert.Null(trip.Cargo);
        Assert.Contains(ashore.Events, e => e.PersonId == id && e.Tick == visit.Tick &&
            e.Code == Act.Saw && e.PatchId == patch.Id);

        var before = World.Revisit(ashore, visit.Tick - 1, TestContext.Current.CancellationToken).People[id];
        Assert.Equal(trip.Course[^1], before.At);
        Assert.Equal(1, before.At.Distance(sailor.At, true));
        Assert.Equal(before.Trail ?? [], sailor.Trail ?? []);
        var map = new Frontier(ashore.Seed, planet: true, waterways: true);
        Assert.All(trip.Course, c => Assert.True(Frontier.Water(map.Terrain(c))));
        Assert.False(Frontier.Water(map.Terrain(patch.Site)));

        world.Advance();
        var packed = world.Observe();
        var loaded = packed.People[id];
        Assert.Equal(Act.LoadedBoat, loaded.Goal.Code);
        Assert.Equal(patch.Site, loaded.At);
        Assert.Equal(patch.Portions - 1, packed.Patches[patch.Id].Portions);
        Assert.True(packed.Patches[patch.Id].Portions >= 1);
        var cargo = Assert.IsType<Provision>(loaded.Voyage!.Cargo);
        Assert.Equal(new Provision(patch.Id, packed.Tick), cargo);
        Assert.Equal(sailor.Hunger + 1, loaded.Hunger);

        var restored = World.Restore(JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(packed))!);
        var previous = loaded;
        for (int i = 0; i < trip.Course.Length + 2 && previous.Voyage != null; i++)
        {
            world.Advance();
            restored.Advance();
            var person = world.Observe().People[id];
            Assert.Equal(before.Trail ?? [], person.Trail ?? []);
            Assert.InRange(person.At.Distance(previous.At, true), 0, 1);
            if (i == 0) Assert.Equal(Act.Reboarded, person.Goal.Code);
            if (person.Voyage is { } returning)
            {
                Assert.Null(returning.Ashore);
                Assert.Equal(cargo, returning.Cargo);
                Assert.Equal(trip.Course[returning.ReturnIndex!.Value], person.At);
                Assert.Equal(previous.Hunger + 1, person.Hunger);
            }
            previous = person;
        }
        Assert.Null(previous.Voyage);
        Assert.Equal(launch, previous.At);
        Assert.Equal(0, previous.Hunger);
        var final = world.Observe();
        Assert.Single(final.Events, e => e.PersonId == id && e.Tick == final.Tick &&
            e.Code == Act.DeliveredCargo && e.PatchId == patch.Id && e.RiverStep == launch);
        Assert.Equal([Act.WentAshore, Act.LoadedBoat, Act.Reboarded, Act.DeliveredCargo],
            final.Events.Where(e => e.PersonId == id && e.Tick >= visit.Tick && World.IsBoatEvent(e) &&
                e.Code is Act.WentAshore or Act.LoadedBoat or Act.Reboarded or Act.DeliveredCargo).Select(e => e.Code));
        Assert.Equal(JsonSerializer.Serialize(final), JsonSerializer.Serialize(restored.Observe()));
    }

    // Put a solo sailor at the end of a connected course on seed 1408, one
    // stroke away from two real portions. Ordinary sight and claims run next.
    private static (World World, Person[] People) AtFarBank(int hour = 6)
    {
        var world = Run(1408, hour);
        var people = (Person[])typeof(World).GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(world)!;
        var launch = new Cell(32, 8);
        var voyage = new BoatVoyage(hour - 5,
            [new(32, 9), new(32, 10), new(31, 10), new(31, 11), new(30, 11), new(30, 12)], null);
        people[0] = people[0] with
        {
            At = voyage.Course[^1],
            Home = launch,
            Trail = [launch],
            Hunger = 1,
            Thirst = 1,
            Fatigue = 1,
            Boat = new(launch, launch, false, 0, voyage.Since),
            Voyage = voyage,
            Seamanship = 2
        };
        return (world, people);
    }

    [Theory]
    [InlineData(1, 1, 1, 1)]
    [InlineData(2, 36, 1, 1)]
    [InlineData(2, 1, 30, 1)]
    [InlineData(2, 1, 1, 38)]
    public void SightAloneIsInsufficientForALanding(int skill, int hunger, int thirst, int fatigue)
    {
        var (world, people) = AtFarBank();
        people[0] = people[0] with { Seamanship = skill, Hunger = hunger, Thirst = thirst, Fatigue = fatigue };
        world.Advance();
        var snapshot = world.Observe();
        Assert.Contains(people[0].Memory, s => s.Tick == snapshot.Tick && s.Portions == 2 &&
            snapshot.Patches[s.PatchId].Site == new Cell(30, 13));
        Assert.Null(people[0].Voyage!.Ashore);
    }

    [Fact]
    public void HungryClaimantEatsFirstAndTheSailorLeavesTheLastPortion()
    {
        var (world, people) = AtFarBank();
        world.Advance();
        int patch = people[0].Voyage!.Ashore!.Value;
        Assert.Equal(2, world.Observe().Patches[patch].Portions);
        people[1] = people[1] with { At = people[0].At, Hunger = 100, Thirst = 1, Memory = [] };
        world.Advance();
        Assert.Equal(Act.Ate, people[1].Goal.Code);
        Assert.Equal(patch, people[1].Goal.PatchId);
        Assert.Equal(Act.NoSurplus, people[0].Goal.Code);
        Assert.Equal(1, world.Observe().Patches[patch].Portions);
        Assert.Null(people[0].Voyage!.Cargo);
        world.Advance();
        Assert.Equal(Act.Reboarded, people[0].Goal.Code);
        Assert.Null(people[0].Voyage!.Cargo);
    }

    [Fact]
    public void AStormCanWashOutTheLoadBeforeTheBoatReturns()
    {
        var (world, people) = AtFarBank(285);
        world.Advance();
        world.Advance();
        var cargo = Assert.IsType<Provision>(people[0].Voyage!.Cargo);
        for (int i = 0; i < 7; i++) world.Advance();
        var entries = world.ReadJournal().Events.Where(e => e.PersonId == 0 && e.Tick > cargo.PackedAt);
        Assert.Single(entries, e => e.Code == Act.LostCargo && e.PatchId == cargo.PatchId);
        Assert.Contains(entries, e => e.Code == Act.LostCargo && World.IsBoatEvent(e));
        Assert.DoesNotContain(entries, e => e.Code == Act.DeliveredCargo);
        Assert.Null(people[0].Boat);
        Assert.Null(people[0].Voyage);
        Assert.Equal(new Cell(32, 8), people[0].At);
        Assert.Equal(10, people[0].Hunger);
    }
}
