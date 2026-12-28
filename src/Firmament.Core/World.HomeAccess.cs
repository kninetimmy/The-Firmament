namespace Firmament.Core;

public sealed partial class World
{
    // FillNeighbors starts east; the clockwise edge starting at NE faces east.
    private static Corner NextCorner(int index) => (Corner)((index + 1) % 4);
    private static Corner Opposite(Corner side) => (Corner)(((int)side + 2) % 4);

    // Reserve a neighbor's entrance even before the opening is finished.
    private static bool DoorOn(HomePlan? plan, Corner side) =>
        plan?.DoorEdge == side || plan?.Opening?.From == side;

    // The strip belongs to the approach, whichever end the builder stands on.
    private Street? LaneBetween(Cell site, Cell next)
    {
        if (!rules.HasStreets) return null;
        if (FindCamp(site)?.Street is { PavedAt: not null } here && here.Approach == next) return here;
        return FindCamp(next)?.Street is { PavedAt: not null } there && there.Approach == site ? there : null;
    }

    private (Corner Door, Corner Wall)? HomeEdges(Person p, Cell site, Corner? shared, Corner? keepDoor = null)
    {
        Span<Cell> around = stackalloc Cell[4];
        Valley.FillNeighbors(site, Wraps, around);
        Span<Corner> walls = stackalloc Corner[4];
        Span<int> access = stackalloc int[4];
        access.Fill(-1);
        int count = 0;
        Corner? wall = shared;
        for (int i = 0; i < around.Length; i++)
        {
            var next = around[i];
            var side = NextCorner(i);
            if (side == shared) continue;
            // Looking at a vacant frame from next door, only the way back is visible.
            if (p.At != site && next != p.At)
            {
                walls[count++] = side;
                continue;
            }
            if (!Frontier.Contains(next, Wraps))
            {
                wall ??= side;
                continue;
            }
            int plot = LastHomeAt(next);
            var plan = plot < 0 ? null : shelters![plot].Plan;
            var facing = Opposite(side);
            var lane = LaneBetween(site, next);
            bool entrance = DoorOn(plan, facing) || lane != null;
            if (Frontier.Water(frontier!.Terrain(next)) || !p.AllowsBridgeStep(site, next) ||
                lane?.GateAt == null && (plan?.WallEdge == facing || plan?.Wall?.From == facing))
            {
                if (!entrance) wall ??= side;
                continue;
            }

            if (lane != null)
            {
                bool publicPlace = FindCamp(next) is { Well: not null } or { Commons: not null };
                access[i] = lane.RunoffAt != null ? 1 : publicPlace ? 7 : 6;
                continue;
            }
            if (!entrance) walls[count++] = side;
            if (rules.HasSettlementStreets && p.At == site)
            {
                var sight = RememberedStreet(p, next);
                if (HasFrontage(sight))
                {
                    access[i] = sight.Roads != 0 ? 5 : 4;
                    continue;
                }
                if (sight.Ground != Footing.Open)
                {
                    access[i] = 0;
                    continue;
                }
            }
            access[i] = ImprovedRoad(next) ? 4 :
                p.Road?.Course.Contains(next) == true || p.Directions?.Course.Contains(next) == true ? 3 :
                Valley.OnTrail(p, next) || Valley.Familiar(p.Home, next) || next == p.At ? 2 : plot < 0 ? 1 : 0;
        }

        // Prefer a blocked edge for the wall. Otherwise leave at least one legal side for it.
        if (wall is { } fixedSide)
        {
            walls[0] = fixedSide;
            count = 1;
        }
        (Corner Door, Corner Wall)? edges = null;
        int best = -1;
        for (int i = 0; i < around.Length; i++)
        {
            if (access[i] <= best) continue;
            var door = NextCorner(i);
            if (keepDoor != null && keepDoor != door) continue;
            foreach (var side in walls[..count])
            {
                if (side == door) continue;
                best = access[i];
                edges = (door, side);
                break;
            }
        }
        return edges;
    }

    private IEnumerable<(Person Neighbor, Corner Edge, HomePiece Wall)> ShareableWalls(Person p, Person?[] partners)
    {
        var around = Valley.Neighbors(p.At, Wraps);
        for (int i = 0; i < around.Length; i++)
        {
            var site = around[i];
            if (!Frontier.Contains(site, Wraps) || Frontier.Water(frontier!.Terrain(site)) ||
                !p.AllowsBridgeStep(p.At, site) || LaneBetween(p.At, site) != null) continue;
            var edge = NextCorner(i);
            var facing = Opposite(edge);
            foreach (var owner in PeopleAt(site))
            {
                if (!FreeAtHome(owner, partners) || Recall(owner, p.Id)?.Refused == true ||
                    Recall(p, owner.Id)?.Refused == true) continue;
                var house = shelters![owner.PlotId];
                if (house.Site != site || !house.Covered || house.Plan is not { Enclosed: true, Wall: { } part } neighbor ||
                    neighbor.WallEdge != facing || DoorOn(neighbor, facing) ||
                    part.From != facing || part.To != NextCorner((int)facing)) continue;
                yield return (owner, edge, part with { From = edge, To = Opposite(part.To) });
            }
        }
    }
}
