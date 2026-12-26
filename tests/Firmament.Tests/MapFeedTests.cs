using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class MapFeedTests
{
    [Fact]
    public void SerializingAnUnchangedMapDoesNotCopyTheCampDirectory()
    {
        var world = new World(1427, rules: RuleSet.SharedCamps);
        var camps = Enumerable.Range(0, 8192).Select(i => new Camp(new(i, 0), 0, 0, 0, 1, 48)
        {
            Shelter = new(new(i, 0), [Corner.NW], 1, false, [])
        }).ToArray();
        World.ReplayIndex.Resume(world, world.Observe() with { Camps = camps });
        var feed = new MapFeed();
        var first = feed.Read(world.Observe(), "a", null, 0);
        _ = JsonSerializer.SerializeToUtf8Bytes(first, MapFeed.Options);
        first.Camps!.Added[0].Shelter!.Forks[0] = Corner.SE;

        long start = GC.GetAllocatedBytesForCurrentThread();
        var current = world.Observe();
        var update = feed.Read(current, "b", "a", 0);
        var json = JsonSerializer.SerializeToElement(update, MapFeed.Options);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.True(bytes < 1024 * 1024, $"Publishing an unchanged camp directory allocated {bytes} bytes.");
        Assert.Empty(update.Camps!.Added);
        Assert.Empty(update.Camps.Edits);
        Assert.False(json.GetProperty("world").TryGetProperty("camps", out _));
        Assert.Equal(Corner.NW, current.Camps![0].Shelter!.Forks[0]);
    }

    [Fact]
    public void CampEditsAndAdditionsCannotChangeTheWorld()
    {
        var world = new World(1427, rules: RuleSet.Settlements);
        var camp = new Camp(new(3, 4), 0, 1, 1, 1, 48) { Reserve = [new(0, new(1, 1))] };
        var state = world.Observe() with { Camps = [camp] };
        var feed = new MapFeed();
        feed.Read(state, "a", null, 0);
        var changed = camp with { Reserve = [new(1, new(1, 1))] };
        var added = new Camp(new(4, 4), 1, 2, 2, 1, 48) { Woodpile = [new(1, new(5, 4), 2)] };
        World.ReplayIndex.Resume(world, state with { Camps = [changed, added] });
        var current = world.Observe();
        var delta = feed.Read(current, "b", "a", 0).Camps!;
        Assert.Equal(0, Assert.Single(delta.Edits).Key);
        Assert.Equal(added.Site, Assert.Single(delta.Added).Site);
        delta.Edits[0].Reserve![0] = camp.Reserve![0];
        delta.Added[0].Woodpile![0] = new(0, new(8, 4), 2);
        Assert.Null((current with { Camps = null }).Camps);
        Assert.Same(state.Camps, (current with { Camps = state.Camps }).Camps);
        Assert.Equal(1, current.Camps![0].Reserve![0].GathererId);
        Assert.Equal(1, current.Camps[1].Woodpile![0].SupplierId);
        current.Camps[0].Reserve![0] = camp.Reserve[0];
        Assert.Equal(1, world.Observe().Camps![0].Reserve![0].GathererId);
    }

    [Fact]
    public void OnlySelectedDetailsAndNewsTravelWithTheRoster()
    {
        var state = ValleyClock.Recent(new World(2326, rules: RuleSet.Pottery).Observe());
        state.People[1] = state.People[1] with { Trail = [new(3, 4)], KnownWells = [new(1, 2)] };
        var feed = new MapFeed();
        var first = feed.Read(state, "a", null, 0);
        var next = feed.Read(state, "a", "a", 1);
        Assert.Empty(first.People.Added[1].Memory);
        Assert.True(first.People.Added[1].KnownWells.IsDefault);
        Assert.Empty(next.People.Added);
        Assert.Empty(next.People.Edits);
        Assert.Empty(next.Moves);
        Assert.Empty(next.Patches.Added);
        Assert.Empty(next.Patches.Edits);
        Assert.Same(state.People[1], next.Detail);
        Assert.Equal(state.Events.Where((e, i) => e.PersonId == 1 || i == state.Events.Count - 1), next.World.Events);
        var json = JsonSerializer.SerializeToElement(next, MapFeed.Options);
        Assert.False(json.GetProperty("world").TryGetProperty("people", out _));
        Assert.False(json.GetProperty("world").TryGetProperty("patches", out _));
        Assert.Equal(1, json.GetProperty("detail").GetProperty("trailLength").GetInt32());
        Assert.Single(json.GetProperty("detail").GetProperty("knownWells").EnumerateArray());
        Assert.Single(state.People[1].Trail!);
    }

    [Fact]
    public void MovementIsSmallAndAChangedProfileReplacesTheWholeRow()
    {
        var feed = new MapFeed();
        var start = new World().Observe();
        feed.Read(start, "a", null, null);
        var people = start.People.ToArray();
        people[0] = people[0] with { Hunger = 55, At = new(4, 5) };
        people[1] = people[1] with { Thirst = 14, ParentId = 0, Sites = [new(new(2, 3), 1, false)] };
        var next = feed.Read(start with { People = people, Tick = 1 }, "b", "a", 1);
        Assert.Equal("a", next.From);
        Assert.Equal(55, Assert.Single(next.Moves).Hunger);
        Assert.Equal(14, Assert.Single(next.People.Edits).Value.Thirst);
        Assert.Equal(new Cell(2, 3), Assert.Single(next.RememberedSites.Edits[1]));
        Assert.Equal(1, Assert.Single(next.Detail.Sites!).Tick);
        Assert.Null(next.Camps);
        Assert.Null(next.Shelters);
    }

    [Fact]
    public void SlowViewerKeepsItsMapAcrossRepeatedDesktopUpdates()
    {
        var world = new World(1427, rules: RuleSet.CampFamilies);
        var feed = new MapFeed();
        Guid tablet = new(1, 0, 0, new byte[8]), desktop = new(2, 0, 0, new byte[8]);
        var start = world.Observe();
        feed.Read(start, "a", null, 0, tablet);
        feed.Read(start, "a", null, 1, desktop);
        string last = "a";
        for (int i = 1; i <= 12; i++)
        {
            world.Advance();
            var update = feed.Read(world.Observe(), i.ToString(), last, 1, desktop);
            Assert.Equal(last, update.From);
            last = update.Revision;
        }

        var state = world.Observe();
        Assert.Null(feed.Read(state, last, "a", 0).From);
        var delta = feed.Read(state, last, "a", 0, tablet);
        Assert.Equal("a", delta.From);
        var alone = new MapFeed();
        alone.Read(start, "a", null, 0);
        Assert.Equal(JsonSerializer.Serialize(alone.Read(state, last, "a", 0), MapFeed.Options),
            JsonSerializer.Serialize(delta, MapFeed.Options));
    }

    [Fact]
    public void LateRequestCannotUseOrReplaceANewerMap()
    {
        var feed = new MapFeed();
        var start = new World().Observe();
        var viewer = Guid.Empty;
        feed.Read(start with { Tick = 1 }, "a", null, 0, viewer);
        feed.Read(start with { Tick = 2 }, "b", "a", 1);
        var current = start with { Tick = 3 };
        feed.Read(current, "c", "b", 1);
        Assert.Null(feed.Read(start, "late", "a", 0, viewer).From);
        Assert.Equal("a", feed.Read(current, "c", "a", 0, viewer).From);
    }

    [Fact]
    public void LeastRecentlyUpdatedViewerFallsBackToAFullMap()
    {
        var feed = new MapFeed();
        var start = new World().Observe();
        var tabs = Enumerable.Range(0, 5).Select(i => new Guid(i, 0, 0, new byte[8])).ToArray();
        for (int i = 0; i < 4; i++)
            feed.Read(start with { Tick = i }, i.ToString(), null, 0, tabs[i]);
        Assert.Equal("0", feed.Read(start with { Tick = 4 }, "4", "0", 0, tabs[0]).From);
        var current = start with { Tick = 5 };
        feed.Read(current, "5", null, 0, tabs[4]);
        Assert.Equal("2", feed.Read(current, "5", "2", 0, tabs[2]).From);
        Assert.Null(feed.Read(current, "5", "1", 0, tabs[1]).From);
        Assert.Null(feed.Read(current, "5", "unknown", 0, tabs[0]).From);
    }

    [Fact]
    public void SkippedHoursBirthsAndTwoReadersReconstructTheSameMap()
    {
        var world = new World(1427, rules: RuleSet.CampFamilies);
        for (int i = 0; i < 580; i++) world.Advance();
        var feed = new MapFeed();
        var first = feed.Read(ValleyClock.Recent(world.Observe()), "a", null, 0);
        world.Advance();
        feed.Read(ValleyClock.Recent(world.Observe()), "b", "a", 1);
        for (int i = 0; i < 30; i++) world.Advance();
        var state = ValleyClock.Recent(world.Observe());
        var update = feed.Read(state, "c", "a", 0);
        Assert.Equal("a", update.From);
        Assert.NotEmpty(update.People.Added);
        var fresh = feed.Read(state, "c", "different host", 0);
        Assert.Null(fresh.From);
        var people = Apply(first.People, update.People);
        foreach (var move in update.Moves)
            people[move.Id] = people[move.Id] with
            {
                At = move.At ?? people[move.Id].At,
                Hunger = move.Hunger,
                Thirst = move.Thirst,
                Fatigue = move.Fatigue,
                Goal = move.Goal ?? people[move.Id].Goal
            };
        EqualRows(fresh.People.Added, people);
        EqualRows(fresh.RememberedSites.Added, Apply(first.RememberedSites, update.RememberedSites));
        EqualRows(state.Patches, Apply(first.Patches, update.Patches));
        EqualRows(state.Camps!, Apply(first.Camps!, update.Camps!));
        EqualRows(state.Shelters!, Apply(first.Shelters!, update.Shelters!));
        EqualRows(state.Fellings!, Apply(first.Fellings!, update.Fellings!));
        Assert.Equal("b", feed.Read(state, "c", "b", 1).From);
    }

    private static T[] Apply<T>(MapRows<T> initial, MapRows<T> delta)
    {
        T[] rows = [.. initial.Added, .. delta.Added];
        foreach (var (index, value) in delta.Edits) rows[index] = value;
        return rows;
    }

    private static void EqualRows<T>(T[] expected, T[] actual) =>
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));
}
