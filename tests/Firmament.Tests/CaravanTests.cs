using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CaravanTests
{
    private static Snapshot Through(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void CoraPaysForADriedRationAndCannotTakeTheLastPortion()
    {
        var world = new World(1421, rules: RuleSet.Caravans);
        var before = Through(world, 117);
        var cora = before.People.Single(p => p.Name == "Cora");
        var packed = Through(world, 118);
        var load = packed.People[cora.Id].Trek!;
        Assert.NotNull(load.Caravan);
        var portion = load.Food!;
        Assert.Equal(118, portion.PackedAt);
        Assert.True(packed.Patches[portion.PatchId].Portions > 0);
        Assert.Empty(load.Caravan.Stores);
        Assert.Null(portion.DriedAt);

        var dried = Through(world, 119).People[cora.Id];
        Assert.Equal(Act.PreservedFood, dried.Goal.Code);
        Assert.Equal(cora.At, dried.At);
        Assert.Null(dried.Trek!.Food);
        var ration = Assert.Single(dried.Trek.Caravan!.Stores);
        Assert.Equal(portion with { DriedAt = 119 }, ration);
        Assert.Equal(118 + 14 * 24, ration.SpoilsAt);

        var shortfall = World.Restore(before);
        var patches = Field<Patch[]>(shortfall, "patches");
        patches[portion.PatchId] = patches[portion.PatchId] with { Portions = 1 };
        var stayed = Through(shortfall, 118);
        Assert.Null(stayed.People[cora.Id].Trek?.Caravan);
        Assert.Equal(1, stayed.Patches[portion.PatchId].Portions);
        var earlier = Through(new World(1421, rules: RuleSet.Outposts), 119);
        Assert.DoesNotContain(earlier.Events, e => e.Code == Act.PackedCaravan);
    }

    [Fact]
    public void AnOverlandJourneyResumesFromItsActualFootsteps()
    {
        var world = new World(1421, rules: RuleSet.TradeRoutes);
        var camp = Through(world, 400);
        var traveller = camp.People.Single(p => p.Name == "Una");
        var trek = Assert.IsType<Trek>(traveller.Trek);
        var road = Assert.IsType<Caravan>(trek.Caravan);
        Assert.Equal(trek.From, road.Course[0]);
        Assert.Equal(traveller.At, road.Course[^1]);
        Assert.All(road.Course.Zip(road.Course.Skip(1)), step =>
            Assert.Equal(1, step.First.Distance(step.Second, true)));
        var resumed = World.Restore(camp);
        var final = Through(resumed, 600);
        Assert.Equal(JsonSerializer.Serialize(Through(world, 600)), JsonSerializer.Serialize(final));
        var before = World.Revisit(final, 400, TestContext.Current.CancellationToken);
        Assert.Equal(road.Course, before.People[traveller.Id].Trek!.Caravan!.Course);
        var forged = traveller with { Trek = trek with { Caravan = road with { Drinks = 99 } } };
        camp.People[traveller.Id] = forged;
        Assert.Throws<InvalidDataException>(() => World.Restore(camp));
    }

    [Fact]
    public void SolLearnsUnasMapWithoutSeeingTheDistantFruit()
    {
        var world = new World(1421, rules: RuleSet.TradeRoutes);
        var moved = Through(world, 2400);
        var dev = moved.People.Single(p => p.Name == "Dev");
        var wren = moved.People.Single(p => p.Name == "Wren");
        Assert.Equal(wren.At, dev.At);
        Assert.Equal(new Cell(-118, -11), dev.BirthHome);
        Assert.Equal(1, dev.Home.Distance(wren.Base!.Site, true));
        Assert.Equal(dev.Home, moved.Shelters![dev.Id].Site);
        Assert.Contains(moved.Events, e => e.Code == Act.MovedPlot && e.PersonId == dev.Id && e.Tick == moved.Tick);
        var before = Through(world, 3242);
        var student = before.People.Single(p => p.Name == "Sol");
        var teacher = before.People.Single(p => p.Name == "Una");
        Assert.Null(student.Road);
        var map = Assert.IsType<Road>(teacher.Road);
        var learned = Through(world, 3243);
        var pupil = learned.People[student.Id];
        Assert.Equal(Act.LearnedRoad, pupil.Goal.Code);
        Assert.Equal(teacher.Id, pupil.Road!.TeacherId);
        Assert.Equal(map.MappedAt, pupil.Road.MappedAt);
        Assert.Equal(map.Course, pupil.Road.Course);
        Assert.Equal(student.Trail, pupil.Trail);
        Assert.Equal(student.Memory.Select(m => m.PatchId), pupil.Memory.Select(m => m.PatchId));
        Assert.Equal(Act.TaughtRoad, learned.People[teacher.Id].Goal.Code);
    }
}
