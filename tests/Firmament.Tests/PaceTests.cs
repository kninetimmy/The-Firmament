using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public class PaceTests
{
    [Fact]
    public void RecentViewChangesWithTheClockEvenAtTheSameHour()
    {
        var clock = new ValleyClock(new World(), null, ClockMode.Paused);
        var paused = clock.RecentTag;
        clock.Advance();
        Assert.Equal(paused, clock.RecentTag);
        Assert.NotEqual(paused, new ValleyClock(new World(), null, ClockMode.Paused).RecentTag);
        Assert.True(clock.TrySetPace(10));
        var faster = clock.RecentTag;
        Assert.NotEqual(paused, faster);
        clock.Set(ClockMode.Running);
        var running = clock.RecentTag;
        Assert.NotEqual(faster, running);
        clock.Advance();
        Assert.NotEqual(running, clock.RecentTag);
    }

    [Theory]
    [InlineData(60, 10)]
    [InlineData(10, 1)]
    [InlineData(1, 60)]
    public void ChangingPaceAcrossPauseAndSummerMatchesHeadlessReplay(int spring, int summer)
    {
        var replay = new World(1407, rules: RuleSet.Seasonal);
        var clock = new ValleyClock(new World(1407, rules: RuleSet.Seasonal), null, ClockMode.Running);
        Assert.Equal(TimeSpan.FromSeconds(2.5), clock.TimerPeriod);

        Assert.True(clock.TrySetPace(spring));
        AdvanceTo(167, spring);
        clock.Set(ClockMode.Paused);
        Assert.True(clock.TrySetPace(summer));
        Assert.Equal(Timeout.InfiniteTimeSpan, clock.TimerPeriod);
        clock.Advance();
        Assert.Equal(167, clock.Published.Tick);
        clock.Set(ClockMode.Running);
        AdvanceTo(172, summer);

        void AdvanceTo(int hour, int secondsPerDay)
        {
            Assert.Equal(secondsPerDay, clock.SecondsPerDay);
            Assert.Equal(secondsPerDay, clock.TimerPeriod.TotalSeconds * 24, tolerance: 0.01);
            for (int i = clock.Published.Tick; i < hour; i++)
            {
                clock.Advance();
                replay.Advance();
            }
            Assert.Equal(hour, clock.Published.Tick);
            Assert.Equal(JsonSerializer.Serialize(replay.Observe()), JsonSerializer.Serialize(clock.Published));
        }
    }

    [Fact]
    public void UnsupportedSpeedsCannotReplaceTheActivePace()
    {
        var clock = new ValleyClock(new World(), null, ClockMode.Running);
        Assert.True(clock.TrySetPace(10));
        foreach (int invalid in new[] { -1, 0, 2, 61 })
            Assert.False(clock.TrySetPace(invalid));
        Assert.Equal(10, clock.SecondsPerDay);
        Assert.Equal(0, clock.Published.Tick);
    }
}
