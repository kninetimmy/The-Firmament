using System.Buffers;
using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Serialization;
using Firmament.Core;

namespace Firmament.Host;

internal static class SnapshotWriter
{
    internal const int ChunkSize = 256 * 1024;

    internal static void Write(Stream target, Snapshot state, JsonSerializerOptions options)
    {
        if (state.People.Length < 1024 || Environment.ProcessorCount == 1)
        {
            JsonSerializer.Serialize(target, state, options);
            return;
        }

        // Only JSON encoding runs ahead. Compression, disk limits and writes
        // stay on the clock thread. Fixed chunks keep the file size repeatable.
        // A checkpoint compresses a whole block at once. Let the encoder
        // fill the next block while the clock thread writes the current one.
        int ahead = target is BlockStream ? BlockStream.BlockSize : 4 * ChunkSize;
        var pipe = new Pipe(new PipeOptions(pauseWriterThreshold: ahead,
            resumeWriterThreshold: ahead / 2, minimumSegmentSize: ChunkSize, useSynchronizationContext: false));
        using var stop = new CancellationTokenSource();
        using var source = pipe.Reader.AsStream();
        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);
        var producer = Task.Run(async () =>
        {
            try
            {
                await JsonSerializer.SerializeAsync(pipe.Writer, state, options, stop.Token);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            finally
            {
                pipe.Writer.Complete();
            }
        });
        try
        {
            int count;
            while ((count = source.ReadAtLeast(buffer.AsSpan(0, ChunkSize), ChunkSize, throwOnEndOfStream: false)) > 0)
                target.Write(buffer, 0, count);
        }
        finally
        {
            // A failed disk write must release a producer waiting for space.
            ArrayPool<byte>.Shared.Return(buffer);
            stop.Cancel();
            producer.GetAwaiter().GetResult();
        }
    }
}

// Trails and food memories account for most of a mature checkpoint.
// Keep the original numeric fields and order, including during replay checks.
internal sealed class CellWriter : JsonConverter<Cell>
{
    private static readonly JsonEncodedText X = JsonEncodedText.Encode(nameof(Cell.X));
    private static readonly JsonEncodedText Y = JsonEncodedText.Encode(nameof(Cell.Y));

    public override Cell Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException("The save projection only writes cells.");

    public override void Write(Utf8JsonWriter writer, Cell value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(X, value.X);
        writer.WriteNumber(Y, value.Y);
        writer.WriteEndObject();
    }
}

internal sealed class SightingWriter : JsonConverter<Sighting>
{
    private static readonly JsonEncodedText PatchId = JsonEncodedText.Encode(nameof(Sighting.PatchId));
    private static readonly JsonEncodedText Portions = JsonEncodedText.Encode(nameof(Sighting.Portions));
    private static readonly JsonEncodedText Tick = JsonEncodedText.Encode(nameof(Sighting.Tick));

    public override Sighting Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException("The save projection only writes sightings.");

    public override void Write(Utf8JsonWriter writer, Sighting value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(PatchId, value.PatchId);
        writer.WriteNumber(Portions, value.Portions);
        writer.WriteNumber(Tick, value.Tick);
        writer.WriteEndObject();
    }
}
