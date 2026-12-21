using System.Reflection;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class IrrigationTests
{
    private static readonly Cell Bank = new(15088, -7626);
    private static readonly Cell Lower = new(15088, -7628);

    private static Snapshot Reach(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    private static FieldPlot Row(Snapshot snapshot, Cell site) => snapshot.Camps!.Single(c => c.Site == site).Field!;

    [Fact]
    public void CanalActionsAreSettlementHistoryOnlyUnderTheNewRules()
    {
        Act[] actions = [Act.DugCanal, Act.OpenedCanal, Act.Irrigated, Act.ReceivedRunoff, Act.DryCanal, Act.ExhaustedFlow];
        Assert.Equal(Enumerable.Range(316, 6), actions.Select(a => (int)a));
        var old = new World().Observe();
        foreach (var action in actions)
        {
            var incident = new Incident(0, 0, action, "Worked on the canal.");
            Assert.True(World.IsSettlementEvent(incident));
            Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = [.. old.Events, incident] }));
        }

        var earlier = new World(2326, rules: RuleSet.Construction);
        var current = new World(2326, rules: RuleSet.Irrigation);
        Assert.Equal(Reach(earlier, 28).Events, Reach(current, 28).Events);
        Assert.Equal(Act.DugCanal, Reach(current, 29).People[98].Goal.Code);
        var dry = Reach(earlier, 96);
        Assert.Equal(2, Row(dry, Bank).Portions);
        Assert.Equal(2, Row(dry, Lower).Portions);
        Assert.DoesNotContain("Canal", JsonSerializer.Serialize(Row(dry, Bank)));
        Assert.DoesNotContain(dry.Events, e => e.Diversion != null);
        var forged = old.Events.ToArray();
        forged[0] = forged[0] with { Diversion = Row(Reach(current, 84), Bank).Diversion };
        Assert.Throws<InvalidDataException>(() => World.Restore(old with { Events = forged }));
    }

    [Fact]
    public void TwoHoursAtTheBankSupplyTwoRowsAndBothAccountsSurviveReopening()
    {
        var world = new World(2326, rules: RuleSet.Irrigation);
        var tended = Reach(world, 76);
        var first = Reach(world, 77);
        Assert.Equal(Bank, first.People[109].At);
        Assert.Equal(Act.DugCanal, first.People[109].Goal.Code);
        Assert.Equal(tended.People[109].Fatigue + 2, first.People[109].Fatigue);
        Assert.Null(Row(first, Bank).Canal!.Opened);
        var reopened = World.Restore(first);
        var opened = Reach(world, 78);
        Assert.Equal(Act.OpenedCanal, opened.People[109].Goal.Code);
        Assert.Equal(first.People[109].Fatigue + 2, opened.People[109].Fatigue);
        var canal = new Canal(Bank, new(15089, -7626), 109, new(109, 77), new(109, 78));
        Assert.Equal(canal, Row(opened, Bank).Canal);

        var before = Reach(world, 83);
        var pulse = Reach(world, 84);
        var water = new Diversion(canal, 84, 2, 0, Lower, 42);
        foreach (var site in new[] { Bank, Lower })
        {
            var row = Row(before, site);
            Assert.Equal((72, 76, 2, 0), (row.SownAt, row.TendedAt, row.Yield, row.Portions));
            Assert.Equal(row with { Yield = 3, Diversion = water }, Row(pulse, site));
            var account = Assert.Single(ValleyClock.CampEvents(pulse, site, 84), e => e.Tick == 84 && e.Diversion != null);
            Assert.Equal(site == Bank ? Act.Irrigated : Act.ReceivedRunoff, account.Code);
            Assert.Equal(row.GrowerId, account.PersonId);
            Assert.Equal(water, account.Diversion);
        }
        Assert.NotEqual(Lower, pulse.People[42].At);
        var ripe = Reach(world, 96);
        Assert.Equal(3, Row(ripe, Bank).Portions);
        Assert.Equal(3, Row(ripe, Lower).Portions);
        Assert.Equal(JsonSerializer.Serialize(ripe), JsonSerializer.Serialize(Reach(reopened, 96)));
        Assert.Null(Row(World.Revisit(ripe, 83, TestContext.Current.CancellationToken), Lower).Diversion);
        var spoiled = Reach(world, 144);
        Assert.Equal(2, spoiled.Events.Count(e => e.Code == Act.CropFailed && e.Diversion == water &&
            e.Detail.Contains("3 portions lost")));
    }

    [Fact]
    public void SummerSeepageCanWasteTheOnlyMeasureAndAnUpperIntakeCanCostAnotherFarmItsTurn()
    {
        var world = new World(2326, rules: RuleSet.Irrigation);
        var sand = Reach(world, 204);
        var failed = Assert.Single(sand.Events, e => e.Tick == 204 && e.PersonId == 77 && e.Code == Act.DryCanal);
        Assert.Equal((1, 1), (failed.Diversion!.Drawn, failed.Diversion.Seeped));
        Assert.Equal(2, Row(sand, failed.CampSite!.Value).Yield);

        var upper = new Cell(15086, -7618);
        var lower = new Cell(15088, -7627);
        var before = Reach(world, 227);
        var closed = World.Restore(before);
        // Close only the upper intake immediately before the same summer pulse.
        var camps = (List<Camp>)typeof(World).GetField("camps", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(closed)!;
        int index = camps.FindIndex(c => c.Site == upper);
        var field = Row(before, upper);
        camps[index] = camps[index] with { Field = field with { Canal = field.Canal! with { Opened = null } } };

        var diverted = Reach(world, 235);
        var free = Reach(closed, 235);
        Assert.Equal((3, 2), (Row(diverted, upper).Portions, Row(diverted, lower).Portions));
        Assert.Equal((2, 3), (Row(free, upper).Portions, Row(free, lower).Portions));
        var loss = Assert.Single(ValleyClock.CampEvents(diverted, lower, 228), e => e.Code == Act.DryCanal);
        Assert.Equal(228, loss.Tick);
        var cost = Assert.Single(ValleyClock.CampEvents(diverted, upper, 228), e => e.Code == Act.ExhaustedFlow);
        Assert.Contains("(15088, -7627)", cost.Detail);
        Assert.Equal(cost.Diversion, loss.Diversion);
        Assert.Equal(Row(diverted, upper).Diversion, loss.Diversion);
        Assert.Equal(upper, loss.Diversion!.Canal.Site);
        Assert.Equal(lower, Row(free, lower).Diversion!.Canal.Site);
    }

    [Fact]
    public void AnExtraPortionFeedsTheGrowerAfterANeighborHasPickedTheSecond()
    {
        var world = new World(1430, rules: RuleSet.Irrigation);
        var site = new Cell(30774, 4547);
        var before = Row(Reach(world, 1043), site);
        Assert.Equal(2, before.Yield);
        var ripe = Row(Reach(world, 1060), site);
        Assert.Equal(3, ripe.Portions);
        Assert.Equal((1044, 2, 1), (ripe.Diversion!.Tick, ripe.Diversion.Drawn, ripe.Diversion.Seeped));
        var after = Reach(world, 1105);
        var meals = ValleyClock.CampEvents(after, site, after.Tick)
            .Where(e => e.Code == Act.Harvested && e.Diversion == ripe.Diversion);
        Assert.Equal([(1065, 54), (1068, 49), (1105, 54)], meals.Select(e => (e.Tick, e.PersonId)));
        Assert.Equal(0, after.People[54].Hunger);
        Assert.Null(after.Camps!.Single(c => c.Site == site).Field);
    }
}
