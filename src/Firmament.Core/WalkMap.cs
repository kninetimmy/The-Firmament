using System.Collections.Immutable;

namespace Firmament.Core;

// The trail identifies the known cells. Only the walker's own observations
// and address determine the cost of crossing their edges (Passage.Between).
internal readonly record struct WalkMap(ImmutableArray<BridgePath> Bridges, ImmutableArray<StreetSight> Streets,
    Cell Home, Cell? Camp, int? Plot, Cell? Inside)
{
    internal static WalkMap Of(Person p)
    {
        if (p.Streets.IsDefault) return new(p.KnownBridges, default, default, null, null, null);
        // A resident starting inside a closed house must use its door. A
        // passing walker can continue around the outside of that same wall.
        Cell? inside = null;
        if (!p.Outside)
            foreach (var sight in p.Streets)
                if (sight.Site == p.At && sight.Ground == Footing.Roof && sight.Closed != 0)
                {
                    inside = p.At;
                    break;
                }
        return new(p.KnownBridges, p.Streets, p.Home, p.Base?.Site, p.Claim?.PlotId, inside);
    }
}
