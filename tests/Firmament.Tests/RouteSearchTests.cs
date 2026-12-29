using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

public class RouteSearchTests
{
    [Fact]
    public void LargePackedIndexAllocatesLessThanTwentyBytesPerCell()
    {
        const int count = 2048;
        long least = long.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            var trail = Enumerable.Range(0, count).Select(n => new Cell(700 + n % 32, 100 + n / 32)).ToArray();
            long before = GC.GetAllocatedBytesForCurrentThread();
            var known = new TrailLookup(trail, buildIndex: true);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.True(known.Contains(trail[^1]));
        }
        Assert.True(least < count * 20L, $"The trail index allocated at least {least} bytes.");
    }

    [Fact]
    public void PackedTrailKeepsExactCoordinatesAndSerializedOrder()
    {
        Cell west = new(-32768, -16384), east = new(32767, -16384);
        Cell wider = new(west.X + 65536, west.Y), taller = new(east.X, east.Y + 65536);
        var walker = new World().Observe().People[0] with
        {
            Trail = [east, wider, .. Enumerable.Range(1, 64).Select(x => new Cell(x, 10)), west, east, taller]
        };

        var known = new TrailLookup(walker.Trail, buildIndex: true);
        Assert.True(known.Contains(west));
        Assert.True(known.Contains(east));
        Assert.True(known.Contains(wider));
        Assert.True(known.Contains(taller));
        Assert.False(known.Contains(new(east.X - 65536, east.Y)));
        Assert.False(known.Contains(new(west.X, west.Y + 65536)));

        var restored = JsonSerializer.Deserialize<Person>(JsonSerializer.Serialize(walker))!;
        Assert.Equal(walker.Trail, restored.Trail);
        var fromSave = new TrailLookup(restored.Trail, buildIndex: true);
        foreach (var site in walker.Trail) Assert.True(fromSave.Contains(site));
    }

    [Theory]
    [InlineData(0, 7000, 100)]
    [InlineData(1, 7000, 100)]
    [InlineData(0, 700, 101)]
    [InlineData(1, 700, 102)]
    public void LongUnreachableWalkDoesNotGrowSearchBuffers(int reach, int x, int y)
    {
        var trail = Enumerable.Range(700, 6000).Select(x => new Cell(x, 100)).ToArray();
        var walker = new World().Observe().People[0] with { Home = trail[0], At = trail[0], Trail = trail };

        // Build the immutable index outside the measurement. A full search would outgrow the pool.
        Assert.True(new TrailLookup(trail, buildIndex: true).Contains(trail[^1]));
        long before = GC.GetAllocatedBytesForCurrentThread();
        var route = Valley.Route([], walker, new(x, y), reach, false);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Null(route);
        Assert.True(allocated < 8192, $"An unreachable route allocated {allocated} bytes.");
    }

    [Fact]
    public void UnseenDestinationCanBeReachedFromAPersonalTrailAcrossTheSeam()
    {
        Cell start = new(32767, 100), end = new(-32768, 110);
        Cell south = new(32767, 101), approach = new(32767, 110);
        var walker = new World().Observe().People[0] with
        {
            Home = start,
            At = start,
            Trail = [.. Enumerable.Range(100, 48).Select(y => new Cell(32767, y))]
        };

        Assert.Null(Valley.Route([], walker, end, 0, true));
        Assert.Null(Valley.Route([], walker, end, 1, false));
        Assert.Equal((south, 10), Valley.Route([], walker, end, 1, true));
        Assert.Equal((approach, 0), Valley.Route([], walker with { At = approach, Trail = null }, end, 1, true));

        // An observed bridge deck doesn't permit the perpendicular step along the shore.
        var bridge = new BridgePath(new(32766, south.Y), south, new(-32768, south.Y));
        Assert.Null(Valley.Route([], walker with { KnownBridges = [bridge] }, end, 1, true));
    }

    [Fact]
    public void AnImplicitValeApproachDoesNotNeedToBeInTheTrail()
    {
        var walker = new World().Observe().People[0] with
        {
            Home = new(5, 3),
            At = new(5, 3),
            Trail = [.. Enumerable.Range(100, 64).Select(x => new Cell(x, 100))]
        };
        var terrain = Valley.Landscape(1407);
        Cell target = new(5, 15);
        Assert.Null(Valley.Route(terrain, walker, target, 0, false));
        Assert.Equal((new Cell(5, 4), 11), Valley.Route(terrain, walker, target, 1, false));
    }

    [Fact]
    public void LargeWalksWithoutACourseDoNotStoreParents()
    {
        var trail = Enumerable.Range(700, 6000).Select(x => new Cell(x, 100)).ToArray();
        var walker = new World().Observe().People[0] with { Home = trail[0], At = trail[0], Trail = trail };
        Func<Cell, bool> arrived = at => at == trail[^1];
        // The pool discards each oversized search. Preallocate the course itself, not the search buffers.
        var course = new List<Cell>(trail.Length - 1);
        var expected = (trail[1], trail.Length - 1);
        Assert.Equal(expected, Valley.Walk([], walker, false, arrived));

        long before = GC.GetAllocatedBytesForCurrentThread();
        var direct = Valley.Walk([], walker, false, arrived);
        long without = GC.GetAllocatedBytesForCurrentThread() - before;
        before = GC.GetAllocatedBytesForCurrentThread();
        var traced = Valley.Walk([], walker, false, arrived, course);
        long with = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(expected, direct);
        Assert.Equal(expected, traced);
        Assert.Equal(trail.Skip(1), course);
        Assert.True(without + 32768 < with, $"Walks allocated {without} without and {with} with parent links.");
    }
}
