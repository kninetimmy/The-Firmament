using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;

namespace Firmament.Host;

// Only the live map needs this projection. Saves, replay and API consumers
// still receive every cell that an explorer has visited.
internal static class MapJson
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { SummarizeTrail } }
    };

    internal static void SummarizeTrail(JsonTypeInfo info)
    {
        if (info.Type != typeof(Person)) return;
        var trail = info.Properties.Single(p => p.Name == "trail");
        info.Properties.Remove(trail);
        var count = info.CreateJsonPropertyInfo(typeof(int?), "trailLength");
        count.Get = value => ((Person)value).Trail?.Length;
        count.ShouldSerialize = (_, length) => length != null;
        info.Properties.Add(count);
    }
}
