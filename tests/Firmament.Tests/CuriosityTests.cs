using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CuriosityTests
{
    private static Snapshot Through(World world, int hour)
    {
        for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
        return world.Observe();
    }

    [Fact]
    public void AnaCanGoAloneAfterEatingEvenWithNoAppetiteForADetour()
    {
        var world = new World(1423, rules: RuleSet.Curiosity);
        var before = Through(world, 4);
        var ana = before.People.Single(p => p.Name == "Ana");
        Assert.Equal(Act.Ate, ana.Goal.Code);
        Assert.Equal(0, ana.Hunger);
        Assert.Equal(0, ana.Detour);
        Assert.Null(ana.Pressure);
        Assert.Equal(Ambition.Explore, ana.Pursuit!.Aim);

        var departure = Through(world, 5);
        var trip = Assert.IsType<Trek>(departure.People[ana.Id].Trek);
        Assert.Null(trip.PartnerId);
        Assert.Equal(ana.Home, trip.Exploration!.Home);
        Assert.NotEqual(ana.Home, trip.From);
        Assert.Equal(5, departure.Patches[trip.Food!.PatchId].Portions);
        var old = Through(new World(1423, rules: RuleSet.Branches), 5);
        Assert.Equal(before.Events, old.Events.TakeWhile(e => e.Tick < 5));
        Assert.Null(old.People[ana.Id].Trek?.Exploration);
        var back = Through(world, 112).People[ana.Id];
        Assert.Equal(Act.ReturnedFromExploring, back.Goal.Code);
        Assert.Equal(ana.Home, back.At);
    }

    [Fact]
    public void MaraLeavesAStockedRoofFindsNewGroundAndRetracesHerTrailAfterRestart()
    {
        var world = new World(1421, rules: RuleSet.Curiosity);
        var before = Through(world, 119);
        var mara = before.People.Single(p => p.Name == "Mara");
        var roof = before.Camps!.Single(c => c.Site == mara.At);
        Assert.True(roof.Shelter!.Covered);
        Assert.Equal(2, roof.Reserve!.Length);
        Assert.Equal(Act.Rested, mara.Goal.Code);
        Assert.Null(mara.Pressure);

        var start = Through(world, 120);
        Assert.Equal(Act.WentExploring, start.People[mara.Id].Goal.Code);
        Assert.Equal(roof.Reserve, start.Camps!.Single(c => c.Site == mara.At).Reserve);
        var turn = Through(world, 192);
        var away = turn.People[mara.Id];
        Assert.Equal(Act.TurnedHome, away.Goal.Code);
        Assert.Equal(turn.Tick, away.Trek!.Exploration!.TurnedAt);
        Assert.Equal(new Cell(17, -47), away.At);
        Assert.DoesNotContain(away.At, mara.Trail!);
        Assert.Contains(away.At, away.Trail!);
        var account = turn.Events.Where(e => e.PersonId == mara.Id && e.Tick >= 120).ToArray();
        Assert.Equal(124, Assert.Single(account, e => e.Code == Act.BeyondTrail).Tick);
        Assert.Contains(account, e => e.Code == Act.FilledSkin);
        Assert.Contains(account, e => e.Code == Act.AteRation);
        Assert.Equal([145, 183], account.Where(e => e.Code == Act.Resupplied).Select(e => e.Tick));
        foreach (var stop in account.Where(e => e.Code == Act.Resupplied))
            Assert.Contains(account, e => e.Tick == stop.Tick && e.Code == Act.Ate && e.PatchId == stop.PatchId);

        var back = Through(World.Restore(turn), 262);
        Assert.Equal(Act.ReturnedFromExploring, back.People[mara.Id].Goal.Code);
        Assert.Equal(mara.At, back.People[mara.Id].At);
        Assert.Null(back.People[mara.Id].Trek);
        Assert.Equal(JsonSerializer.Serialize(Through(world, 262)), JsonSerializer.Serialize(back));
    }

    [Fact]
    public void LioKeepsGoingAfterOneMealAndSettlesAfterAnother()
    {
        var world = new World(1423, rules: RuleSet.Curiosity);
        var state = Through(world, 533);
        var lio = state.People.Single(p => p.Name == "Lio");
        Assert.Equal(Act.Adopt, lio.Goal.Code);
        Assert.Null(lio.Trek);
        Assert.Equal(new Cell(-9, 31), lio.Base!.Site);
        var meal = World.Revisit(state, 532, TestContext.Current.CancellationToken).People[lio.Id];
        Assert.Null(meal.Base);
        Assert.Equal(466, meal.Trek!.Since);
        Assert.Null(meal.Trek.Exploration!.TurnedAt);
        Assert.Equal(Act.Ate, meal.Goal.Code);
        Assert.Equal(lio.Base.PatchId, meal.Goal.PatchId);
        Assert.True(state.Patches[lio.Base.PatchId].Portions > 0);
        Assert.Contains(state.Events, e => e.PersonId == lio.Id && e.Tick == 509 && e.Code == Act.Resupplied);
    }
}
