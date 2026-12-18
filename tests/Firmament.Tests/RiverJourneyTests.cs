using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RiverJourneyTests
{
    private static World Run(int hour)
    {
        var world = new World(1429, rules: RuleSet.RiverJourneys);
        for (int i = 0; i < hour; i++) world.Advance();
        return world;
    }

    [Fact]
    public void DaraCarriesHerOwnMealAndAdoptsTheBedOnlyAfterASecondHarvest()
    {
        var world = Run(90);
        var dara = world.Observe().People.Single(p => p.Name == "Dara");
        Assert.Equal(69, dara.Provision!.StoredAt);
        world.Advance();
        var start = world.Observe().People[dara.Id];
        Assert.Null(start.Provision);
        Assert.Equal(dara.Provision, start.Trip!.Food);
        Assert.True(start.Trip.EatBy <= dara.Provision.SpoilsAt);
        for (int i = 91; i < 101; i++) world.Advance();
        var before = world.Observe();
        var resumed = World.Restore(before);
        resumed.Advance();
        var meal = resumed.Observe().People[dara.Id];
        Assert.Equal(102, meal.Trip!.AteAt);
        Assert.Equal(0, meal.Hunger);
        Assert.NotEqual(meal.Home, meal.At);
        for (int i = 102; i < 114; i++) resumed.Advance();
        var stop = resumed.Observe();
        var site = new Cell(10, -6);
        Assert.Equal(site, stop.People[dara.Id].At);
        Assert.Null(stop.People[dara.Id].Base);
        Assert.Contains(stop.Camps!, c => c.Site == site && c.Founded == 114);
        var rest = World.Restore(stop);
        for (int i = 114; i < 117; i++) rest.Advance();
        var moved = rest.Observe();
        var camp = Assert.IsType<CampBase>(moved.People[dara.Id].Base);
        Assert.Equal(site, camp.Site);
        Assert.Equal(1, moved.Patches[camp.PatchId].Portions);
        Assert.Single(moved.Events, e => e.PersonId == dara.Id && e.Kind == "Ate provisions");
        Assert.Equal(JsonSerializer.Serialize(Run(117).Observe()), JsonSerializer.Serialize(moved));
        Assert.Equal(moved.Events, World.Restore(moved).Observe().Events);
        Assert.Equal(before.Events, World.Revisit(moved, 101, TestContext.Current.CancellationToken).Events);
    }

    [Fact]
    public void ALongBankCanHaveStopsButNoBaseAndNoSecondMeal()
    {
        var state = Run(151).Observe();
        var pia = state.People.Single(p => p.Name == "Pia");
        Assert.Equal("Turned back", pia.Goal.Action);
        Assert.Null(pia.Base);
        Assert.True(pia.Trip!.Course.Length > 30);
        Assert.Equal(4, state.Events.Count(e => e.PersonId == pia.Id && e.Kind == "Riverside stop"));
        var meal = Assert.Single(state.Events, e => e.PersonId == pia.Id && e.Kind == "Ate provisions");
        var duplicate = state.Events.SelectMany(e => e == meal ? new[] { e, e } : [e]);
        Assert.Throws<InvalidDataException>(() => World.Restore(state with { Events = [.. duplicate] }));
        Assert.Equal(state.Events, World.Restore(state).Observe().Events);
    }

    [Fact]
    public void ACheckpointCannotAddAnUnwalkedStepOrRestoreTheTakenMeal()
    {
        var saved = Run(110).Observe();
        var dara = saved.People.Single(p => p.Name == "Dara");
        var trip = dara.Trip!;
        saved.People[dara.Id] = dara with { Provision = trip.Food };
        Assert.Throws<InvalidDataException>(() => World.Restore(saved));
        saved.People[dara.Id] = dara;
        trip.Course[1] = new(200, 200);
        Assert.Throws<InvalidDataException>(() => World.Restore(saved));
    }
}
