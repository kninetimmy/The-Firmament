using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class BoatTests
{
    private static World Run(int seed, int through, RuleSet rules = RuleSet.Boats)
    {
        var world = new World(seed, rules: rules);
        for (int i = 0; i < through; i++) world.Advance();
        return world;
    }

    private static Person At(Snapshot journal, int hour, int person) =>
        World.Revisit(journal, hour, TestContext.Current.CancellationToken).People[person];

    [Fact]
    public void AForagerBuildsLaunchesAndBringsFishBackAlongTheSameWater()
    {
        var journal = Run(1422, 330).Observe();
        var catchEntry = journal.Events.First(e => e.Code == Act.Fished);
        int id = catchEntry.PersonId;
        var launch = journal.Events.Last(e => e.PersonId == id && e.Code == Act.LaunchedBoat && e.Tick < catchEntry.Tick);
        var built = journal.Events.Last(e => e.PersonId == id && e.Code == Act.BuiltBoat && e.Tick < launch.Tick);
        var land = journal.Events.First(e => e.PersonId == id && e.Code == Act.LandedBoat && e.Tick > catchEntry.Tick);
        var boat = Assert.IsType<ShoreBoat>(At(journal, built.Tick, id).Boat);
        var beforeBuild = At(journal, built.Tick - 1, id);
        Assert.Equal(1, beforeBuild.Boat!.WorkLeft);
        Assert.True(At(journal, built.Tick, id).Fatigue >= beforeBuild.Fatigue + 2);
        Assert.Equal(0, boat.WorkLeft);
        Assert.Contains(journal.Events, e => e.PersonId == id && e.Code == Act.TriedSkill &&
            e.Tick <= built.Tick - 3 && (e.RiverStep == boat.MaterialFrom || e.Tree == boat.MaterialFrom));

        var afterLaunch = At(journal, launch.Tick, id);
        var carrying = At(journal, catchEntry.Tick, id);
        var afterLand = At(journal, land.Tick, id);
        Assert.Equal(boat.Launch, At(journal, launch.Tick - 1, id).At);
        Assert.NotNull(afterLaunch.Voyage!.WaterFrom);
        Assert.Equal(carrying.At, carrying.Voyage!.FishFrom);
        Assert.Equal(catchEntry.RiverStep, carrying.At);
        Assert.True(afterLand.Hunger < At(journal, land.Tick - 1, id).Hunger);
        Assert.True(afterLand.Seamanship > 0);
        Assert.Equal(boat.Launch, afterLand.At);
        Assert.Null(afterLand.Voyage);

        var water = new Frontier(journal.Seed, journal.Wraps, journal.Level.HasWaterways);
        var course = carrying.Voyage.Course;
        Assert.Equal(afterLand.Boat!.LastCourse, course.AsEnumerable());
        var returnSteps = journal.Events.Where(e => e.PersonId == id && e.Tick > catchEntry.Tick &&
            e.Tick < land.Tick && e.Code == Act.Paddled);
        Assert.Equal(course.Take(course.Length - 1).Reverse(), returnSteps.Select(e => e.RiverStep!.Value));
        foreach (var cell in course)
            Assert.True(Frontier.Water(water.Terrain(cell)));
        var previous = At(journal, launch.Tick - 1, id);
        foreach (int hour in Enumerable.Range(launch.Tick, land.Tick - launch.Tick + 1))
        {
            var p = At(journal, hour, id);
            Assert.Equal(previous.Trail ?? [], p.Trail ?? []);
            Assert.InRange(p.At.Distance(previous.At, journal.Wraps), 0, 1);
            previous = p;
        }

        var nextCatch = journal.Events.First(e => e.PersonId == id && e.Code == Act.Fished && e.Tick > land.Tick);
        Assert.True(At(journal, nextCatch.Tick, id).Voyage!.Course.Length > course.Length);
        Assert.Contains(journal.Events, e => e.Code == Act.SawWater && World.IsBoatEvent(e) &&
            e.RiverStep is Cell cell && water.Terrain(cell) == 'l');
        Assert.DoesNotContain(Run(1422, 100, RuleSet.ExpeditionParties).Observe().Events, World.IsBoatEvent);
    }

    [Fact]
    public void AFailedHullReturnsTheVoyagerButLosesTheMaterialAndCatch()
    {
        var journal = Run(1430, 100).Observe();
        var lost = journal.Events.First(e => e.Code == Act.BoatLost);
        int id = lost.PersonId;
        var turned = journal.Events.Last(e => e.PersonId == id && e.Code == Act.TurnedBoat && e.Tick < lost.Tick);
        var damaged = At(journal, turned.Tick, id);
        var landed = At(journal, lost.Tick, id);
        Assert.True(damaged.Voyage!.Damaged);
        Assert.Null(damaged.Voyage.FishFrom);
        Assert.Null(landed.Boat);
        Assert.Null(landed.Voyage);
        Assert.Equal(damaged.Seamanship, landed.Seamanship);
        Assert.Equal(damaged.Boat!.Launch, landed.At);
        Assert.Equal(1, landed.At.Distance(At(journal, lost.Tick - 1, id).At, true));
        Assert.Contains(journal.Events, e => e.Tick == lost.Tick && e.Code == Act.LandedBoat && e.PersonId == id);
    }

    [Fact]
    public void ACoastalForagerBuildsFromDriftwoodAndFishesWithoutDrinkingSaltWater()
    {
        const int seed = 1422;
        var beach = new Cell(496, -2960);
        var map = new Frontier(seed, planet: true, waterways: true);
        Assert.Equal('b', map.Terrain(beach));
        Assert.DoesNotContain(map.Neighbors(beach), c => Frontier.Fresh(map.Terrain(c)));

        // Start an otherwise ordinary adult at a known salt beach. The founding
        // valley is inland and never supplies a short coastal test fixture.
        var world = new World(seed, rules: RuleSet.Boats);
        var people = (Person[])typeof(World).GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(world)!;
        people[0] = people[0] with
        {
            Home = beach,
            At = beach,
            Trail = [beach],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 0,
            Pursuit = new(Ambition.Explore, 0),
            Seamanship = 2,
            Goal = new(Act.Ate, "Finished a meal near the coast.", 0)
        };
        var entries = new List<Person>();
        for (int i = 0; i < 13; i++)
        {
            world.Advance();
            entries.Add(world.Observe().People[0]);
        }

        var voyage = entries.Where(p => p.Voyage != null).ToArray();
        Assert.NotEmpty(voyage);
        Assert.All(voyage, p =>
        {
            Assert.Equal('o', map.Terrain(p.At));
            Assert.Null(p.Voyage!.WaterFrom);
            Assert.InRange(p.Voyage.Course.Length, 1, 4);
        });
        Assert.Contains(voyage, p => p.Voyage!.FishFrom != null);
        Assert.Equal(beach, entries[^1].At);
        Assert.Null(entries[^1].Voyage);
        Assert.Equal(0, entries[^1].Hunger);
        Assert.DoesNotContain(world.ReadJournal().Events, e => e.PersonId == 0 && e.Code == Act.Drank);
    }

    [Fact]
    public void SeeingPearsAcrossTheWaterDoesNotStopASailorScoutingOnFoot()
    {
        var world = new World(1398, regrowth: false, RuleSet.Boats);
        for (int i = 0; i < 388; i++) world.Advance();
        var sailor = world.Observe().People.Single(p => p.Name == "Bela");
        Assert.NotNull(sailor.Voyage);
        var pears = sailor.Memory.Where(m => m.Portions > 0).ToArray();
        Assert.Equal([new Sighting(12, 2, 388), new Sighting(13, 4, 387)], pears);

        for (int i = 388; i < 449; i++) world.Advance();
        var back = world.Observe().People[sailor.Id];
        Assert.Null(back.Voyage);
        Assert.Equal(pears, back.Memory.Where(m => m.Portions > 0));
        Assert.Equal(Act.Scouting, back.Goal.Code);
        Assert.Contains("no walk", back.Goal.Reason);
        for (int i = 449; i < 580; i++) world.Advance();
        Assert.NotEqual(Act.Starved, world.Observe().People[sailor.Id].Goal.Code);
    }

    [Fact]
    public void ReplayAndRestoringAnAfloatCheckpointKeepTheSameBoatHistory()
    {
        var world = Run(1422, 420);
        var full = world.Observe();
        var launch = full.Events.First(e => e.Code == Act.LaunchedBoat && e.Tick >= Frontier.HoursPerYear / 2 + 1);
        int hour = launch.Tick;
        var original = Run(1422, hour).Observe();
        var replayed = World.Revisit(full, hour, TestContext.Current.CancellationToken);
        string state = JsonSerializer.Serialize(original);
        Assert.Equal(state, JsonSerializer.Serialize(replayed));
        var restored = World.Restore(JsonSerializer.Deserialize<Snapshot>(state)!);
        Assert.NotNull(restored.Observe().People[launch.PersonId].Voyage);

        for (int i = hour; i < full.Tick; i++) restored.Advance();
        string complete = JsonSerializer.Serialize(full);
        Assert.Equal(complete, JsonSerializer.Serialize(restored.Observe()));
        Assert.Equal(complete, JsonSerializer.Serialize(World.Revisit(full, full.Tick, TestContext.Current.CancellationToken)));
    }
}
