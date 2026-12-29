using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class CoastalFounderTests
{
    [Fact]
    public void TheSecondDiscoveryCanSupplyACaravanInTheSameHour()
    {
        var world = new World(2326, rules: RuleSet.SettlementStreets);
        var before = world.Observe();
        world.Advance();
        var first = world.Observe();

        Assert.Equal(23, before.Patches.Length);
        Assert.Equal([new Cell(15077, -7624), new Cell(15084, -7616)],
            first.Patches.Skip(23).Select(p => p.Site));
        Assert.Equal([(116, 23), (124, 24)], first.Events
            .Where(e => e.Tick == 1 && e.Code == Act.Saw && e.PatchId >= 23)
            .Select(e => (e.PersonId, e.PatchId!.Value)));
        Assert.Contains(first.Events, e => e.Code == Act.PackedCaravan && e.PersonId == 124 && e.PatchId == 24);
        Assert.Equal(3, first.Patches[24].Portions);
        DeepState.SameAhead(world, World.Restore(first), 24);
    }

    [Theory]
    [InlineData(1667, 100)]
    [InlineData(1551, 250)]
    [InlineData(160, 181)] // The suitable river mouth lies outside the temperate band.
    public void TheFoundersCanWalkFromTheirHomesToFoodAndFreshWater(int seed, int count)
    {
        var start = new World(seed, rules: RuleSet.CoastalFounders).Observe();
        var land = new Frontier(seed, planet: true, waterways: true);
        Assert.Equal(count, start.CoastalFounders);
        Assert.Equal(count, start.People.Length);
        Assert.Equal(count, start.People.Select(p => p.Name).Distinct().Count());
        var homes = start.People.Select(p => p.Home).ToHashSet();
        Assert.Equal(count, homes.Count);
        int width = homes.Max(p => p.X) - homes.Min(p => p.X) + 1;
        int height = homes.Max(p => p.Y) - homes.Min(p => p.Y) + 1;
        Assert.True(width * height >= 3 * 28 * 18);
        Assert.True(homes.Count(home => land.Neighbors(home).Any(c => land.Terrain(c) is 'o' or 'O')) >= 6);
        Assert.DoesNotContain(start.Patches, p => homes.Contains(p.Site));

        foreach (var person in start.People)
        {
            Assert.Equal(person.Home, person.At);
            Assert.Null(person.ParentId);
            Assert.InRange(-person.BornAt!.Value, 20 * Frontier.HoursPerYear, 30 * Frontier.HoursPerYear - 1);
            var sight = Assert.Single(person.Memory);
            var food = start.Patches[sight.PatchId];
            Assert.Equal(food.Portions, sight.Portions);
            Assert.True(sight.Portions > 0);

            var path = person.Trail!.ToHashSet();
            var visited = new HashSet<Cell> { person.Home };
            var queue = new Queue<Cell>(visited);
            while (queue.TryDequeue(out var at))
            {
                Assert.False(Frontier.Water(land.Terrain(at)));
                foreach (var next in land.Neighbors(at))
                    if (path.Contains(next) && visited.Add(next)) queue.Enqueue(next);
            }
            Assert.True(visited.SetEquals(path));
            Assert.Contains(food.Site, visited);
            Assert.Contains(visited, at => land.Neighbors(at).Any(c => Frontier.Fresh(land.Terrain(c))));
        }
    }

    [Fact]
    public void EarlierRulesKeepTheInlandFamiliesAndTheCoastRespectsNoRegrowth()
    {
        var prior = new World(1551, rules: RuleSet.OceanPassages).Observe();
        Assert.Null(prior.CoastalFounders);
        Assert.Equal(30, prior.People.Length);
        Assert.Equal(14, prior.People.Count(p => p.ParentId != null));

        var coastal = new World(1551, regrowth: false, rules: RuleSet.CoastalFounders).Observe();
        Assert.Equal(250, coastal.People.Length);
        Assert.All(coastal.Patches, patch => Assert.Equal(0, patch.RegrowHours));
    }
}
