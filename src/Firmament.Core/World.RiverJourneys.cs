using System.Text.Json.Serialization;

namespace Firmament.Core;

public record RiverTrip(int Since, Provision Food, Cell[] Course, int? AteAt = null, int? EndedAt = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Guided { get; init; }

    // Removing fruit from cover never gives it a fresh shelf life.
    public long EatBy => Math.Min(Food.SpoilsAt, (long)Since + 24);

    internal RiverTrip Copy() => this with { Course = [.. Course] };

    internal bool Matches(RiverTrip? saved) => saved?.Course != null &&
        this == saved with { Course = Course } && Course.SequenceEqual(saved.Course);
}

public sealed partial class World
{
    private const string Departed = "Provisioned journey";
    private const string BankStep = "Followed river";
    private const string RoadMeal = "Ate provisions";
    private const string Waycamp = "Riverside stop";
    private const string TurnBack = "Turned back";
    private const string RiverFruit = "Found river fruit";
    private const int MaxCourse = 40;

    private static bool IsTravel(string kind) =>
        kind is Departed or Guided or RoadMeal or Waycamp or TurnBack or RiverFruit or CheckedRoute;

    public static bool IsRiverEvent(string kind) => IsTravel(kind) || kind is ToldRoute or HeardRoute;

    private string Departure(RiverTrip trip, RouteLesson? route) =>
        $"Took the portion from {patches[trip.Food.PatchId].Name} stored at hour {trip.Food.StoredAt}. " +
        (route == null ? "I'll follow fresh water to look for another food source." :
            $"I'll try {people[route.TeacherId].Name}'s route to {patches[route.PatchId].Name}.") +
        $" Eat before hour {trip.EatBy}.";

    private Decision? PlanDeparture(Person p)
    {
        var route = p.Trip == null ? p.Directions : null;
        if (p.At != Residence(p) || p.Base != null || p.TimberFrom != null || p.Goal.Action == "Resting" ||
            p.Provision is not { StoredAt: not null } food || food.SpoilsAt - tick < 12 ||
            (p.Detour == 0 && route == null) || !Adult(p, tick) || ChildOf(p.Id, tick) != null || p.Fatigue >= Tired / 2 ||
            p.Hunger is < 12 or >= 32 || p.Thirst >= 36 || tick - p.Trip?.EndedAt < 7 * 24) return null;

        var trip = new RiverTrip(tick, food, []) { Guided = route != null };
        return () => (SetGoal(p with { Provision = null, Trip = trip }, trip.Guided ? Guided : Departed,
            Departure(trip, route), food.PatchId), null);
    }

