using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class WaterwayTests
{
    [Fact]
    public void TheOldSurveyAndTheFoundingCrossingStayPut()
    {
        var old = new Frontier(1422, planet: true);
        var land = new Frontier(1422, planet: true, waterways: true);
        Assert.Equal('f', old.Terrain(new(-38, -6)));
        Assert.Equal('f', old.Terrain(new(-20, 19)));
        Assert.Equal('h', old.Terrain(new(-131, 36)));
        Assert.Equal('w', old.Terrain(new(30, 9)));
        for (int y = 0; y < 18; y++)
            for (int x = 0; x < 28; x++)
                Assert.Equal(old.Terrain(new(x, y)), land.Terrain(new(x, y)));

        var dry = Connected(land, new(6, 8), c =>
            Math.Abs(c.X) <= 64 && Math.Abs(c.Y) <= 64 && !Frontier.Water(land.Terrain(c)));
        Assert.Contains(new Cell(13, 9), dry);
        Assert.Contains(new Cell(22, 9), dry);
        Assert.Contains(dry, c => c.X == -64);
        Assert.Contains(dry, c => c.X == 64);
        Assert.Contains(dry, c => c.Y == -64);
    }

    [Fact]
    public void ThinStreamsMeetAWiderRiverAndReachTheFoundingLake()
    {
        var land = new Frontier(1422, planet: true, waterways: true);
        var lake = new Cell(15, 34);
        Assert.Equal('l', land.Terrain(lake));
        var basin = Connected(land, lake, c => Frontier.Fresh(land.Terrain(c)));
        foreach (var spring in new Cell[] { new(-38, -6), new(-131, 36), new(11, 143), new(125, 3), new(30, 9) })
        {
            Assert.Equal('w', land.Terrain(spring));
            Assert.Contains(spring, basin);
        }
        Assert.Contains(basin, c => c.X < 0 && c.Y < 20 && land.Terrain(c) == '~' &&
            land.Neighbors(c).Count(basin.Contains) == 2);
        Assert.Contains(basin, c => c.X < 0 && land.Terrain(c) == '~' && land.Neighbors(c).All(basin.Contains));

        // The ford is walkable. North of it the other half of the river
        // continues from the old spring to a source beyond the first region.
        var north = Connected(land, new(11, -16), c => Frontier.Fresh(land.Terrain(c)));
        Assert.Contains(north, c => c.Y < -64 && land.Terrain(c) == 'w');
    }

    [Fact]
    public void ADistantRiverJoinsBothSidesOfTheDateLine()
    {
        var land = new Frontier(1422, planet: true, waterways: true);
        const int east = Frontier.Circumference / 2 - 1;
        const int y = -14_625;
        var start = new Cell(east, y);
        var across = new Cell(-east - 1, y);
        Assert.Contains(across, land.Neighbors(start));
        Assert.Equal('~', land.Terrain(start));
        Assert.Equal('~', land.Terrain(across));
        var basin = Connected(land, start, c => Frontier.Fresh(land.Terrain(c)));
        Assert.Contains(basin, c => c.X > 0 && land.Terrain(c) == 'w');
        Assert.Contains(basin, c => c.X < 0 && land.Terrain(c) == 'w');
        Assert.Contains(basin, c => land.Terrain(c) == 'l');
        int row = y & (Frontier.RegionSize - 1);
        int region = (y - row) / Frontier.RegionSize;
        int half = Frontier.Circumference / (2 * Frontier.RegionSize);
        Assert.Equal('~', land.Region(-half, region)[row][0]);
        Assert.Equal('~', land.Region(half - 1, region)[row][^1]);
    }

    [Fact]
    public void RegionalSurveysKeepEachCrossedSquareWithoutAddingWater()
    {
        var land = new Frontier(1422, planet: true, waterways: true);
        var detail = land.Region(-1, 0);
        foreach (int step in new[] { 2, 8 })
        {
            var survey = land.Region(-1, 0, step);
            int left = survey.Length - detail.Length / step;
            for (int y = 0; y < detail.Length; y += step)
                for (int x = 0; x < detail.Length; x += step)
                {
                    bool stream = detail.Skip(y).Take(step).Any(row => row.AsSpan(x, step).Contains('~'));
                    Assert.Equal(stream, survey[y / step][left + x / step] == '~');
                }
        }
        Assert.Equal(detail, land.Region(-1, 0));
    }

    private static HashSet<Cell> Connected(Frontier land, Cell start, Func<Cell, bool> include)
    {
        var seen = new HashSet<Cell> { start };
        var queue = new Queue<Cell>(seen);
        while (queue.TryDequeue(out var here))
            foreach (var next in land.Neighbors(here))
                if (include(next) && seen.Add(next)) queue.Enqueue(next);
        return seen;
    }
}
