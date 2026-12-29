using System.Text.Json.Serialization;

namespace Firmament.Core;

// Remember the fallen frame, not a reservation on the site or the tree.
public sealed record RebuildTrip(Cell Site, int FallenAt, int Since);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RebuildTrip? Rebuild { get; init; }
}

public sealed partial class World
{
    private bool CanKeepRebuilding(Person p, RebuildTrip trip) =>
        p.Base == null && p.Claim == null && !p.SawHomeRoof && p.Provision == null && p.Ember == null &&
        p.Wage == null && p.Trek == null && p.Crossing == null && ChildOf(p.Id, tick) == null &&
        tick - trip.Since < RememberCampHours;

    private Decision? SeekRebuildTimber(Person p, FallenTimber ruin, Sighting food)
    {
        if (ChildOf(p.Id, tick) != null || IsFarmland(p.At)) return null;
        if ((CanCut(p, p.At) ? p.At : TimberStep(p)) is not { } step) return null;
        var trip = new RebuildTrip(p.At, ruin.Tick, tick);
        string plan = step == p.At ? "I see a straight stem here." : "I'll look for a straight stem and bring it back.";
        return () => (SetGoal(p with { At = step, Rebuild = trip }, Act.SoughtRebuildTimber,
            $"I inspected the ruin at {BoatPoint(p.At)}. Even with {Pieces(ruin.Pieces)} under the stones, " +
            $"I'm one pole short of a roof. {plan}", food.PatchId, p.At), null);
    }

    private Person RestOnRebuildTrip(Person p, RebuildTrip trip) => SetGoal(RestOnRoad(p), Act.RestedOnTrail,
        $"Stopped to rest on the timber trail for {BoatPoint(trip.Site)}.");

    private Person FindRebuildTimber(Person p, RebuildTrip trip, bool canCut)
    {
        var worker = SearchForTimber(p, new(trip.Since, trip.Site), canCut);
        if (worker.Goal.Code is not (Act.MissedTimber or Act.EndedSearch)) return WinterTimber(p, worker);
        Record(worker, Act.AbandonedRebuild, $"No pole for the ruin at {BoatPoint(trip.Site)}.", null, trip.Site);
        return worker with { Rebuild = null };
    }

    private Person ContinueRebuild(Person p, RebuildTrip trip)
    {
        Person Stop(string why) => SetGoal(p with { Rebuild = null }, Act.AbandonedRebuild,
            $"I gave up rebuilding at {BoatPoint(trip.Site)}. {why}", campSite: trip.Site);

        if (p.At != trip.Site)
        {
            if (p.Fatigue >= Tired) return RestOnRebuildTrip(p, trip);
            if (p.TimberFrom is not { } tree) return FindRebuildTimber(p, trip, CanCut(p, p.At));
            if (Valley.Route(terrain, p, trip.Site, 0, Wraps) is not { } walk) return Stop("I can't find a way back.");
            var carrier = p with { At = walk.Step };
            if (walk.Step != trip.Site)
                return KeepsGoal(p, Act.HaulingTimber) ? carrier : SetGoal(carrier, Act.HaulingTimber,
                    $"Carrying one pole from {BoatPoint(tree)} back to the ruin at {BoatPoint(trip.Site)}.",
                    campSite: trip.Site);
            return SetGoal(carrier, Act.ReturnedToRuin,
                $"I carried one pole from {BoatPoint(tree)} back to {BoatPoint(trip.Site)}. " +
                "I'll check the ground again before clearing it.", campSite: trip.Site);
        }

        if (FindCamp(p.At)?.Debris?.Tick != trip.FallenAt) return Stop("The fallen frame I saw is gone.");
        if (IsFarmland(p.At)) return Stop("The ground is under cultivation.");
        return ReclaimSite(p)?.Invoke().Person ?? Stop(p.TimberFrom == null ? "I came back without a pole." :
            "I need unclaimed ground, fresh water and food in reach before I can clear this bed.");
    }

    private static void ValidateReclamationExpeditions(Snapshot state)
    {
        foreach (var p in state.People)
        {
            if (p.Rebuild is not { } trip) continue;
            if (!state.Level.HasReclamationExpeditions || p.Dead || p.Lesson == null || p.Base != null ||
                trip.FallenAt < 1 || trip.FallenAt > trip.Since || state.Tick - trip.Since is < 0 or >= RememberCampHours ||
                !Frontier.Contains(trip.Site, true) || p.Trail?.Contains(trip.Site) != true ||
                p.Sites?.Any(s => s.Site == trip.Site && s.Tick >= trip.Since && s.Tick <= state.Tick) != true ||
                p.Goal.Code == Act.ReturnedToRuin && p.At != trip.Site ||
                p.Goal.Code is Act.Fell or Act.HaulingTimber or Act.ReturnedToRuin && p.TimberFrom == null ||
                p.TimberFrom is { } tree && state.Fellings?.Any(f => f.PersonId == p.Id && f.Site == tree &&
                    f.Tick > trip.Since && f.Tick <= state.Tick) != true)
                throw new InvalidDataException($"Invalid rebuilding trip for {p.Name} at hour {state.Tick}.");
        }
    }
}
