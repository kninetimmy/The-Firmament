namespace Firmament.Core;

// The tree where someone packs can be several steps from their bed.
public record Exploration(Cell Home, int TrailAtDeparture, int? TurnedAt = null);

public sealed partial class World
{
    // A lesson can teach navigation without giving the pupil a reason to go.
    private bool WantsToExplore(Person p) =>
        p.Pressure == null && (p.Pursuit!.Aim == Ambition.Explore || p.Pursuit.Curiosity != null) &&
        ChildOf(p.Id, tick) == null && !FamilyDay(p, tick) &&
        (p.Base != null ? p.At == p.Base.Site && UnderCover(p) :
            p.At == Residence(p) || p.Goal.Code == Act.Ate && Frontier.InVale(p.At));

    private (Person Person, int? Claim) ExploreOnFoot(Person p, Trek trek, Exploration trip, bool fresh)
    {
        // A meal on the outward leg can give someone with an open bed a
        // reason to stay. The usual checks still require food, water and cover.
        if (trip.TurnedAt == null && p.Goal.Code == Act.Ate && p.At.Distance(trip.Home, Wraps) >= 24 &&
            SettleAfterMeal(p) is { } settle) return settle();

        if (p.Hunger == 100)
        {
            Record(p, Act.StoppedExploring, "I'm too hungry to keep walking.", null);
            return ChooseFoodSource(p with { Trek = null }).Execute();
        }
        if (fresh && p.Fatigue >= Tired) return (RestOnTrail(p), null);

        // Compete for a real meal, even on the way back. Seeing two portions
        // before everybody picks does not guarantee a meal or a new bed.
        if (trek.Food == null && p.Hunger >= Hungry / 2 && FruitInReach(p) is { Portions: >= 2 } fruit)
            return (p, fruit.PatchId);

        var home = Valley.Route(terrain, p, trip.Home, 0, Wraps)
            ?? throw new InvalidOperationException($"No trail back to {p.Name}'s bed.");
        if (trip.TurnedAt != null)
        {
            if (home.Distance <= 1)
            {
                int added = (p.Trail?.Length ?? 0) - trip.TrailAtDeparture;
                return (SetGoal(p with { At = trip.Home, Trek = null }, Act.ReturnedFromExploring,
                    $"Back at ({trip.Home.X}, {trip.Home.Y}). Since hour {trek.Since} I've added {Steps(added)} to my trail.",
                    campSite: trek.FromCamp ? trip.Home : null), null);
            }
            return (SetGoal(p with { At = home.Step }, Act.RetracedTrail,
                $"Following my trail to ({trip.Home.X}, {trip.Home.Y})."), null);
        }

        string why;
        if (trek.LastWater != null && trek.WaterFrom == null && p.Thirst >= Thirsty - 8) why = "My waterskin is empty.";
        else if (trek.Food == null && (p.Hunger >= Hungry || p.Hunger + home.Distance >= 80))
            why = "I need enough strength to walk back for food.";
        else if (p.Fatigue >= 2 * Tired) why = "I'm too tired to push on.";
        else if (p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane) why = "The weather has turned.";
        else if (tick - trek.Since >= 3 * 24) why = "I've spent three days exploring.";
        else if (TrekStep(p.At, trek) is { } step)
        {
            var moving = p with { At = step, Trek = trek with { Previous = p.At } };
            return (SetGoal(moving, Act.Exploring, "I want to see where the water leads beyond familiar ground."), null);
        }
        else why = "I can't walk any farther this way.";

        var returning = trek with { Exploration = trip with { TurnedAt = tick } };
        return (SetGoal(p with { Trek = returning }, Act.TurnedHome,
            $"{why} From ({p.At.X}, {p.At.Y}) I know a walk of {Steps(home.Distance)} back to my bed."), null);
    }
}
