namespace Firmament.Core;

public sealed partial class World
{
    private static StreetSight RememberedStreet(Person p, Cell site)
    {
        foreach (var sight in p.Streets.AsSpan())
            if (sight.Site == site) return sight;
        return default;
    }

    // A street can run past the new door without a single step across the plot.
    private static bool HasFrontage(StreetSight next) =>
        next.Ground == Footing.Open && (next.Roads | next.Paths) != 0;

    private enum PlotRoom { ThroughRoute, Endpoint, Clear }

    // Compare in order. The first equally useful plot keeps the old walking order.
    private sealed record HouseholdPlot(Cell Site, Cell? Via, int? Former,
        (PlotRoom Room, int Frontage, int Nearby, bool OpenApproach, bool Reuse) Rank, string Reason);

    private HouseholdPlot WeighPlot(Person parent, Cell site, Cell? via = null, int? former = null)
    {
        var here = RememberedStreet(parent, site);
        int edges = here.Roads | here.Paths;
        Cell? road = null, path = null;
        bool home = false, fruit = false, granary = false, work = false;
        bool water = (Valley.OnTrail(parent, site) || Valley.Familiar(parent.Home, site)) &&
            frontier!.Shore(site) is { } source && Frontier.Fresh(source.Code);
        foreach (var next in frontier!.Neighbors(site))
        {
            var sight = RememberedStreet(parent, next);
            int facing = StreetSight.Side(next, site);
            if (((sight.Roads | sight.Paths) & facing) != 0) edges |= StreetSight.Side(site, next);
            if (!parent.AllowsBridgeStep(site, next)) continue;
            home |= sight.Ground == Footing.Roof && sight.PlotId is int neighbor && neighbor != parent.PlotId;
            if ((sight.Closed & facing) != 0 && (sight.Gates & facing) == 0) continue;
            if (HasFrontage(sight))
            {
                if (sight.Roads != 0) road ??= next;
                else path ??= next;
            }
            water |= rules.HasWellLifecycle
                ? next.Distance(parent.At, Wraps) <= 1 && WellAt(next)
                : !parent.KnownWells.IsDefault && parent.KnownWells.Contains(next);
            if (PriorSighting(parent, next) is { Ruins: false } camp)
            {
                work |= camp.Work != TownTrade.None && tick - camp.Tick < RememberCampHours;
                granary |= camp.FoodTally is { } tally && tick < tally.Until;
            }
            if (!patchSites.TryGetValue(next, out int id)) continue;
            int index = SightIndex(parent.Memory, id);
            fruit |= index < parent.Memory.Length && parent.Memory[index].PatchId == id && parent.Memory[index].Portions > 0;
        }

        var room = edges == 0 ? PlotRoom.Clear :
            int.IsPow2(edges) ? PlotRoom.Endpoint : PlotRoom.ThroughRoute;
        List<string> nearby = [];
        if (home) nearby.Add("another home");
        if (water) nearby.Add("drinking water");
        if (fruit) nearby.Add("a spot where I saw fruit");
        if (granary) nearby.Add("a granary with food on the tally");
        if (work) nearby.Add("a place that called for help");
        string reason = room == PlotRoom.ThroughRoute ? "I couldn't find room off the through route." :
            room == PlotRoom.Endpoint ? "It's at the end of a route I know." :
            road is { } street ? $"It's beside the road at {BoatPoint(street)}, leaving it clear." :
            path is { } track ? $"It's beside the worn path at {BoatPoint(track)}, leaving it clear." :
            "I can reach it from this roof without building on a path I know.";
        if (nearby.Count > 0) reason += $" I remember {string.Join(" and ", nearby)} next door.";
        bool open = via == null || RememberedStreet(parent, via.Value).Ground == Footing.Open;
        return new(site, via, former, (room, road != null ? 2 : path != null ? 1 : 0, nearby.Count, open,
            via == null && former != null), reason);
    }
}
