using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class DeferredSnapshotTests
{
    [Fact]
    public void UnwatchedHoursKeepTheRosterAndPlotsWithoutCopyingEveryMemory()
    {
        var world = new World(1427, rules: RuleSet.CampFamilies);
        var state = world.Observe();
        var people = Enumerable.Range(0, 8192).Select(i => state.People[0] with { Id = i }).ToArray();
        var plots = Enumerable.Repeat(state.Shelters![0], people.Length).ToArray();
        World.ReplayIndex.Resume(world, state with { People = people, Shelters = plots });
        _ = world.Observe().ExtinctAt;

        long start = GC.GetAllocatedBytesForCurrentThread();
        var frame = world.Observe();
        Assert.Null(frame.ExtinctAt);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.True(bytes < 512 * 1024, $"Publishing an unread roster allocated {bytes} bytes.");
        Assert.Equal(people.Length, frame.People.Length);
        Assert.Equal(plots.Length, frame.Shelters!.Length);
    }

    [Fact]
    public void ReadingAfterLaterHoursPreservesTheOriginalHourAndIsolatesEdits()
    {
        var world = new World(2326, rules: RuleSet.Pottery);
        var expected = JsonSerializer.SerializeToUtf8Bytes(world.Observe());
        var earlier = world.Observe();
        var other = world.Observe();
        for (int i = 0; i < 48; i++) world.Advance();
        Assert.Equal(expected, JsonSerializer.SerializeToUtf8Bytes(earlier));

        var feed = new MapFeed();
        var update = feed.Read(other, "a", null, 0);
        update.People.Added[0] = update.People.Added[0] with { Hunger = 777 };
        var bed = update.Shelters!.Added[0];
        update.Shelters.Added[0] = bed with { Branches = 777 };
        Assert.Equal(expected, JsonSerializer.SerializeToUtf8Bytes(other));
        var replacement = earlier with { People = [], Shelters = null };
        Assert.Empty(replacement.People);
        Assert.Null(replacement.Shelters);
    }
}
