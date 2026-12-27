namespace Firmament.Core;

public sealed partial class World
{
    // The earth is dug and compacted on site. Each of these jobs displaces an
    // hour of ordinary work. The frame still consumes real boughs or hauled poles.
    private Person FitHomePiece(Person p, ShelterPlot bed, HomePlan plan)
    {
        HomePiece Make(Corner edge, string material) =>
            new(edge, (Corner)(((int)edge + 1) % 4), p.Id, tick, material, 1);

        HomePiece piece;
        Act act;
        if (plan.Foundation == null)
        {
            piece = Make(plan.WallEdge, "Tamped earth");
            plan = plan with { Foundation = piece };
            act = Act.LaidFooting;
        }
        else if (plan.Wall == null)
        {
            piece = Make(plan.WallEdge, "Rammed earth");
            plan = plan with { Wall = piece };
            act = Act.RaisedWall;
        }
        else
        {
            piece = Make(plan.DoorEdge, "Open passage");
            plan = plan with { Opening = piece };
            act = Act.OpenedDoor;
        }
        string change = bed.Plan!.DoorEdge == plan.DoorEdge ? "" :
            $" I moved the doorway from {DoorDirection(bed.Plan.DoorEdge)} to {DoorDirection(plan.DoorEdge)} " +
            "to keep the neighbors' entrances open.";
        shelters![p.PlotId] = bed with { Plan = plan };
        return SetGoal(p with { Fatigue = p.Fatigue + 1 }, act,
            $"{piece.Material} at {BoatPoint(bed.Site)}, {piece.From}–{piece.To}. " +
            $"One hour on the {plan.Method} plan from hour {plan.Tick}.{change}");
    }

    internal (int Hours, string Costs) HomeEstimate(ShelterPlot bed, HomeMethod method, bool hasWall, Person builder)
    {
        bool salvage = method == HomeMethod.Salvage;
        int recovered = salvage ? Salvage(bed) : 0;
        var frame = salvage
            ? bed with { Parts = [], Gathered = false, Branches = bed.Branches + recovered }
            : bed;
        int fit = frame.PiecesToCover;
        int ready = frame.Gathered ? 1 : 0;
        int local = ready + frame.Branches;

        // A spare goes straight onto the frame. Don't look past a vacant plot
        // at a pile the builder can't see, or claim anything while comparing.
        int spares = local > fit || builder.Sites == null ? 0 : builder.Sites.Count(s =>
            s.Site.Distance(builder.At, Wraps) <= 1 && s.Site.Distance(frame.Site, Wraps) == 1 &&
            HasSpare(CampIndex(s.Site)));

        // Cut and deliver each pole. Except for a stem at the bed, allow at
        // least one step out and one loaded step back. Learn the wedge once.
        int loads = Math.Max(0, fit + 1 - local - spares);
        bool atBed = loads > 0 && CanCut(builder, frame.Site);
        bool learn = loads > 0 && builder.WedgeAt == null;
        int Fetch(int count) => count <= 0 ? 0 : 4 * count - (atBed ? 2 : 0) + (learn ? 1 : 0);

        // The last piece is next year's covering, using only what remains.
        int work = fit + Math.Min(frame.Branches, Math.Max(0, fit - ready));
        int haul = Fetch(loads - 1);
        int upkeep = 1 + (fit >= ready && fit < local ? 1 : 0) + Fetch(loads) - haul;
        int earth = (bed.Plan?.Foundation == null ? 1 : 0) + (hasWall ? 0 : 1) + (bed.Plan?.Opening == null ? 1 : 0);
        int total = 1 + (salvage ? 1 : 0) + work + haul + earth + upkeep;
        string cost = "1 h to plan";
        if (salvage) cost += $", 1 h to free {Pieces(recovered)} of old timber";
        if (earth > 0) cost += $", {earth} h for the enclosure";
        if (work > 0) cost += $", {work} h for the frame and roof";
        if (haul > 0) cost += $", at least {haul} h to cut and deliver timber";
        cost += $" and {upkeep} h for next year's covering.";
        if (spares > 0) cost += spares == 1 ? " I see a spare pole next door." : $" I see {spares} spare poles nearby.";
        if (learn) cost += " I allowed 1 h to work out how to cut a stem.";
        return (total, cost);
    }
}
