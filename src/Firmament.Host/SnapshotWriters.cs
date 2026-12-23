using System.Text.Json;
using System.Text.Json.Serialization;
using Firmament.Core;

namespace Firmament.Host;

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
