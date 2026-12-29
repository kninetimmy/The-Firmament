namespace Firmament.Core;

public sealed partial class World
{
    private static string DoorDirection(Corner edge) => edge switch
    {
        Corner.NW => "north",
        Corner.NE => "east",
        Corner.SE => "south",
        Corner.SW => "west",
        _ => throw new ArgumentOutOfRangeException(nameof(edge))
    };

    private HomeProposal? ChooseHomePlan(Person builder, IEnumerable<Person> vacant, Person?[] partners)
    {
        List<HomeProposal> offers = [];
        var own = shelters![builder.PlotId];
        Consider(own, null);
        foreach (var former in vacant)
        {
            var old = shelters[former.PlotId];
            if (old.Site != builder.At && !builder.AllowsBridgeStep(builder.At, old.Site)) continue;
            Consider(old, former);
        }

        if (offers.Count == 0) return null;
        // Consider the home plot first so a tie never displaces the household.
        var best = offers.MinBy(item => item.Plan.EstimatedHours)!;
        string detail = best.Plan.Reason;
        foreach (var other in offers)
        {
            if (other == best) continue;
            var site = other.Former == null ? own.Site : shelters[other.Former.PlotId].Site;
            detail += $" {other.Plan.Method} at {BoatPoint(site)}: {other.Plan.EstimatedHours} h.";
        }
        return best with { Plan = best.Plan with { Reason = detail } };

        void Consider(ShelterPlot bed, Person? former)
        {
            bool salvage = former != null
                ? !bed.Covered && tick - former.Goal.Since >= Frontier.HoursPerYear &&
                    bed.Parts.Any(part => part.Kind == PartKind.Beam)
                : WeatheredBeam(builder, bed) != null;
            var method = salvage ? HomeMethod.Salvage :
                former != null || bed.Parts.Length > 0 ? HomeMethod.Repair : HomeMethod.Build;
            var old = bed.Plan;
            if (old != null)
            {
                Offer(method, old.DoorEdge, old.WallEdge, old.NeighborId, old.Wall);
                return;
            }

            // Only the resident on this plot can negotiate a shared boundary.
            // An applicant looking next door can inspect the vacant frame from here.
            if (HomeEdges(builder, bed.Site, null) is { } edges)
                Offer(method, edges.Door, edges.Wall, null, null);
            if (former != null || builder.Claim != null || method != HomeMethod.Build) return;
            foreach (var (neighbor, shared, wall) in ShareableWalls(builder, partners))
            {
                if (HomeEdges(builder, bed.Site, shared) is { } extension)
                    Offer(HomeMethod.Extend, extension.Door, shared, neighbor.Id, wall);
            }

            void Offer(HomeMethod option, Corner door, Corner side, int? neighbor, HomePiece? wall)
            {
                var (hours, costs) = HomeEstimate(bed, option, wall != null, builder);
                string entrance = former != null && old?.Opening == null ? "I propose a door facing" : "The doorway faces";
                string reason = $"{option} at {BoatPoint(bed.Site)}. I estimate {hours} h: {costs} " +
                    $"{entrance} {DoorDirection(door)}. I learned to roof at hour {builder.Lesson!.Tick}.";
                if (rules.HasStreets && bed.Site == builder.At)
                {
                    var next = Valley.Neighbors(bed.Site, Wraps)[((int)door + 3) % 4];
                    if (LaneBetween(bed.Site, next) is { } lane)
                    {
                        string destination = WellAt(next) ? $" to the {WellName(next)}" :
                            FindCamp(next)?.Commons != null ? " to the meeting place" : "";
                        reason += $" I kept the lane{destination} paved at hour {lane.PavedAt} open for deliveries.";
                    }
                    else if (rules.HasSettlementStreets && old == null)
                    {
                        var sight = RememberedStreet(builder, next);
                        if (HasFrontage(sight))
                        {
                            string street = sight.Roads != 0 ? "road" : "worn path";
                            reason += $" I can step straight onto the {street} at {BoatPoint(next)}.";
                        }
                    }
                }
                if (option == HomeMethod.Extend)
                    reason += $" {people[neighbor!.Value].Name} agreed to share the wall from hour {wall!.Tick}.";
                if (former != null)
                {
                    reason += $" Taking up {former.Name}'s vacant plot.";
                    if (old?.Foundation is { } footing) reason += $" Kept the footing from hour {footing.Tick}.";
                }
                offers.Add(new(new(option, builder.Id, tick, door, side, neighbor, hours, reason,
                    old?.Foundation, wall, old?.Opening), former));
            }
        }
    }
}
