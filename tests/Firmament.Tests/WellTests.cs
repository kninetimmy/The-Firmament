using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class WellTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static Person[] People(World world) =>
        (Person[])typeof(World).GetField("people", Private)!.GetValue(world)!;

    // Start a solo builder ten steps from home. Both woodland sites have wild
    // pears within reach, but neither has a river or spring along this trail.
    private static (World World, Person[] People) OnFoot(int x, RuleSet rules = RuleSet.Outposts)
    {
        var world = new World(1422, rules: rules);
        var people = People(world);
        var trail = Enumerable.Range(x, 11).Reverse().Select(i => new Cell(i, -20)).ToArray();
        people[0] = people[0] with
        {
            At = trail[^1],
            Home = trail[0],
            Trail = trail,
            Memory = [],
            Hunger = 0,
            Thirst = 0,
            Lesson = new(1, null),
            Trek = new(0, trail[0], 0, null, null, 2)
        };
        return (world, people);
    }

    [Fact]
    public void DiggingCostsAnHourAndLeavesWaterButNoMealOrHome()
    {
        var (world, people) = OnFoot(38);
        var before = people[0];
        world.Advance();
        var digger = people[0];
        Assert.Equal(Act.DugWell, digger.Goal.Code);
        Assert.Equal(before.At, digger.At);
        Assert.Equal(before.Trek, digger.Trek);
        Assert.Equal(before.Trail, digger.Trail);
        Assert.Equal(2, digger.Fatigue);
        Assert.Equal(2, digger.Thirst);
        Assert.Equal(1, digger.Hunger);
        Assert.Null(digger.Base);
        var dug = world.Observe();
        var site = Assert.Single(dug.Camps!);
        Assert.Equal(new Well(0, 1), site.Well);
        Assert.Equal(0, site.Uses);
        Assert.Null(site.Reserve);
        Assert.Null(site.Origin);
        Assert.Equal(site.Site, Assert.Single(digger.KnownWells));
        Assert.Single(dug.Events, e => e.Code == Act.FoundWater && e.CampSite == site.Site);

        world.Advance();
        Assert.Equal(Act.FilledSkin, people[0].Goal.Code);
        Assert.Equal(site.Site, people[0].Trek!.WaterFrom);
        world.Advance();
        Assert.Equal(Act.Ate, people[0].Goal.Code);
        world.Advance();
        Assert.Equal(Act.Adopt, people[0].Goal.Code);
        Assert.Equal(site.Site, people[0].Base!.Site);
        var bed = Assert.Single(world.Observe().Camps!);
        Assert.Equal(4, bed.Founded);
        Assert.Equal(site.Well, bed.Well);
        Assert.Equal(1, bed.Uses);
        Assert.Equal(0, site.Uses);
    }

    [Fact]
    public void DryGroundCostsTheSameWorkAndEarlierRulesNeverDig()
    {
        var (world, people) = OnFoot(41);
        world.Advance();
        Assert.Equal(Act.DryWell, people[0].Goal.Code);
        Assert.Equal(2, people[0].Fatigue);
        Assert.Equal(new Cell(41, -20), people[0].At);
        Assert.Empty(world.Observe().Camps!);
        Assert.True(people[0].KnownWells.IsDefault);

        var (control, _) = OnFoot(38, RuleSet.Curiosity);
        control.Advance();
        var old = control.Observe();
        Assert.DoesNotContain(old.Events, e => e.Code is Act.DugWell or Act.FoundWater or Act.DryWell);
        string json = JsonSerializer.Serialize(old);
        Assert.DoesNotContain("KnownWells", json);
        Assert.DoesNotContain("\"Orchard\":", json);
    }

    [Fact]
    public void OnlyAWitnessCanRouteBackToTheWellAndDrink()
    {
        var (world, people) = OnFoot(38);
        var well = people[0].At;
        var near = new Cell(39, -20);
        var far = new Cell(40, -20);
        people[1] = people[1] with
        {
            Home = near,
            At = near,
            Trail = [near, far],
            Hunger = 0,
            Thirst = 0,
            Fatigue = 12,
            Goal = new(Act.Resting, "Asleep beside the trail.", 0)
        };
        world.Advance();
        var witness = people[1] with { At = far, Thirst = 46 };
        Assert.Equal(well, Assert.Single(witness.KnownWells));
        var route = typeof(World).GetMethod("WaterRoute", Private)!;
        List<Cell> course = [];
        var unwitnessed = witness with { KnownWells = default, Trail = [well, near, far] };
        Assert.Null(route.Invoke(world, [unwitnessed, course]));
        Assert.Empty(course);
        Assert.NotNull(route.Invoke(world, [witness, course]));
        Assert.Equal([near, well], course);
        Assert.DoesNotContain(well, witness.Trail!);

        people[1] = witness;
        world.Advance();
        Assert.Equal(near, people[1].At);
        world.Advance();
        Assert.Equal(well, people[1].At);
        Assert.Contains(well, people[1].Trail!);
        world.Advance();
        Assert.Equal(Act.Drank, people[1].Goal.Code);
        Assert.Contains("well", people[1].Goal.Reason);
        Assert.Equal(0, people[1].Thirst);
    }

    [Fact]
    public void ACaravanPaysForASeedAndWaitsForFruitOnASaltBeach()
    {
        var world = new World(1422, rules: RuleSet.Caravans);
        var people = People(world);
        var tree = world.Observe().Patches[1];
        people[0] = people[0] with
        {
            At = tree.Site,
            Hunger = 0,
            Thirst = 0,
            Lesson = new(1, null),
            Trek = new(0, tree.Site, 0, null, null, 2) { Caravan = new("Looking for room.", [tree.Site], []) }
        };
        world.Advance();
        Assert.Equal(Act.PackedCaravan, people[0].Goal.Code);
        Assert.Equal(tree.Portions - 1, world.Observe().Patches[tree.Id].Portions);
        world.Advance();
        var ration = Assert.Single(people[0].Trek!.Caravan!.Stores);
        Assert.Equal(tree.Id, ration.PatchId);

        // Stage only the long walk. The traveller has to find water, sow,
        // claim the first meal and adopt the bed through ordinary decisions.
        var beach = new Cell(496, -2960);
        var inland = new Cell(497, -2960);
        var land = new Frontier(1422, planet: true, waterways: true);
        Assert.Equal('b', land.Terrain(beach));
        Assert.DoesNotContain(land.Neighbors(beach), c => Frontier.Fresh(land.Terrain(c)));
        people[0] = people[0] with { Home = inland, At = beach, Trail = [inland, beach] };
        world.Advance();
        Assert.Equal(Act.DugWell, people[0].Goal.Code);
        Assert.Equal(ration, Assert.Single(people[0].Trek!.Caravan!.Stores));
        world.Advance();
        Assert.Equal(Act.FilledSkins, people[0].Goal.Code);
        world.Advance();
        var planted = world.Observe();
        Assert.Equal(Act.PlantedOrchard, planted.People[0].Goal.Code);
        Assert.Empty(planted.People[0].Trek!.Caravan!.Stores);
        var patch = Assert.Single(planted.Patches, p => p.Site == beach);
        Assert.Equal(0, patch.Portions);
        Assert.Equal(new Orchard(0, tree.Id, planted.Tick, planted.Tick + 24), patch.Orchard);
        Assert.Single(planted.Events, e => e.Code == Act.PlantedOrchard && e.PatchId == patch.Id);
        Assert.Null(people[0].Base);

        for (int i = 0; i < 23; i++) world.Advance();
        Assert.Equal(0, world.Observe().Patches[patch.Id].Portions);
        world.Advance();
        var ripe = world.Observe();
        Assert.Single(ripe.Events, e => e.Code == Act.OrchardFruited && e.Tick == ripe.Tick && e.PatchId == patch.Id);
        Assert.Equal(Act.Ate, people[0].Goal.Code);
        Assert.Equal(1, ripe.Patches[patch.Id].Portions);
        world.Advance();
        Assert.Equal(new CampBase(beach, patch.Id, ripe.Tick + 1), people[0].Base);
        Assert.Single(world.Observe().Camps!, c => c.Site == beach && c.Uses == 1 && c.Well != null);
    }
}
