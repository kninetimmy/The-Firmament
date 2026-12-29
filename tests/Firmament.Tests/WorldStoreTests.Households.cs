using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Fact]
    public void AFamilyHouseAndAnUntriedSmelterSurviveReopening()
    {
        var live = new World(1667, rules: RuleSet.DurableHomes) { DecisionWorkers = 1 };
        using (var store = new WorldStore(FileName, create: true))
        {
            store.Initialize(live.Observe(), ClockMode.Running, legacy: false, weekly: true);
            for (int hour = 1; hour <= 388; hour++)
            {
                live.Advance();
                store.Save(live);
            }
        }

        var expected = live.Observe();
        Assert.Contains(expected.Events, e => e.Code == Act.HungDoor);
        Assert.Contains(expected.Events, e => e.Code == Act.BuiltSmelter);
        Assert.DoesNotContain(expected.Events, e => e.Code == Act.SmeltedCopper);
        using var reopened = new WorldStore(FileName, create: false);
        var (continued, _) = reopened.Load();
        Assert.Equal(expected.Events, continued.ReadJournal().Events);
        var now = continued.Observe();
        Assert.Contains(now.Camps!, c => c.Workshop?.Kiln?.Flue != null && !c.Ore.IsDefaultOrEmpty);
        var earlier = World.Revisit(now, 376, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(earlier.Events, e => e.Code == Act.OpenedWorkshop);
        DeepState.SameAhead(live, continued, 12);
    }
}
