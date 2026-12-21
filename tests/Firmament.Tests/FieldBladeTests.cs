using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class FieldBladeTests
{
    private static readonly Cell Site = new(15086, -7618);

    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static Camp Bench(Snapshot snapshot) => snapshot.Camps!.Single(c => c.Site == Site);

    private static T Field<T>(World world, string name) =>
        (T)typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    [Fact]
    public void PublishedActionsAndOlderHistoriesStayDistinct()
    {
        Act[] actions = [Act.MadeBlade, Act.ThinnedRow, Act.RepairedBlade, Act.LostBlade];
        Assert.Equal(Enumerable.Range(288, 4), actions.Select(a => (int)a));
        var old = new World().Observe();
        foreach (var action in actions)
        {
            var e = new Incident(0, 0, action, "Hammered a blade.");
            Assert.True(World.IsSettlementEvent(e));
            Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [.. old.Events, e] }));
        }

        var earlier = new World(2326, rules: RuleSet.Copper);
        var current = new World(2326, rules: RuleSet.DurableTools);
        Assert.Equal(Reach(earlier, 1443).Events, Reach(current, 1443).Events);
        var hand = Bench(Reach(earlier, 1467));
        Assert.Equal(2, hand.Beads);
        Assert.Equal(2, hand.Field!.Portions);
        Assert.DoesNotContain("Blade", JsonSerializer.Serialize(hand));
        var cut = Bench(Reach(current, 1467));
        Assert.Equal(3, cut.Field!.Portions);
        Assert.Equal(1, cut.Beads);
        Assert.Equal(new FieldBlade(new(118, 1254), new(92, 1444), 2, 1, new(76, 1447)), cut.Blade);
        Assert.Equal(cut.Blade, cut.Field.Blade);
    }

    [Fact]
    public void WearSurvivesReplayAndOneHourRestoresTheSameBlade()
    {
        var world = new World(2326, rules: RuleSet.DurableTools);
        var dull = Reach(world, 1519);
        var worn = Bench(dull).Blade!;
        Assert.Equal(2, worn.Uses);
        Assert.Equal(2, worn.Capacity);
        Assert.Contains(dull.Events, e => e.Tick == 1515 && e.Code == Act.CropFailed &&
            e.Blade?.Uses == 1 && e.Detail.Contains("1 portion lost"));
        var restored = World.Restore(dull);
        var before = Bench(Reach(world, 1633));
        var after = Reach(world, 1634);
        var repair = Assert.Single(after.Events, e => e.Code == Act.RepairedBlade);
        Assert.Equal((92, 1634, Site), (repair.PersonId, repair.Tick, repair.CampSite));
        Assert.Equal(worn with { Repair = new(92, 1634), Uses = 0 }, repair.Blade);
        Assert.Equal(before.Beads, Bench(after).Beads);
        Assert.Equal(Act.RepairedBlade, after.People[92].Goal.Code);
        var next = Reach(world, 1637);
        Assert.Equal(repair.Blade! with { Uses = 1, LastUse = new(76, 1637) }, Bench(next).Blade);
        Assert.Equal(JsonSerializer.Serialize(next), JsonSerializer.Serialize(Reach(restored, 1637)));
        var earlier = World.Revisit(next, 1519, TestContext.Current.CancellationToken);
        Assert.Equal(worn, Bench(earlier).Blade);
    }

    [Fact]
    public void ATrainedMakersEdgeStillCutsOnTheThirdRow()
    {
        var world = new World(2326, rules: RuleSet.DurableTools);
        Reach(world, 1443);
        var people = Field<Person[]>(world, "people");
        // Isolate the effect of prior instruction on the same maker at the same bench.
        var maker = people[92];
        people[92] = maker with { Smelting = maker.Smelting! with { Lesson = new(118, 1254, 1300) } };
        var state = Reach(world, 1637);
        var blade = Bench(state).Blade!;
        Assert.Equal((4, 3), (blade.Capacity, blade.Uses));
        Assert.Null(blade.Repair);
        Assert.DoesNotContain(state.Events, e => e.Code == Act.RepairedBlade);
    }

    [Fact]
    public void AThirdPortionCanFeedSomeoneAndFrostCanStillDestroyTheCrop()
    {
        var sharp = new World(2326, rules: RuleSet.DurableTools);
        var dull = new World(2326, rules: RuleSet.DurableTools);
        Reach(sharp, 2776);
        var before = Bench(Reach(dull, 2776));
        var camps = Field<List<Camp>>(dull, "camps");
        int index = camps.FindIndex(c => c.Site == Site);
        // Change only the available edge after the last chance to repair it.
        camps[index] = before with { Blade = before.Blade! with { Uses = before.Blade!.Capacity } };
        var cut = Reach(sharp, 2815);
        var hand = Reach(dull, 2815);
        int[] Meals(Snapshot view) => ValleyClock.CampEvents(view, Site, 2815)
            .Where(e => e.Tick > 2776 && e.Code == Act.Harvested).Select(e => e.PersonId).ToArray();
        Assert.Equal([76, 10, 92], Meals(cut));
        Assert.Equal([76, 10], Meals(hand));
        Assert.Contains(hand.Events, e => e.Tick == 2777 && e.PersonId == 10 && e.Code == Act.TendedCrop);
        var frost = Reach(sharp, 3192);
        Assert.Contains(frost.Events, e => e.Code == Act.CropFailed && e.Tick == 3192 &&
            e.Blade?.LastUse == new BladeWork(10, 3154) && e.Detail.Contains("frost"));
    }
}
