using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class PlanetTests
{
    [Fact]
    public void ABeachAndPolarOceanKeepTheirTerrainWhenTheSurveyGrows()
    {
        var map = new Frontier(1422, planet: true, waterways: true);
        // These two sites compete for one slot at both cache sizes.
        var beach = new Cell(496, -2960);
        var ocean = new Cell(32_354, 16_262);
        Assert.Equal('b', map.Terrain(beach));
        Assert.Equal('O', map.Terrain(ocean));
        map.SizeTerrainCache(2048);
        Assert.Equal('b', map.Terrain(beach));
        Assert.Equal('O', map.Terrain(ocean));
        Assert.Equal('b', map.Terrain(beach));
    }

    [Fact]
    public void TheSurveyAndWalkersAgreeOnTheEasternSpring()
    {
        var land = new Frontier(1429, planet: true);
        var world = new World(1429, regrowth: false, rules: RuleSet.Planet);
        for (int i = 0; i < 180; i++) world.Advance();
        var state = world.Observe();
        foreach (var person in state.People)
            Assert.All(person.Trail ?? [], cell => Assert.False(Frontier.Water(land.Terrain(cell)),
                $"{person.Name} walked on water at {cell}."));
        Assert.Contains(state.Events, e => e.Kind == "Saw water" && e.Detail.Contains("spring"));
    }

    [Fact]
    public void AThirstyScoutCanDrinkAtTheSpringAfterReopening()
    {
        var world = new World(1429, regrowth: false, rules: RuleSet.Planet);
        var directory = Directory.CreateTempSubdirectory("firmament-planet-");
        var path = Path.Combine(directory.FullName, "shore.sqlite3");
        try
        {
            using (var store = new WorldStore(path, create: true))
            {
                store.Initialize(world.Observe(), ClockMode.Paused);
                for (int i = 0; i < 69; i++)
                {
                    world.Advance();
                    store.Save(world.Observe());
                }
            }
            using var reopened = new WorldStore(path, create: false);
            var (resumed, _) = reopened.Load();
            var before = resumed.Observe();
            var vale = before.People.Single(p => p.Name == "Vale");
            Assert.Contains(before.Events, e => e.PersonId == vale.Id && e.Tick == 69 && e.Kind == "Saw water");
            for (int i = 70; i <= 72; i++)
            {
                resumed.Advance();
                world.Advance();
            }
            var after = resumed.Observe();
            var scout = after.People[vale.Id];
            Assert.Equal("Drank", scout.Goal.Action);
            Assert.Contains("spring", scout.Goal.Reason);
            Assert.Equal(0, scout.Thirst);
            Assert.Equal(1, scout.At.Distance(new Cell(30, 11)));
            Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(after));
            var past = World.Revisit(after, 69, TestContext.Current.CancellationToken);
            Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(past));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void LongitudeJoinsOnFootAndInTheSurveyButLatitudeStops()
    {
        var planet = new Frontier(1429, planet: true);
        int half = Frontier.Circumference / 2;
        int y = Enumerable.Range(-Frontier.Radius, 2 * Frontier.Radius)
            .First(row => !Frontier.Water(planet.Terrain(new(half - 1, row))) &&
                          !Frontier.Water(planet.Terrain(new(-half, row))));
        var east = new Cell(half - 1, y);
        var west = new Cell(-half, y);
        Assert.Contains(west, planet.Neighbors(east));
        Assert.Contains(east, planet.Neighbors(west));
        Assert.Equal(1, east.Distance(west, planet.Wraps));
        Assert.Equal(3, planet.Neighbors(new(0, -Frontier.Radius)).Count());
        Assert.Equal(3, planet.Neighbors(new(0, Frontier.Radius - 1)).Count());
        var old = new Frontier(1429);
        Assert.DoesNotContain(new Cell(-Frontier.Radius, 0), old.Neighbors(new(Frontier.Radius - 1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => old.Terrain(east));
        Assert.Throws<ArgumentOutOfRangeException>(() => planet.Terrain(new(half, y)));
        foreach (int step in new[] { 1, 2, 8, 32, 64 })
        {
            int span = step == 1 ? Frontier.RegionSize : 128 * step;
            var left = planet.Region(-half / span, 0, step);
            var right = planet.Region(half / span - 1, 0, step);
            Assert.Equal(planet.Terrain(new(-half + step / 2, step / 2)), left[0][0]);
            Assert.Equal(planet.Terrain(new(half - step + step / 2, step / 2)), right[0][^1]);
            Assert.False(Frontier.HasRegion(half / span, 0, step, true));
            Assert.False(Frontier.HasRegion(0, Frontier.Radius / span, step, true));
        }
    }

    [Fact]
    public void SeaSeparatesLandAndCannotQuenchThirst()
    {
        var land = new Frontier(1429, planet: true);
        var survey = Enumerable.Range(-4, 8).SelectMany(x => land.Region(x, 0, 64)[0]).ToArray();
        Assert.Contains('O', survey);
        Assert.Contains('o', survey);
        Assert.Contains(survey, c => !Frontier.Water(c));
        Assert.True(Frontier.Water('O'));
        Assert.True(Frontier.Water('o'));
        Assert.False(Frontier.Fresh('O'));
        Assert.False(Frontier.Fresh('o'));
        Assert.True(Frontier.Fresh('l'));
        Assert.True(Frontier.Fresh('w'));
        var region = land.Region(-3, 0, 64);
        Assert.Equal(region, new Frontier(1429, planet: true).Region(-3, 0, 64));
        Assert.NotEqual(region, new Frontier(1430, planet: true).Region(-3, 0, 64));
    }

    [Fact]
    public void EasternSpringFeedsTheLakePastTheEdgeOfTheVale()
    {
        var land = new Frontier(1429, planet: true);
        var springs = from x in Enumerable.Range(28, 12)
                      from y in Enumerable.Range(0, 14)
                      where land.Terrain(new(x, y)) == 'w' && land.Terrain(new(x + 1, y)) == 'w'
                      select new Cell(x, y);
        var spring = Assert.Single(springs);
        var seen = new HashSet<Cell> { spring };
        var queue = new Queue<Cell>(seen);
        while (queue.TryDequeue(out var here))
        {
            foreach (var next in new Cell[] { new(here.X + 1, here.Y), new(here.X - 1, here.Y), new(here.X, here.Y + 1) })
                if (next.X is >= 0 and < 48 && next.Y <= 34 && Frontier.Fresh(land.Terrain(next)) && seen.Add(next))
                    queue.Enqueue(next);
        }
        Assert.Contains(new Cell(15, 34), seen);
    }
}
