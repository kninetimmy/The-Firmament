using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed class TownHistoryTests
{
    private static Snapshot RoundTrip(Snapshot saved)
    {
        string path = Path.GetTempFileName();
        try
        {
            byte[] digest;
            using (var output = File.Create(path))
                digest = KeyframeCodec.Encode(saved, [.. ValleyClock.Recent(saved).Events], 2,
                    chunk => output.Write(chunk.Span));
            var (state, pages, _) = KeyframeCodec.Decode(path, digest, 1);
            // Keyframes retain only the tail. Supply earlier pages from the same run.
            Assert.Equal(saved.Events.Skip(pages * PagedJournal.PageSize), state.Events);
            return state with { Events = saved.Events };
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TheStormSurvivesAWeeklyCheckpointAndTheDrainAppearsOnlyAfterTheDetour()
    {
        const int seed = 2339, detour = 337, drained = 340;
        var site = new Cell(-30936, -5698);
        var control = new World(seed, rules: RuleSet.DaughterTowns) { DecisionWorkers = 1 };
        var parallel = new World(seed, rules: RuleSet.DaughterTowns) { DecisionWorkers = 4 };
        for (int hour = 0; hour < 2 * WorldStore.Week; hour++)
        {
            control.Advance();
            parallel.Advance();
        }
        var checkpoint = RoundTrip(parallel.CaptureKeyframe());
        var resumed = new World(seed, rules: RuleSet.DaughterTowns) { DecisionWorkers = 4 };
        World.ReplayIndex.Resume(resumed, checkpoint);
        resumed.History!.Add(World.ReplayPoint.InMemory(checkpoint));
        for (int hour = checkpoint.Tick; hour < drained; hour++)
        {
            control.Advance();
            resumed.Advance();
        }
        DeepState.Same(control, resumed);
        var live = resumed.Observe();
        Assert.Equal(control.ReadJournal().Events, live.Events);
        var records = ValleyClock.CampEvents(live, site, drained).Where(World.IsSettlementEvent).ToList();
        var driver = Assert.Single(records, e => e.Code == Act.CartDetour);
        Assert.Equal(detour, driver.Tick);
        var worker = Assert.Single(records, e => e.Code == Act.DugDrain);
        Assert.Equal(drained, worker.Tick);
        Assert.NotEqual(driver.PersonId, worker.PersonId);
        Assert.Contains(live.Events, e => e.Code == Act.DriedRation && World.IsSettlementEvent(e));
        Assert.Contains(live.Events, e => e.Code == Act.StayedForStores && World.IsSettlementEvent(e));

        var earlier = World.Revisit(live, detour, TestContext.Current.CancellationToken);
        var map = new MapFeed().Read(ValleyClock.Recent(earlier), "mud", null, driver.PersonId);
        var muddy = Assert.Single(map.Camps!.Added, c => c.Site == site).Street!;
        Assert.Equal(312, muddy.RunoffAt);
        Assert.Null(muddy.DrainedAt);
        var now = Assert.Single(live.Camps!, c => c.Site == site).Street!;
        Assert.Null(now.RunoffAt);
        Assert.Equal(worker.Tick, now.DrainedAt);
        Assert.Equal(driver.Tick, now.DetourAt);
        Assert.Equal(muddy.PavedAt, now.PavedAt);

        // A caller cannot transplant this street across the world or import
        // it into a generation that did not have lanes.
        var damaged = earlier.Camps!.Select(c => c.Site == site
            ? c with { Street = muddy with { Approach = new Cell(0, 0) } } : c).ToArray();
        var error = Assert.Throws<InvalidDataException>(() => World.Restore(earlier with { Camps = damaged }));
        Assert.Contains("Invalid street", error.Message);
        Assert.Throws<InvalidDataException>(() => World.ValidateStreet(
            live.Camps!.Single(c => c.Site == site), RuleSet.ModularHomes, live.Tick));
    }
}
