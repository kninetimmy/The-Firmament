using System.Text.Json;
using System.Text.Json.Serialization;
using Firmament.Core;

namespace Firmament.Host;

public sealed partial class WorldStore
{
    // Keep the serializer's pooled streaming, but write the frequent numeric fields
    // directly. Replay checks these bytes with the original facts projection.
    private sealed class IncidentWriter : JsonConverter<Incident>
    {
        internal static readonly JsonSerializerOptions Options = new(Facts) { Converters = { new IncidentWriter() } };
        private static readonly JsonEncodedText Tick = JsonEncodedText.Encode(nameof(Incident.Tick));
        private static readonly JsonEncodedText PersonId = JsonEncodedText.Encode(nameof(Incident.PersonId));
        private static readonly JsonEncodedText PatchId = JsonEncodedText.Encode(nameof(Incident.PatchId));
        private static readonly JsonEncodedText Code = JsonEncodedText.Encode(nameof(Incident.Code));
        private static readonly CellWriter Cells = new();

        public override Incident Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException("The save projection only writes incidents.");

        public override void Write(Utf8JsonWriter writer, Incident value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber(Tick, value.Tick);
            writer.WriteNumber(PersonId, value.PersonId);
            if (value.PatchId is int patch) writer.WriteNumber(PatchId, patch);
            else writer.WriteNull(PatchId);
            writer.WriteNumber(Code, (int)value.Code);
            Optional(nameof(Incident.Exchange), value.Exchange);
            Optional(nameof(Incident.DryingJob), value.DryingJob);
            Optional(nameof(Incident.Pot), value.Pot);
            Optional(nameof(Incident.MealChoice), value.MealChoice);
            if (value.MealPartnerId is int partner) writer.WriteNumber(nameof(Incident.MealPartnerId), partner);
            Site(nameof(Incident.CampSite), value.CampSite);
            Site(nameof(Incident.Tree), value.Tree);
            Site(nameof(Incident.RiverStep), value.RiverStep);
            if (value.FireId is int fire) writer.WriteNumber(nameof(Incident.FireId), fire);
            Optional(nameof(Incident.TwinSeed), value.TwinSeed);
            Optional(nameof(Incident.Crop), value.Crop);
            Optional(nameof(Incident.Blade), value.Blade);
            Optional(nameof(Incident.Diversion), value.Diversion);
            Optional(nameof(Incident.Smelt), value.Smelt);
            writer.WriteEndObject();

            void Site(string name, Cell? cell)
            {
                if (cell is not { } site) return;
                writer.WritePropertyName(name);
                Cells.Write(writer, site, options);
            }

            void Optional<T>(string name, T? item) where T : class
            {
                if (item == null) return;
                writer.WritePropertyName(name);
                JsonSerializer.Serialize(writer, item, options);
            }
        }
    }
}
