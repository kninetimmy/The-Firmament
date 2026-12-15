using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class HistoryTests
{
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
