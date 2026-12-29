using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Firmament.Host;

// The file already uses numeric action codes. Receipt 3 differs only by
// omitting generated strings, never a column or a column reference.
internal sealed class KeyframeProse
{
    [ThreadStatic] internal static KeyframeProse? Current;
    private readonly List<(int Start, int End)> ranges = [];
    internal bool Empty => ranges.Count == 0;

    // Ask the replay projection which strings it drops, then restore the file's
    // own filters (including the one that omits a standard incident label).
    internal static void Mark(JsonTypeInfo type)
    {
        if (type.Kind != JsonTypeInfoKind.Object) return;
        var file = type.Properties.Select(p => (Property: p, p.ShouldSerialize, p.CustomConverter)).ToArray();
        WorldStore.ProjectDecisions(type);
        foreach (var (property, include, converter) in file)
        {
            if (property.ShouldSerialize == include) continue;
            property.ShouldSerialize = include;
            property.CustomConverter = property.PropertyType == typeof(string) ? new Label(property.Name) : converter;
        }
    }

    private sealed class Label(string name) : JsonConverter<string>
    {
        // The compact writer has already emitted "name": when it asks for the value.
        private readonly int prefix = JsonEncodedText.Encode(name).EncodedUtf8Bytes.Length + 3;
        public override bool HandleNull => true;

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            int start = checked((int)(writer.BytesCommitted + writer.BytesPending)) - prefix;
            writer.WriteStringValue(value);
            Current!.ranges.Add((start, checked((int)(writer.BytesCommitted + writer.BytesPending))));
        }

        public override string Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            throw new NotSupportedException("Keyframe prose tracking is write-only.");
    }

    internal (int Removed, byte[] Digest) Replay(ReadOnlySpan<byte> raw)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int from = 0, removed = 0;
        foreach (var (start, end) in ranges)
        {
            // Drop the preceding comma, or the following one for a leading label.
            int before = start, after = end;
            if (start > from && raw[start - 1] == ',') before--;
            else if (raw[end] == ',') after++;
            hash.AppendData(raw[from..before]);
            removed += after - before;
            from = after;
        }
        ranges.Clear();
        hash.AppendData(raw[from..]); // Includes the unchanged binary columns.
        return (removed, hash.GetHashAndReset());
    }
}