    private (Person Person, int? Claim) TravelRiver(Person p, RiverTrip trip, int thirstCost)
    {
        var bank = Valley.ToWater(terrain, p, frontier)
            ?? throw new InvalidOperationException($"No known water on {p.Name}'s river journey.");
        bool beside = bank.Distance == 0;
        var route = trip.Guided ? p.Directions : null;
        bool arrived = route != null && trip.Course.Length == route.Course.Length;
        if (trip.AteAt == null && (arrived || p.Hunger >= Hungry - 4 || tick + 1 >= trip.EatBy))
            return (EatProvisions(p, trip), null);
        if (arrived) return CheckDirections(p, trip, route!);
        if (beside && p.Thirst >= Thirsty / 2) return (SeekWater(p, thirstCost), null);
        if (trip.Course.Length == 0)
        {
            if (route != null && p.At != route.Course[0])
            {
                var walk = Valley.Route(terrain, p, route.Course[0], 0, Wraps)
                    ?? throw new InvalidOperationException($"No path to the reported bank for {p.Name}.");
                return (SetGoal(p with { At = walk.Step }, "Seeking the reported bank",
                    $"Heading to the start of {people[route.TeacherId].Name}'s route."), null);
            }
            if (!beside)
                return (SetGoal(p with { At = bank.Step }, "Seeking the river",
                    $"The nearest familiar bank is {Steps(bank.Distance)} away. I have food for the journey."), null);
            return (FollowBank(p, trip, p.At), null);
        }

        if (!Frontier.InVale(p.At) && beside)
        {
            // Take a temporary bed even without a tree. A permanent move still
            // requires winning a meal and finding fruit left after the claims.
            if (p.Fatigue >= Tired && p.Goal.Action != Waycamp)
                return (SetGoal(p with { Fatigue = Math.Max(0, p.Fatigue - 1 - 8) }, Waycamp,
                    StopDetail(p.At), campSite: p.At), null);
            if (route == null && trip.AteAt != null && p.Hunger >= Hungry / 3 &&
                p.Memory.FirstOrDefault(s => s.Tick == tick && s.Portions > 1 &&
                    !Frontier.InVale(patches[s.PatchId].Site)) is { } fruit)
            {
                var prospect = SetGoal(p with { Trip = trip with { EndedAt = tick } }, RiverFruit,
                    $"Found {patches[fruit.PatchId].Name} beside fresh water. I'll try for a meal here.", fruit.PatchId);
                return (prospect, fruit.PatchId);
            }
        }

        if (trip.AteAt != null && (p.Hunger >= Hungry - 8 || trip.Course.Length >= MaxCourse))
            return (EndJourney(p, trip, "I've eaten my provisions. I need a familiar source of food."), null);
        if (bank.Distance <= 2 && BankStepFrom(p, trip) is { } step)
            return (FollowBank(p, trip, step), null);
        if (trip.AteAt == null) return (EatProvisions(p, trip), null);
        return (EndJourney(p, trip, "I lost the bank. I'll retrace my steps."), null);
    }

    private Person EatProvisions(Person p, RiverTrip trip)
    {
        int hunger = AfterMeal(p, false);
        var fed = p with { Hunger = hunger, Trip = trip with { AteAt = tick } };
        return SetGoal(fed, RoadMeal,
            $"Ate the portion taken from home at hour {trip.Since}. Hunger fell from {p.Hunger} to {hunger}.",
            trip.Food.PatchId);
    }

    // Keep the river on one side. At a bend, feel around the corner one
    // neighbouring square at a time; never query the far shore or a fruit map.
    private Cell? BankStepFrom(Person p, RiverTrip trip)
    {
        if (trip.Guided && p.Directions is { } route)
            return trip.Course.Length < route.Course.Length ? route.Course[trip.Course.Length] : null;
        var adjacent = Valley.Neighbors(p.At, Wraps);
        int turn = (p.Home.X < 13) == (p.Home.Y < Valley.Height / 2) ? 1 : -1;
        int forward = trip.Course.Length == 1
            ? Array.FindIndex(adjacent, c => Frontier.Fresh(frontier!.Terrain(c))) - turn
            : Array.IndexOf(adjacent, trip.Course[^2]) + 2;
        for (int i = 1; i >= -1; i--)
        {
            var step = adjacent[(forward + i * turn + 4) % 4];
            if (!Frontier.Water(frontier!.Terrain(step)) && !trip.Course.Contains(step)) return step;
        }
        return null;
    }

    private static string BankDetail(RiverTrip trip, Cell step)
    {
        if (trip.Course.Length == 0) return $"Reached fresh water at ({step.X}, {step.Y}). I'll follow this bank.";
        var start = trip.Course[0];
        return $"Following the bank from ({start.X}, {start.Y}). Now at ({step.X}, {step.Y}).";
    }

    private Person FollowBank(Person p, RiverTrip trip, Cell step)
    {
        string why = BankDetail(trip, step);
        events.Add(new Incident(tick, p.Id, BankStep, why) { RiverStep = step });
        return p with
        {
            At = step,
            Trip = trip with { Course = [.. trip.Course, step] },
            Goal = new(BankStep, why, tick)
        };
    }

    private static string StopDetail(Cell at) =>
        $"Rested beside fresh water at ({at.X}, {at.Y}). Left a stone ring for another journey.";

    private Person EndJourney(Person p, RiverTrip trip, string why) =>
        SetGoal(p with { Trip = trip with { EndedAt = tick } }, TurnBack, why);

