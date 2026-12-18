using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class FrontierTests
{
    [Fact]
    public void RegionsAgreeWithAbsoluteGroundAcrossZeroAndInDifferentVisitOrders()
    {
        var eastFirst = new Frontier(1407);
        var westFirst = new Frontier(1407);
        var east = eastFirst.Region(0, 0);
        var west = westFirst.Region(-1, -1);
        Assert.Equal(west, eastFirst.Region(-1, -1));
        Assert.Equal(east, westFirst.Region(0, 0));
        Assert.Equal(west[^1][^1], eastFirst.Terrain(new Cell(-1, -1)));
        Assert.Equal(east[0][0], westFirst.Terrain(new Cell(0, 0)));
        Assert.Equal(new World().Observe().Terrain, east.Take(18).Select(row => row[..28]));
        var distant = eastFirst.Region(-512, 511);
        Assert.NotEqual(west, distant);
        Assert.NotEqual(distant, new Frontier(1408).Region(-512, 511));
        Assert.Throws<ArgumentOutOfRangeException>(() => eastFirst.Region(512, 0));
    }

    [Fact]
    public void TheWorldOverviewSamplesTheSameTerrainUpToBothEdges()
    {
        var land = new Frontier(1407);
        foreach (int step in new[] { 2, 8, 32, 64 })
        {
            int edge = Frontier.Radius / (128 * step);
            var corner = land.Region(-edge, edge - 1, step);
            Assert.Equal(128, corner.Length);
            Assert.Equal(128, corner[0].Length);
            Assert.Equal(land.Terrain(new Cell(-Frontier.Radius + step / 2, Frontier.Radius - step / 2)), corner[^1][0]);
            var origin = land.Region(0, -1, step);
            Assert.Equal(land.Terrain(new Cell(step / 2, -step / 2)), origin[^1][0]);
            Assert.False(Frontier.HasRegion(-edge - 1, 0, step));
            Assert.False(Frontier.HasRegion(0, edge, step));
        }
        foreach (int invalid in new[] { 0, -1, 3, int.MaxValue })
            Assert.Throws<ArgumentOutOfRangeException>(() => land.Region(0, 0, invalid));
    }

    [Fact]
    public void CaiFindsFoodOnlyOnArrivalAndIvoMustSeeItForHimself()
    {
        var world = new World(rules: RuleSet.Camps);
        for (int hour = 1; hour <= 198; hour++) world.Advance();
        var before = world.Observe();
        var cai = before.People.Single(p => p.Name == "Cai");
        Assert.Equal("Scouting", cai.Goal.Action);
        Assert.All(cai.Memory, sight => Assert.Equal(0, sight.Portions));
        Assert.Equal(new Cell(28, 8), cai.At);
        Assert.Equal(5, before.Patches.Length);

        world.Advance();
        var found = world.Observe();
        var patch = found.Patches.Single(p => p.Site == new Cell(29, 8));
        Assert.Equal(1, patch.Portions);
        Assert.Equal("Ate", found.People[cai.Id].Goal.Action);
        Assert.Contains(new Sighting(patch.Id, 1, 199), found.People[cai.Id].Memory);
        Assert.All(found.People.Where(p => p.Id != cai.Id),
            p => Assert.DoesNotContain(p.Memory, m => m.PatchId == patch.Id));

        for (int hour = 200; hour <= 216; hour++) world.Advance();
        var later = world.Observe();
        Assert.Equal(2, later.Patches[patch.Id].Portions);
        Assert.DoesNotContain(later.People.Single(p => p.Name == "Ivo").Memory, m => m.PatchId == patch.Id);
        world.Advance();
        var ivo = world.Observe().People.Single(p => p.Name == "Ivo");
        Assert.Equal("Ate", ivo.Goal.Action);
        Assert.Equal(patch.Id, ivo.Goal.PatchId);
    }

    [Fact]
    public void HeatMakesYaraTurnBackAndReachTheRiverAlongHerOwnTrail()
    {
        var world = new World(1413, regrowth: false, rules: RuleSet.Camps);
        Person Yara() => world.Observe().People.Single(p => p.Name == "Yara");
        for (int i = 0; i < 55; i++) world.Advance();
        var edge = Yara();
        Assert.Equal("Scouting", edge.Goal.Action);
        Assert.Equal('d', new Frontier(1413).Terrain(edge.At));
        world.Advance();
        Assert.Equal(edge.Thirst + 4, Yara().Thirst);
        for (int hour = 57; hour <= 61; hour++) world.Advance();
        var farthest = Yara();
        Assert.Equal("Scouting", farthest.Goal.Action);
        world.Advance();
        var returning = Yara();
        Assert.Equal("Seeking water", returning.Goal.Action);
        Assert.Contains("Heat", returning.Goal.Reason);
        Assert.Contains(returning.At, farthest.Trail!);
        for (int hour = 63; hour <= 76; hour++) world.Advance();
        Assert.Equal("Drank", Yara().Goal.Action);
        Assert.Equal(0, Yara().Thirst);
    }

    [Fact]
    public void RestoreRejectsDisconnectedTrailsAndInventedOrchards()
    {
        var world = new World(rules: RuleSet.Camps);
        for (int i = 0; i < 199; i++) world.Advance();
        var edited = world.Observe();
        edited.People.Single(p => p.Name == "Cai").Trail![0] = new Cell(-500, 400);
        Assert.Throws<InvalidDataException>(() => World.Restore(edited));
        var intact = world.Observe();
        World.Restore(intact);
        var unwitnessed = world.Observe();
        var ivo = unwitnessed.People.Single(p => p.Name == "Ivo");
        unwitnessed.People[ivo.Id] = ivo with { Memory = [.. ivo.Memory, new Sighting(5, 1, 199)] };
        Assert.Throws<InvalidDataException>(() => World.Restore(unwitnessed));
        intact.Patches[^1] = intact.Patches[^1] with { Site = new Cell(2, 2) };
        Assert.Throws<InvalidDataException>(() => World.Restore(intact));
    }
}
