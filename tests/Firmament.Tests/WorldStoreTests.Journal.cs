using System.Runtime.CompilerServices;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    [Fact]
    public void OldIncidentsCanLeaveMemoryWithoutChangingPublishedHoursOrRecovery()
    {
        var control = new World(68320491, rules: RuleSet.Workshops);
        using (var archive = new IncidentArchive())
        using (var store = new WorldStore(FileName, create: true) { Archive = archive })
        {
            var world = new World(68320491, rules: RuleSet.Workshops);
            var oldest = StartJournal(store, world);
            var clock = new ValleyClock(world, store, ClockMode.Running);
            void AdvanceTo(int target)
            {
                for (int i = clock.Published.Tick; i < target; i++)
                {
                    control.Advance();
                    clock.Advance();
                    Assert.Null(clock.Failure);
                }
            }
            AdvanceTo(340);
            GC.Collect();
            Assert.False(oldest.TryGetTarget(out _), "An old incident is still pinned by the live world.");
            var earlier = clock.Published;
            var expected = control.Observe();
            using var reader = earlier.Events.GetEnumerator();
            Assert.True(reader.MoveNext());
            AdvanceTo(420);
            int index = 0;
            do Assert.Equal(expected.Events[index++], reader.Current);
            while (reader.MoveNext());
            Assert.Equal(expected.Events.Count, index);
            Assert.Equal(expected.Events, earlier.Events);
            Assert.Equal(ValleyClock.Recent(control.Observe()).Events, clock.Recent().Events);
            var past = World.Revisit(clock.Published, 340, TestContext.Current.CancellationToken);
            Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(past));
            var altered = clock.Published.Events.ToArray();
            altered[0] = altered[0] with { Detail = "Contradictory observation." };
            var changed = clock.Published with { Events = altered };
            Assert.Throws<InvalidDataException>(() => World.Revisit(changed, 340, TestContext.Current.CancellationToken));
        }

        using var log = new StringWriter();
        foreach (bool cached in new[] { false, true })
        {
            using var archive = new IncidentArchive();
            using var store = new WorldStore(FileName, create: false) { Archive = archive };
            var result = new RecoveryCache(CacheDirectory).Open(store, log);
            Assert.Equal(cached, result.Replayed.HasValue);
            var clock = new ValleyClock(result.World, store, result.Mode);
            Assert.Equal(ValleyClock.Recent(control.Observe()).Events, clock.Recent().Events);
            Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(clock.Published));
            var token = TestContext.Current.CancellationToken;
            Assert.Equal(World.Revisit(control.Observe(), 167, token).Events,
                World.Revisit(clock.Published, 167, token).Events);
            for (int i = 0; i < 48; i++)
            {
                control.Advance();
                clock.Advance();
            }
            Assert.Null(clock.Failure);
            Assert.Equal(JsonSerializer.Serialize(control.Observe()), JsonSerializer.Serialize(clock.Published));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Incident> StartJournal(WorldStore store, World world)
    {
        var initial = world.Observe();
        store.Initialize(initial, ClockMode.Running, legacy: false, weekly: true);
        return new(initial.Events[0]);
    }
}
