using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RelocationTests
{
    private static void Advance(World world, int hours)
    {
        for (int i = 0; i < hours; i++) world.Advance();
    }

    [Fact]
    public void CrowdingUsesCurrentNeighborsAfterMovementAndReopening()
    {
        var world = new World(1422, rules: RuleSet.Boats);
        Advance(world, 76);
        CheckNeighbors(world.Observe(), "Una");
        var restored = World.Restore(world.Observe());
        Advance(world, 479 - 76);
        Advance(restored, 479 - 76);
        var later = restored.Observe();
        CheckNeighbors(later, "Ari");
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(later));

        static void CheckNeighbors(Snapshot state, string name)
        {
            var resident = state.People.Single(p => p.Name == name);
            var pressure = Assert.IsType<Crowding>(resident.Pressure);
            Assert.Equal(state.Tick, pressure.Since);
            var neighbors = state.People.Where(p => p.Id != resident.Id &&
                p.Goal.Code is not (Act.Died or Act.Starved) &&
                (p.BornAt <= 0 || state.Tick - p.BornAt >= state.CareHours) &&
                p.At.Distance(resident.At, state.Wraps) <= 1);
            Assert.Equal(neighbors.Count(), pressure.Witnesses);
        }
    }

    [Fact]
    public void AShortageIsRememberedUntilThereIsFoodToLeaveWith()
    {
        var world = new World(1422, rules: RuleSet.MigrationPressure);
        Advance(world, 76);
        var crowded = world.Observe();
        var una = crowded.People.Single(p => p.Name == "Una");
        var shortage = Assert.IsType<Crowding>(una.Pressure);
        Assert.Equal(76, shortage.Since);
        Assert.Equal(una.At, shortage.Site);
        Assert.Equal(2, shortage.Witnesses);
        Assert.True(shortage.Portions <= shortage.Witnesses);
        Assert.Null(una.Trek);
        Assert.Contains(crowded.Events, e => e.PersonId == una.Id && e.Code == Act.FeltCrowded && e.Tick == 76);

        Advance(world, 333);
        var waiting = world.Observe();
        Assert.Equal(shortage, waiting.People[una.Id].Pressure);
        world.Advance();
        var departure = world.Observe();
        var traveller = departure.People[una.Id];
        Assert.Null(traveller.Pressure);
        Assert.Equal(Act.SoughtRoom, traveller.Goal.Code);
        Assert.Contains("hour 76", traveller.Goal.Reason);
        var journey = Assert.IsType<Trek>(traveller.Trek);
        Assert.Null(journey.PartnerId);
        Assert.Equal(410, journey.Since);
        var food = Assert.IsType<Provision>(journey.Food);
        Assert.Equal(journey.Since, food.PackedAt);
        Assert.Equal(2, departure.Patches[food.PatchId].Portions);
        Assert.Equal(2, waiting.Patches[food.PatchId].Portions);
        Assert.Equal(0, food.PackedAt % waiting.Patches[food.PatchId].RegrowHours);

        Advance(world, 16);
        var returned = world.Observe();
        Assert.Single(returned.Events, e => e.PersonId == una.Id && e.Code == Act.AteRation);
        Assert.Equal(Act.AbandonedTrek, returned.People[una.Id].Goal.Code);
        Assert.Null(returned.People[una.Id].Trek);
        Assert.DoesNotContain(returned.Events, e => e.PersonId == una.Id && e.Tick >= 410 && e.Code == Act.Adopt);
        var old = new World(1422, rules: RuleSet.Aspirations);
        Advance(old, 426);
        Assert.DoesNotContain(old.ReadJournal().Events, e => e.Code is Act.FeltCrowded or Act.SoughtRoom);
    }

    [Fact]
    public void APartyMustPackAndReachAnActualMealBeforeBothPeopleSettle()
    {
        var world = new World(1430, rules: RuleSet.ExpeditionParties);
        Advance(world, 388);
        var failed = world.Observe();
        var ena = failed.People.Single(p => p.Name == "Ena").Id;
        var dara = failed.People.Single(p => p.Name == "Dara").Id;
        foreach (int id in new[] { ena, dara })
        {
            Assert.Equal(Act.AbandonedTrek, failed.People[id].Goal.Code);
            Assert.Null(failed.People[id].Trek);
            Assert.DoesNotContain(failed.Events, e => e.PersonId == id && e.Tick >= 381 && e.Code == Act.Adopt);
        }

        Advance(world, 1020 - 388);
        var departure = world.Observe();
        var leader = departure.People[ena];
        var companion = departure.People[dara];
        Assert.Equal(Act.FormedParty, leader.Goal.Code);
        Assert.Equal(Act.JoinedParty, companion.Goal.Code);
        Assert.Equal(dara, leader.Trek!.PartnerId);
        Assert.Equal(ena, companion.Trek!.PartnerId);
        Assert.Equal(leader.Trek.Food, companion.Trek.Food);
        var source = departure.Patches[leader.Trek.Food!.PatchId];
        Assert.Equal(source.Capacity - 2, source.Portions);
        Assert.True(companion.At.Distance(source.Site) > 1);
        Assert.DoesNotContain(companion.Memory, m => m.PatchId == source.Id && m.Tick == 1020);

        var resumed = World.Restore(departure);
        var land = new Frontier(1430, planet: true, waterways: true);
        var previous = departure;
        for (int hour = 1021; hour <= 1060; hour++)
        {
            world.Advance();
            var state = world.Observe();
            Assert.Equal(state.People[ena].At, state.People[dara].At);
            foreach (int id in new[] { ena, dara })
            {
                var traveller = state.People[id];
                Assert.False(Frontier.Water(land.Terrain(traveller.At)));
                Assert.InRange(traveller.At.Distance(previous.People[id].At, true), 0, 1);
                Assert.NotEqual(Act.Adopt, traveller.Goal.Code);
            }
            previous = state;
        }
        Assert.Equal(Act.Ate, previous.People[ena].Goal.Code);
        Assert.Equal(Act.SurveyedSite, previous.People[dara].Goal.Code);
        int food = previous.People[ena].Goal.PatchId!.Value;
        Assert.Equal(3, previous.Patches[food].Portions);
        world.Advance();
        var settled = world.Observe();
        var site = new Cell(17, 21);
        foreach (int id in new[] { ena, dara })
        {
            var p = settled.People[id];
            Assert.Equal(new CampBase(site, food, 1061), p.Base);
            Assert.Null(p.Trek);
            Assert.Single(settled.Events, e => e.Tick >= 1020 && e.PersonId == id && e.Code == Act.AteRation);
        }
        Assert.Single(settled.Camps!, c => c.Site == site);
        Assert.Single(settled.Events, e => e.Code == Act.SettledTogether && e.CampSite == site);
        Advance(resumed, 41);
        Assert.Equal(JsonSerializer.Serialize(settled), JsonSerializer.Serialize(resumed.Observe()));
    }

    [Fact]
    public void OlderHistoriesCannotAcquireAspirationsTravellersOrBoats()
    {
        var state = new World(1422, rules: RuleSet.FoodStorage).Observe();
        var ana = state.People[0];
        foreach (var altered in new[]
        {
            ana with { Pursuit = new(Ambition.Explore, 0) },
            ana with { Pressure = new(ana.At, 0, 3, 0) },
            ana with { LastTrekAt = 0 },
            ana with { Trek = new(0, ana.At, 0, null, null, 1) },
            ana with { Boat = new(ana.At, ana.At, false, 1) },
            ana with { Voyage = new(0, [ana.At], null) },
            ana with { Seamanship = 2 },
            ana with { NoPlotAt = 0 }
        })
        {
            state.People[0] = altered;
            Assert.Throws<InvalidDataException>(() => World.Restore(state));
        }
        state.People[0] = ana;
        Assert.Throws<InvalidDataException>(() => World.Restore(state with
        {
            Events = [.. state.Events, new Incident(0, ana.Id, Act.FamilyHour, "Made time for family.")]
        }));
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(World.Restore(state).Observe()));
    }
}
