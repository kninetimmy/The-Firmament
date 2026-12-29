using System.Security.Cryptography;
using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public sealed class KeyframeCheckpointTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void OnePassMatchesTheSeparateFileAndReplayEncodings(int lanes)
    {
        var state = DeepState.Control(2339, RuleSet.SettlementStreets, 36).CaptureKeyframe();
        var person = state.People[0];
        const string wording = "The \"Reason\": field, a backslash \\ and a new line.\n梨";
        var trek = new Trek(state.Tick, person.At, person.Id, null, null, 0)
        {
            Caravan = new(wording, [person.At, person.Home], [])
        };
        // Cross a resident chunk boundary. Name is evidence on a person but not on a patch.
        var people = Enumerable.Range(0, 257).Select(i => state.People[i % state.People.Length] with { Id = i }).ToArray();
        people[0] = person with
        {
            Name = wording,
            Goal = person.Goal with { Action = wording, Reason = wording, GlazedAt = 12 },
            Encounters = [new(1, 12, Act.Ate, false) { Action = wording }],
            Trek = trek,
            SawHomeRoof = true
        };
        var entry = state.Events[0] with { Kind = wording, Detail = wording };
        state = state with { People = people, Events = [.. state.Events, entry] };
        Incident[] recent = [state.Events[0], entry];

        var cancellation = TestContext.Current.CancellationToken;
        using var expected = new MemoryStream();
        var file = KeyframeCodec.Encode(state, recent, 1, bytes => expected.Write(bytes.Span), cancellation);
        var digest = KeyframeCodec.ReplayDigest(state, recent, 1, cancellation);

        using var actual = new MemoryStream();
        using var replay = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Assert.Equal(file, KeyframeCodec.Encode(state, recent, lanes, bytes => actual.Write(bytes.Span), cancellation, replay));
        Assert.Equal(expected.ToArray(), actual.ToArray());
        Assert.Equal(digest, replay.GetHashAndReset());
    }

    [Fact]
    public void ACombinedWritePropagatesCancellationAndWriterErrors()
    {
        var state = new World(1407).CaptureKeyframe();
        using var stop = new CancellationTokenSource();
        using var replay = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var error = new IOException("Checkpoint volume is full.");
        int writes = 0;
        Assert.Same(error, Assert.Throws<IOException>(() => KeyframeCodec.Encode(state, [], 2, _ =>
        {
            if (++writes == 4) throw error;
        }, stop.Token, replay)));
        using var cancelled = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Assert.Throws<OperationCanceledException>(() => KeyframeCodec.Encode(state, [], 2, _ => stop.Cancel(), stop.Token, cancelled));
    }
}
