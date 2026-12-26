using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed class SettlementReplayTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-settlements-");
    public void Dispose() => directory.Delete(recursive: true);

    private WorldStore Store(IncidentArchive archive, bool create) =>
        new(Path.Combine(directory.FullName, "world.sqlite3"), create)
        {
            Archive = archive,
            Keyframes = new(Path.Combine(directory.FullName, "frames"))
        };

    [Fact]
    public void Frontier82StillMatchesItsFirstWeeklyReceipt()
    {
        // Recorded on frontier-82 at f2e870c, before the settlement fields existed.
        using var culture = new CheckpointCulture("en-US");
        var world = DeepState.Control(2339, RuleSet.LocalIdentities, WorldStore.Week);
        var recent = ValleyClock.Recent(world.Observe()).Events;
        var digest = KeyframeCodec.ReplayDigest(world.CaptureKeyframe(), [.. recent], 1, TestContext.Current.CancellationToken);
        Assert.Equal("9F0E51F7EFF0A42D3D6D638D8A54B2FEF121CB5E987D2C888539789785FA7D31", Convert.ToHexString(digest));
    }

    [Fact]
    public void AWeekWithDriedBatchesReplaysUnderTheRulesBeforeFreight()
    {
        var control = DeepState.Control(2201, RuleSet.BulkPreservation, WorldStore.Week);
        var state = control.Observe();
        Assert.Contains(state.Events, e => e.Code == Act.DriedBatch);
        var saved = JsonSerializer.Deserialize<Snapshot>(JsonSerializer.SerializeToUtf8Bytes(state))!;
        DeepState.SameAhead(control, World.Restore(saved), 12);
    }

    [Fact]
    public void TownsKeepTheSameDecisionsAndHistoryAcrossWorkersAndReopening()
    {
        const int checkpoint = 2 * WorldStore.Week;
        const int tail = 12;
        var control = new World(2339, rules: RuleSet.Towns) { DecisionWorkers = 1 };
        var parallel = new World(2339, rules: RuleSet.Towns) { DecisionWorkers = 4 };
        var visits = new List<Snapshot>();
        using (var archive = new IncidentArchive())
        using (var store = Store(archive, create: true))
        {
            store.Initialize(parallel.Observe(), ClockMode.Running, legacy: false, keyed: true);
            var clock = new ValleyClock(parallel, store, ClockMode.Running);
            for (int hour = 1; hour <= checkpoint + tail; hour++)
            {
                control.Advance();
                clock.Advance();
                if (hour == checkpoint || hour == checkpoint + 6) visits.Add(control.Observe());
            }
            Assert.Null(clock.Failure);
            store.Settle(null);
            Assert.Equal(control.ReadJournal().Events, clock.Published.Events);
            DeepState.Same(control, parallel);
        }

        var saved = visits[0];
        Assert.Contains(saved.Camps!, c => c.Granary is { Stock.Count: > 0 });
        Assert.Contains(saved.Camps!, c => c.Freight != null && c.Roadworks != null);
        Assert.Contains(saved.Camps!, c => c.Commons != null);
        Assert.Contains(saved.Events, e => e.Code == Act.ReportedLand);

        using var pages = new IncidentArchive();
        using var reopened = Store(pages, create: false);
        var (resumed, _, replayed) = reopened.Keyframes!.Open(reopened, TextWriter.Null);
        Assert.Equal(tail, replayed);
        var live = resumed.Observe();
        Assert.Equal(control.ReadJournal().Events, live.Events);
        foreach (var expected in visits)
        {
            var past = World.Revisit(live, expected.Tick, TestContext.Current.CancellationToken);
            Assert.Equal(expected.Events, past.Events);
            Assert.Equal(JsonSerializer.Serialize(expected with { Events = [] }),
                JsonSerializer.Serialize(past with { Events = [] }));
        }
        DeepState.SameAhead(control, resumed, 24);
    }
}
