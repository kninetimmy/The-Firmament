using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed partial class BackgroundCheckpointTests
{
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
