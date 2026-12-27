using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed class HomeReplayTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-homes-");
    public void Dispose() => directory.Delete(recursive: true);

    private WorldStore Store(IncidentArchive archive, bool create) =>
        new(Path.Combine(directory.FullName, "world.sqlite3"), create)
        {
            Archive = archive,
            Keyframes = new(Path.Combine(directory.FullName, "frames"))
        };

    [Fact]
    public void ASharedWallKeepsItsBuilderAcrossWorkersReopeningAndHistoricalVisits()
    {
        const int cai = 177, ana = 180, agreement = 94, tail = 4;
        var control = new World(2339, rules: RuleSet.ModularHomes) { DecisionWorkers = 1 };
        var parallel = new World(2339, rules: RuleSet.ModularHomes) { DecisionWorkers = 4 };
        using (var archive = new IncidentArchive())
        using (var store = Store(archive, create: true))
        {
            store.Initialize(parallel.Observe(), ClockMode.Running, legacy: false, keyed: true);
            var clock = new ValleyClock(parallel, store, ClockMode.Running);
            for (int hour = 1; hour <= WorldStore.Week + tail; hour++)
            {
                control.Advance();
                clock.Advance();
            }
            Assert.Null(clock.Failure);
            store.Settle(null);
            Assert.Equal(control.ReadJournal().Events, clock.Published.Events);
            DeepState.Same(control, parallel);
        }

        using var pages = new IncidentArchive();
        using var reopened = Store(pages, create: false);
        var (resumed, _, replayed) = reopened.Keyframes!.Open(reopened, TextWriter.Null);
        Assert.Equal(tail, replayed);
        var live = resumed.Observe();
        Assert.Equal(control.ReadJournal().Events, live.Events);

        var past = World.Revisit(live, agreement, TestContext.Current.CancellationToken);
        Assert.Equal(control.ReadJournal().Events.TakeWhile(e => e.Tick <= agreement), past.Events);
        var view = new MapFeed().Read(ValleyClock.Recent(past), "agreement", null, cai);
        Assert.Equal(Act.PlannedHome, view.Detail.Goal.Code);
        Assert.Equal(Act.SharedWall, past.People[ana].Goal.Code);
        var plot = view.Shelters!.Added[view.Detail.PlotId];
        var plan = Assert.IsType<HomePlan>(plot.Plan);
        Assert.Equal(HomeMethod.Extend, plan.Method);
        Assert.Equal(agreement, plan.Tick);
        Assert.Equal(ana, plan.NeighborId);
        var wall = Assert.IsType<HomePiece>(plan.Wall);
        Assert.Equal(ana, wall.BuilderId);
        Assert.Equal(65, wall.Tick);
        Assert.Null(plan.Opening);

        Assert.Equal(plan, World.Restore(past).Observe().Shelters![cai].Plan);
        past.Shelters![cai] = plot with { Plan = plan with { Wall = wall with { BuilderId = cai } } };
        Assert.Throws<InvalidDataException>(() => World.Restore(past));
        Assert.Equal(wall, live.Shelters![cai].Plan!.Wall);
        Assert.Equal(104, live.Shelters[cai].Plan!.Opening!.Tick);
        DeepState.SameAhead(control, resumed, 12);
    }
}