    private void RestoreRiver(Incident e, ref Provision? stored)
    {
        var p = people[e.PersonId];
        var trip = p.Trip;
        InvalidDataException Error() => new($"Invalid river journey for {p.Name} at hour {e.Tick}.");
        if (!rules.HasJourneys || !Adult(p, e.Tick) || e.Tree != null || e.MealPartnerId != null ||
            (e.RiverStep != null) != (e.Kind == BankStep) || (e.CampSite != null) != (e.Kind == Waycamp))
            throw Error();
        if (e.Kind is Departed or Guided)
        {
            if (stored is not { StoredAt: int when } || when >= e.Tick || stored.PatchId != e.PatchId ||
                stored.SpoilsAt - e.Tick < 12 || trip is { EndedAt: null }) throw Error();
            var route = trip == null ? p.Directions : null;
            trip = new(e.Tick, stored, []) { Guided = route != null };
            if ((e.Kind == Guided) != trip.Guided || e.Detail != Departure(trip, route)) throw Error();
            stored = null;
        }
        else
        {
            if (trip == null || trip.EndedAt != null || e.Tick <= trip.Since ||
                trip.AteAt == null && e.Tick >= trip.EatBy) throw Error();
            switch (e.Kind)
            {
                case BankStep:
                    var step = e.RiverStep!.Value;
                    if (trip.Guided && trip.Course.Length == 0 && p.Directions!.Course[0] != step ||
                        e.PatchId != null || e.Detail != BankDetail(trip, step) || !Frontier.Contains(step, Wraps) ||
                        !(Valley.Familiar(p.Home, step) || p.Trail?.Contains(step) == true) ||
                        (trip.Course.Length == 0 ? frontier!.Shore(step) is not { } water || !Frontier.Fresh(water.Code)
                            : BankStepFrom(p with { At = trip.Course[^1] }, trip) != step)) throw Error();
                    trip = trip with { Course = [.. trip.Course, step] };
                    break;
                case RoadMeal:
                    if (trip.AteAt != null || e.PatchId != trip.Food.PatchId ||
                        !e.Detail.StartsWith($"Ate the portion taken from home at hour {trip.Since}.", StringComparison.Ordinal))
                        throw Error();
                    trip = trip with { AteAt = e.Tick };
                    break;
                case Waycamp:
                    if (trip.Course.Length == 0 || e.CampSite != trip.Course[^1] || e.PatchId != null ||
                        e.Detail != StopDetail(trip.Course[^1]) ||
                        frontier!.Shore(trip.Course[^1]) is not { } shore || !Frontier.Fresh(shore.Code)) throw Error();
                    break;
                case TurnBack:
                case RiverFruit:
                case CheckedRoute:
                    if (trip.AteAt == null || trip.AteAt >= e.Tick || trip.Course.Length == 0) throw Error();
                    if (e.Kind == TurnBack && e.PatchId != null) throw Error();
                    if (e.Kind == RiverFruit && (trip.Guided || e.PatchId is not int id ||
                        patches[id].Site.Distance(trip.Course[^1], Wraps) > 1)) throw Error();
                    if (e.Kind == CheckedRoute && (!trip.Guided || p.Directions is not { } directions ||
                        e.PatchId != directions.PatchId || trip.Course.Length != directions.Course.Length)) throw Error();
                    trip = trip with { EndedAt = e.Tick };
                    break;
                default:
                    throw Error();
            }
        }
        people[p.Id] = p with { Trip = trip };
    }

    private void CheckJourneys(Snapshot saved)
    {
        foreach (var p in people)
        {
            var recorded = saved.People[p.Id].Trip;
            if (p.Trip == null ? recorded != null : !p.Trip.Matches(recorded) ||
                p.Trip.EndedAt == null && (p.Base != null || p.TimberFrom != null || p.Provision != null ||
                    !p.Dead && p.Trip.AteAt == null && saved.Tick >= p.Trip.EatBy ||
                    p.Trip.Course.Length > 0 && p.Trip.Course[^1] != p.At))
                throw new InvalidDataException($"Saved journey disagrees with {p.Name}'s trail.");
        }
    }
}
