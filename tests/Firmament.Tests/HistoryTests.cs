using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class HistoryTests
{
    [Fact]
    public void ReopeningBuildsShortcutsWithoutTrustingOrChangingTheJournal()
    {
        var world = new World(1427, foodAndWater: true);
        const int hour = 675;
        for (int i = 0; i < hour; i++) world.Advance();
        var expected = JsonSerializer.Serialize(world.Observe());
        world.Advance();
        var saved = JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(world.Observe()))!;
        var reopened = World.Restore(saved).Observe();
        var token = TestContext.Current.CancellationToken;
        long Cost(Snapshot state)
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            var past = World.Revisit(state, hour, token);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.Equal(expected, JsonSerializer.Serialize(past));
            past.People[0].Memory[0] = new(0, 999, hour);
            return bytes;
        }

        // Compare the same request with and without the host's in-memory history.
        long cold = Cost(saved);
        long warm = Cost(reopened);
        Assert.True(warm < cold / 2, $"Reopened: {warm} bytes, from founding: {cold} bytes.");
        Cost(reopened);
        Assert.True(Cost(world.Observe()) < cold / 2);
        reopened.Events[0] = reopened.Events[0] with { Detail = "Conflicting account." };
        Assert.Throws<InvalidDataException>(() => World.Revisit(reopened, hour, token));
        Assert.Throws<InvalidDataException>(() => World.Restore(reopened));
    }

    [Fact]
    public void ArisPreviousWalkPrecedesTheNearestCheckpoint()
    {
        var world = new World(1427, foodAndWater: true);
        for (int i = 0; i < 338; i++) world.Advance();
        var live = world.Observe();
        var cold = JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(live))!;
        int ari = live.People.Single(p => p.Name == "Ari").Id;
        var token = TestContext.Current.CancellationToken;
        var comparison = World.CompareFoodMemory(live, ari, 338, token);
        Assert.Equal(243, comparison.Comparison?.PreviousTrip);
        Assert.Equal(World.CompareFoodMemory(cold, ari, 338, token), comparison);
    }

    [Fact]
    public void ReplayingIntoANewAgeKeepsItsFoundingAndTheEmptyYearsDistinct()
    {
        var world = new World(1427, regrowth: false, ages: true);
        for (int i = 0; i < 368; i++) world.Advance();
        Assert.Null(world.BeginNewAge(1));
        int founding = world.Observe().Tick;
        for (int i = 0; i < 340; i++) world.Advance();
        var live = world.Observe();
        var cold = JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(live))!;
        var token = TestContext.Current.CancellationToken;
        foreach (int hour in new[] { 336, founding - 1, founding, founding + 338 })
            Assert.Equal(JsonSerializer.Serialize(World.Revisit(cold, hour, token)),
                JsonSerializer.Serialize(World.Revisit(live, hour, token)));
    }

    [Theory]
    [InlineData(false, true, false, false, 0)]
    [InlineData(true, true, false, false, 4)]
    [InlineData(false, false, true, false, 72)]
    [InlineData(false, true, false, true, 172)]
    public void RevisitShowsOnlyTheSelectedHourAndLeavesTheLiveFutureAlone(
        bool firstWeek, bool regrowth, bool explore, bool seasons, int hour)
    {
        var world = new World(1407, regrowth, firstWeek, explore, seasons);
        for (int i = 0; i < hour; i++) world.Advance();
        var expected = world.Observe();
        for (int i = 0; i < 60; i++) world.Advance();
        var clock = new ValleyClock(World.Restore(world.Observe()), null, ClockMode.Running);
        var before = JsonSerializer.Serialize(clock.Published);

        var past = World.Revisit(clock.Published, hour, TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(past));
        Assert.Equal(before, JsonSerializer.Serialize(clock.Published));
        clock.Advance();
        world.Advance();
        Assert.Equal(JsonSerializer.Serialize(world.Observe()), JsonSerializer.Serialize(clock.Published));
    }

    [Fact]
    public void RevisitRefusesUncommittedHoursAndConflictingAccounts()
    {
        var world = new World(firstWeek: true);
        for (int i = 0; i < 9; i++) world.Advance();
        var state = world.Observe();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() => World.Revisit(state, -1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => World.Revisit(state, 10, token));
        state.Events[^1] = state.Events[^1] with { Detail = "A different decision." };
        Assert.Throws<InvalidDataException>(() => World.Revisit(state, 9, token));
        Assert.Equal(4, World.Revisit(state, 4, token).Tick);
    }
}
