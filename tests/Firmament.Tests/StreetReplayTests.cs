using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed class StreetReplayTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-street-replay-");
    public void Dispose() => directory.Delete(recursive: true);

    [Fact]
    public void StreetMemoryAndTravelMatchAcrossWorkersAndReopening()
    {
        const int seed = 2339, checkpoint = 100, tail = 50;
        var serial = new World(seed, rules: RuleSet.StreetAccess) { DecisionWorkers = 1 };
        var parallel = new World(seed, rules: RuleSet.StreetAccess) { DecisionWorkers = 4 };
        DeepState.SameAhead(serial, parallel, checkpoint);

        var saved = parallel.CaptureKeyframe();
        Assert.Contains(saved.People, p => !p.Dead && !p.Streets.IsDefaultOrEmpty);
        Incident[] recent = [.. ValleyClock.Recent(parallel.Observe()).Events];
        var cancellation = TestContext.Current.CancellationToken;
        string path = Path.Combine(directory.FullName, "streets.keyframe");
        byte[] digest;
        using (var file = File.Create(path))
            digest = KeyframeCodec.Encode(saved, recent, 2, bytes => file.Write(bytes.Span), cancellation);

        var (state, pages, trail) = KeyframeCodec.Decode(path, digest, 3, cancellation);
        Assert.Equal(recent, trail);
        // The journal supplies the older pages that the keyframe does not carry.
        var resumed = new World(state.Seed, rules: state.Level) { DecisionWorkers = 4 };
        World.ReplayIndex.Resume(resumed, state with { Events = [.. saved.Events.Take(pages * PagedJournal.PageSize), .. state.Events] });

        DeepState.SameAhead(serial, resumed, tail);
        var journal = resumed.ReadJournal().Events;
        Assert.Equal(serial.ReadJournal().Events, journal);
        Assert.Contains(journal, e => e.Tick > checkpoint && e.Code == Act.SkirtedPlot);
    }
}
