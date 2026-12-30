using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
    [Fact]
    public void TheCoastalVillageKeepsItsDecisionsAcrossAVisitAndAnAudit()
    {
        const int seed = 19368018, hour = 336;
        const RuleSet rules = RuleSet.GranaryAccess;
        var control = DeepState.Control(seed, rules, hour);
        var expected = ValleyClock.Recent(control.Observe());
        using (var first = Found(seed, rules))
        {
            first.Run(hour);
            first.Clock.Set(ClockMode.Suspended);
            Assert.Null(first.Clock.Failure);
            Assert.Equal(expected.Events, first.Clock.Recent().Events);
        }

        using (var reopened = Reopen())
        {
            Assert.Equal(0, reopened.Replayed);
            DeepState.Same(control, reopened.World);
            var past = World.Revisit(reopened.Clock.Published, hour, TestContext.Current.CancellationToken, out var recent);
            Assert.NotNull(recent);
            Assert.Equal(expected.Events, ValleyClock.Recent(past, recent, TestContext.Current.CancellationToken).Events);
        }

        using var audited = Reopen(audit: true);
        Assert.Null(audited.Replayed);
        DeepState.SameAhead(control, audited.World, 24);
    }

    [Fact]
    public void AWateringPlaceAgesTheSameAfterAWeeklyCheckpointReopens()
    {
        const int seed = 2339, hour = 336;
        const RuleSet rules = RuleSet.WellLifecycle;
        var control = DeepState.Control(seed, rules, hour);
        var before = control.Observe();
        Assert.Contains(before.Camps!, c => c.Well?.Stage == Well.Hole);
        Assert.Contains(before.People, p => !p.WaterHoles.IsDefault);
        Assert.Contains(before.People, p => !p.DryDigs.IsDefault);
        using (var first = Found(seed, rules))
        {
            first.Run(hour);
            first.Clock.Set(ClockMode.Suspended);
            Assert.Null(first.Clock.Failure);
        }

        using var log = new StringWriter();
        using var resumed = Reopen(log);
        Assert.True(resumed.Replayed == 0, log.ToString());
        DeepState.SameAhead(control, resumed.World, 72);
        Assert.Contains(resumed.World.ReadJournal().Events, e => e.Tick > hour && e.Code == Act.CollapsedWell);
    }
}
