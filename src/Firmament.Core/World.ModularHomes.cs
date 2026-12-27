namespace Firmament.Core;

public sealed partial class World
{
    private sealed record HomeProposal(HomePlan Plan, Person? Former = null);

    // Planning and consent precede movement. They reserve a real hour just as a lesson does.
    private bool FreeAtHome(Person p, Person?[] partners) =>
        p.Base == null && p.Goal.Since != tick && p.At == Residence(p) && partners[p.Id] == null &&
        p.Ember == null && p.Provision == null && p.TimberFrom == null && Adult(p, tick) &&
        HasSpareHour(p) && ChildOf(p.Id, tick) is not { Hunger: >= ShareSize };

    private bool CanPlanHome(Person p, Person?[] partners) =>
        p.Lesson != null && p.Goal.Code is Act.Rested or Act.AtCover &&
        shelters![p.PlotId].Plan == null && FreeAtHome(p, partners);

    private void StartHome(Person p, HomeProposal proposal)
    {
        var plan = proposal.Plan;
        if (proposal.Former is { } former)
            p = p with { Claim = new(former.PlotId, former.Id, tick) };

        var bed = shelters![p.PlotId];
        if (plan.Method == HomeMethod.Extend && plan.NeighborId is int id)
        {
            var neighbor = people[id];
            people[id] = SetGoal(neighbor, Act.SharedWall,
                $"Agreed to let {p.Name} build against my wall at {BoatPoint(neighbor.At)}. My doorway stays clear.");
        }
        shelters[p.PlotId] = bed with { Plan = plan };
        people[p.Id] = SetGoal(p, Act.PlannedHome, plan.Reason);
    }

    private void ArrangeHomeWork(Person?[] partners)
    {
        foreach (var p in people)
        {
            if (p.Dead || p.Lesson == null || shelters![p.PlotId].Plan is not { Enclosed: false } plan ||
                !FreeAtHome(p, partners)) continue;
            var bed = shelters[p.PlotId];
            if (WeatheredBeam(p, bed) != null) continue;
            if (p.Claim?.Since == plan.Tick && !plan.HasEarthwork)
            {
                // From the old address only the near side was visible. Check
                // the far side for another doorway before compacting the earth.
                var layout = HomeEdges(p, bed.Site, null, plan.DoorEdge) ?? HomeEdges(p, bed.Site, null);
                if (layout is not { } inspected) continue;
                plan = plan with { WallEdge = inspected.Wall, DoorEdge = inspected.Door };
            }
            people[p.Id] = FitHomePiece(p, bed, plan);
        }
    }
}
