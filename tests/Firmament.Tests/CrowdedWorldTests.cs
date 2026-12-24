using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CrowdedWorldTests
{
    [Fact]
    public void KiraOnlyRefreshesTheCampSheCanStillSee()
    {
        var world = new World(2326, rules: RuleSet.Pottery);
        for (int i = 0; i < 62; i++) world.Advance();
        var kira = world.Observe().People[70];
        Assert.Equal("Kira Pike", kira.Name);
        var prior = kira.Sites!;
        Assert.Equal([15, 62, 60], prior.Select(s => s.Tick));

        world.Advance();
        var next = world.Observe().People[kira.Id];
        Assert.True(next.At.Distance(prior[0].Site, wraps: true) > 1);
        Assert.True(next.At.Distance(prior[1].Site, wraps: true) <= 1);
        Assert.True(next.At.Distance(prior[2].Site, wraps: true) > 1);
        Assert.Equal([prior[1] with { Tick = 63 }, prior[2]], next.Sites!);
    }

    [Fact]
    public void TheWalkHomeKeepsItsTieBreaksUntilThirstInterruptsIt()
    {
        var world = new World(2326, rules: RuleSet.Pottery);
        for (int i = 0; i < 52; i++) world.Advance();
        Cell[] path =
        [
            new(15104, -7652), new(15104, -7651), new(15104, -7650), new(15105, -7650),
            new(15105, -7649), new(15106, -7649), new(15106, -7648), new(15107, -7648),
            new(15107, -7647), new(15107, -7646)
        ];
        foreach (var (i, at) in path.Index())
        {
            world.Advance();
            var traveller = world.Observe().People[21];
            Assert.Equal(at, traveller.At);
            Assert.Equal(i == path.Length - 1 ? Act.SeekWater : Act.ReturningToCover, traveller.Goal.Code);
        }
    }

    [Fact]
    public void DinaKeepsDatedSightingsAndHerOwnWellAlongTheTimberRoute()
    {
        var world = new World(2326, rules: RuleSet.Pottery);
        for (int i = 0; i < 96; i++) world.Advance();
        var state = world.Observe();
        var dina = state.People[88];
        Assert.Equal("Dina Pike", dina.Name);
        Assert.Equal(new Cell(15104, -7644), dina.At);
        Assert.Equal(new Cell(15094, -7635), Assert.Single(dina.KnownWells));
        Assert.Equal(new[] { 0, 1, 2, 3, 6, 9, 10, 11, 13, 15, 16 }, dina.Memory.Select(m => m.PatchId));
        Assert.Equal(new Sighting(0, 0, 88), dina.Memory[0]);
        Assert.Equal(new Sighting(16, 4, 4), dina.Memory[^1]);
        Assert.Equal(new[] { 52, 94, 79, 68, 94, 90, 91, 80, 95, 82, 87 }, dina.Sites!.Select(s => s.Tick));
        Assert.Equal(new[] { Act.ResumedTrail, Act.SeekWood, Act.SawCamp, Act.SawCamp, Act.SawWater, Act.SawWater },
            state.Events.Where(e => e.PersonId == dina.Id).TakeLast(6).Select(e => e.Code));
    }
}
