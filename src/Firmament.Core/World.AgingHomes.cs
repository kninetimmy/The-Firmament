namespace Firmament.Core;

public sealed partial class World
{
    // Coverings wear from installation. The walls and frame count from the
    // last occupant's death or departure, not a trip away from home.
    private long VacantHomeDue(int index, ShelterPlot bed)
    {
        var owner = people[index];
        if (!owner.Dead || bed.Parts is [.., { Kind: PartKind.Roof }] ||
            bed.Parts.Length == 0 && bed.Plan?.Wall == null && !bed.Walled) return long.MaxValue;
        IndexHomes();
        int vacant = Math.Max(owner.Goal.Since, bed.ClaimReleasedAt ?? 0);
        if (homeSites.ClaimedUntil.TryGetValue(index, out int? last))
        {
            if (last == null) return long.MaxValue;
            vacant = Math.Max(vacant, last.Value);
        }
        return (long)vacant + (bed.Walled || bed.Plan?.Wall != null ? bed.WallHours : bed.FrameHours);
    }

    private ShelterPlot AgeVacantHome(ShelterPlot bed)
    {
        if (bed.Walled || bed.Plan?.Wall != null) return LoseWalls(bed, null);
        var frame = bed.Parts[^1];
        int pieces = Salvage(bed);
        Record(people[frame.BuilderId], Act.FallenFrame,
            $"The vacant frame from hour {frame.Tick} at {BoatPoint(bed.Site)} fell. " +
            $"Left {Pieces(pieces)} of timber on the plot.", null);
        return bed with { Parts = [], Gathered = false, Dwelling = null, Branches = bed.Branches + pieces };
    }

    private ShelterPlot LoseWalls(ShelterPlot bed, Cell? camp)
    {
        var home = bed.Dwelling;
        var wall = bed.Plan?.Wall;
        int builder = home?.Mud?.DiggerId ?? wall!.BuilderId;
        int built = home?.Mud?.DugAt ?? wall!.Tick;
        string door = home?.Door is { } joint ? $" The door hung at hour {joint.Tick} fell with it." : "";
        Record(people[builder], Act.WallsDecayed,
            $"Left uncovered, the wall from hour {built} at {BoatPoint(bed.Site)} crumbled.{door}", null, camp);
        // Leave the footing for a new plan. A neighbor's own wall stays in place.
        return bed with
        {
            Plan = bed.Plan == null ? null : bed.Plan with { Wall = null, Opening = null, NeighborId = null },
            Dwelling = home?.Brace == null ? null : new(Brace: home.Brace)
        };
    }
}
