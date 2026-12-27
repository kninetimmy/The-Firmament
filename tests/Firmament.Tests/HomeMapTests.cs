using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class HomeMapTests
{
    [Fact]
    public void TheSameTwoNeighborsKeepTheirEarlierHistoryUnderTowns()
    {
        var old = DeepState.Control(2339, RuleSet.Towns, 104).Observe();
        Assert.All(old.Shelters!, bed => Assert.Null(bed.Plan));
        Assert.DoesNotContain(old.Events, e => e.Code is >= Act.PlannedHome and <= Act.OpenedDoor);
        Assert.Empty(old.Shelters![177].Parts);
        Assert.Empty(old.Shelters[180].Parts);
        var json = JsonSerializer.SerializeToElement(old.Shelters[177], MapFeed.Options);
        Assert.False(json.TryGetProperty("plan", out _));
    }

    [Fact]
    public void TheMapReportsBothSidesOfARealAgreementBeforeTheNewRoofExists()
    {
        const int cai = 177, ana = 180;
        var world = DeepState.Control(2339, RuleSet.ModularHomes, 93);
        var before = world.Observe();
        Assert.Null(before.Shelters![cai].Plan);
        var prior = Assert.IsType<HomePlan>(before.Shelters[ana].Plan);
        Assert.True(before.Shelters[ana].Covered);
        Assert.Equal(65, prior.Wall!.Tick);
        var feed = new MapFeed();
        feed.Read(before, "before", null, cai);

        world.Advance();
        var decision = world.Observe();
        var update = feed.Read(decision, "agreement", "before", cai);
        var shared = Assert.IsType<HomePlan>(update.Shelters!.Edits[cai].Plan);
        Assert.Equal(HomeMethod.Extend, shared.Method);
        Assert.Equal(ana, shared.NeighborId);
        Assert.Equal(ana, shared.Wall!.BuilderId);
        Assert.Equal(prior.Wall.Tick, shared.Wall.Tick);
        Assert.Equal(Corner.SE, prior.Wall.From);
        Assert.Equal(Corner.NW, shared.Wall.From);
        Assert.NotEqual(shared.WallEdge, shared.DoorEdge);
        Assert.Equal(Act.SharedWall, decision.People[ana].Goal.Code);
        Assert.Equal(Act.PlannedHome, decision.People[cai].Goal.Code);
        Assert.Contains("Ana Ash", shared.Reason);
        Assert.Contains("Build", shared.Reason);
        Assert.Equal(shared.Reason, decision.People[cai].Goal.Reason);
        Assert.Null(shared.Opening);

        for (int i = 0; i < 10; i++) world.Advance();
        var later = feed.Read(world.Observe(), "door", "agreement", cai);
        var plot = later.Shelters!.Edits[cai];
        Assert.False(plot.Covered);
        Assert.Equal(103, plot.Plan!.Foundation!.Tick);
        Assert.Equal(104, plot.Plan.Opening!.Tick);
        Assert.Null(before.Shelters[cai].Plan);
        Assert.Null(shared.Foundation);
        var json = JsonSerializer.SerializeToElement(plot, MapFeed.Options).GetProperty("plan");
        Assert.Equal("Extend", json.GetProperty("method").GetString());
        Assert.Equal(cai, json.GetProperty("opening").GetProperty("builderId").GetInt32());
    }
}
