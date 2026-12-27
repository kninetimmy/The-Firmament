using System.Text.Json.Serialization;

namespace Firmament.Core;

[JsonConverter(typeof(JsonStringEnumConverter<HomeMethod>))]
public enum HomeMethod { Build, Repair, Salvage, Extend }

// As with a roof, an edge runs clockwise from one corner to the next.
// A shared wall keeps its original builder and date on both plots.
public sealed record HomePiece(Corner From, Corner To, int BuilderId, int Tick, string Material, int Hours);

public sealed record HomePlan(HomeMethod Method, int BuilderId, int Tick, Corner DoorEdge, Corner WallEdge,
    int? NeighborId, int EstimatedHours, string Reason,
    HomePiece? Foundation = null, HomePiece? Wall = null, HomePiece? Opening = null)
{
    [JsonIgnore]
    internal bool HasEarthwork => Foundation != null || Wall != null;

    [JsonIgnore]
    internal bool Enclosed => Foundation != null && Wall != null && Opening != null;
}
