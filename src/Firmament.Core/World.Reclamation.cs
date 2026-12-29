using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record FallenTimber(int Tick, int Pieces, ShelterPart? Frame);
public sealed record Clearance(int PersonId, int Tick, FallenTimber Ruin)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BranchOrigin? Party { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FallenTimber? Debris { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Clearance? LastClearance { get; init; }
}

public sealed partial class World
{
    private static bool IsReclamationEvent(Act code) => code is Act.FallenFrame or Act.ClearedRuin or Act.Dismantled or
        Act.SoughtRebuildTimber or Act.ReturnedToRuin or Act.AbandonedRebuild;

    // Leaf coverings rot. The posts, beam and any unused bough can be cut free.
    private static int Salvage(ShelterPlot bed) =>
        bed.Parts.Count(part => part.Kind != PartKind.Roof) + (bed.Gathered ? 1 : 0) +
        (bed.Dwelling?.Brace != null ? 1 : 0) + (bed.Dwelling?.Door != null ? 1 : 0);

    private static string Pieces(int count) => count == 1 ? "one piece" : $"{count} pieces";

    // A skilled resident with an open bed can see exposed timber next door.
    // Check the food, water and competing claims on arrival, just as a visitor would.
    private Decision? InspectRuinNextDoor(Person p)
    {
        bool passing = rules.HasReclamationExpeditions && p.Goal.Code is Act.Ate or Act.Drank;
        if (p.Base != null || p.Lesson == null || p.Sites == null || !passing && p.Goal.Code != Act.Rested ||
            !HasSpareHour(p) || !passing && (p.At != Residence(p) || shelters![p.PlotId].Parts.Length > 0)) return null;
        foreach (var sight in p.Sites)
        {
            if (!sight.Ruins || sight.Site.Distance(p.At, Wraps) != 1 ||
                rules.HasReclamationExpeditions && !p.AllowsBridgeStep(p.At, sight.Site) ||
                FindCamp(sight.Site)?.Debris is not { Pieces: > 0 } ruin) continue;
            return () => (SetGoal(p with { At = sight.Site }, Act.VisitedRuin,
                $"My bed is open. I see {Pieces(ruin.Pieces)} of timber next door. I'll check whether I can rebuild there.",
                campSite: sight.Site), null);
        }
        return null;
    }

    private bool ClaimedGround(Cell at, int except) =>
        people.Any(q => q.Id != except && !q.Dead && (q.Base?.Site == at || q.Home == at || Residence(q) == at));

    private Camp Collapse(Camp camp, ShelterPlot bed, int hour)
    {
        var frame = bed.Parts.LastOrDefault(part => part.Kind != PartKind.Roof);
        int pieces = Salvage(bed) + (camp.Debris?.Pieces ?? 0);
        var ruin = new FallenTimber(hour, pieces, frame ?? camp.Debris?.Frame);
        Record(people[frame?.BuilderId ?? camp.BuilderId], Act.FallenFrame,
            $"The bed at {BoatPoint(camp.Site)} fell to ruin. The covering cannot be reused. " +
            $"Timbers trapped under the stones: {pieces}.", null, camp.Site);
        return camp with { Debris = ruin };
    }

    private Decision? ReclaimSite(Person p)
    {
        if (p.Base != null && p.Base.Site != p.At || p.Base == null && (p.SawHomeRoof || p.Claim != null) ||
            p.TimberFrom != null && !(rules.HasReclamationExpeditions && p.Rebuild?.Site == p.At) ||
            p.Provision != null || !Adult(p, tick)) return null;
        int index = CampIndex(p.At);
        if (index < 0) return rules.HasTowns ? InspectRuinNextDoor(p) : null;
        if (campWork.ContainsKey(index)) return null;
        var camp = camps[index];
        if (camp.Uses == 0 || camp.Debris == null && !camp.IsRuin(tick) ||
            p.Rebuild == null && !HasSpareHour(p)) return null;

        var bed = camp.Shelter!;
        var ruin = camp.Debris ?? new FallenTimber(camp.LastUsed + camp.DecayHours, 0, null);
        int wood = bed.Branches + ruin.Pieces;
        if (fires.Any(f => f.OutAt > tick && FireSite(f) == camp.Site)) return null;
        var home = p.Base;
        if (home == null)
        {
            // Decide from the ground underfoot. Do not clear a neighbor's plot
            // or a site without a credible way to eat, drink and finish a roof.
            bool shortOne = rules.HasReclamationExpeditions && camp.Debris is { Pieces: > 0 } &&
                p.Lesson != null && bed.PiecesToCover == wood + (bed.Gathered ? 1 : 0) + 1;
            if (p.Lesson == null && bed.Forks.Length < 2 || wood + bed.Forks.Length < 4 && !shortOne ||
                FruitInReach(p) is not { } food || WaterRoute(p) is not { Distance: <= MaxWaterWalk } ||
                ClaimedGround(p.At, p.Id)) return null;
            if (p.Rebuild is { } trip)
            {
                // The site is still viable. Rest this hour if a meal or drink is due next hour.
                if (p.TimberFrom == null && !CanCut(p, p.At)) return null;
                if (!HasSpareHour(p)) return () => (RestOnRebuildTrip(p, trip), null);
                if (p.TimberFrom == null) return () => (FindRebuildTimber(p, trip, canCut: true), null);
            }
            else if (shortOne) return SeekRebuildTimber(p, ruin, food);
            home = new CampBase(p.At, food.PatchId, tick);
        }

        return () =>
        {
            campWork.Add(index, bed with { Branches = wood });
            camps[index] = camp with { Debris = null, LastClearance = new(p.Id, tick, ruin) };
            string salvage = ruin.Pieces == 0 ? "No timber left in the stones." : $"Recovered {Pieces(ruin.Pieces)} of timber.";
            string reason = $"Spent an hour clearing the ruin at {BoatPoint(p.At)} for a home. " +
                $"{salvage} Wood available for rebuilding: {wood}.";
            if (p.Base == null)
                Record(p, Act.Adopt, $"My bed is uncovered. I can rebuild here near {patches[home.PatchId].Name} " +
                    "and fresh water.", home.PatchId, p.At);
            // The carried pole still needs its own delivery hour through BringTimber.
            return (SetGoal(p with { Base = home, Rebuild = null, Fatigue = p.Fatigue + 1 }, Act.ClearedRuin, reason,
                home.PatchId, p.At), null);
        };
    }

    // An exposed frame left vacant for a year needs fresh joints. A sound
    // beam can still be repaired by the normal inheritance path.
    private ShelterPart? WeatheredBeam(Person p, ShelterPlot bed)
    {
        if (p.Claim is not { } claim || bed.Covered ||
            claim.Since - people[claim.PreviousId].Goal.Since < Frontier.HoursPerYear) return null;
        return bed.Parts.FirstOrDefault(part => part.Kind == PartKind.Beam && part.Tick < claim.Since);
    }

    private Person Dismantle(Person p, ShelterPlot bed, ShelterPart beam)
    {
        int recovered = Salvage(bed);
        shelters![p.PlotId] = bed with { Parts = [], Gathered = false, Branches = bed.Branches + recovered, Dwelling = null };
        return SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.Dismantled,
            $"The empty frame at {BoatPoint(bed.Site)} weathered for a year. Spent an hour taking down " +
            $"the beam from hour {beam.Tick} and its supports. Kept {Pieces(recovered)} for a new frame here.");
    }
}
