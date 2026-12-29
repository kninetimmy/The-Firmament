namespace Firmament.Core;

// Needs have already risen for this hour. Walking first pays for each cell
// entered, including the drinking stop. Trying for fruit adds one hour here.
public sealed record MealChoice(int Hunger, int Thirst, int Portions, int WaterSteps, int ReturnSteps,
    int WalkCost, int StopCost)
{
    public int ThirstDirect => Math.Min(100, Thirst + WalkCost);
    public int ThirstAfterStop => Math.Min(100, Thirst + WalkCost + StopCost);
    public bool HungerBlocksWalk => Hunger + WaterSteps + ReturnSteps >= 100;
    public bool FoodFirst => HungerBlocksWalk || ReturnSteps > 0 && ThirstAfterStop < 100;
}

public sealed partial class World
{
    // Once a known walk is available, a straight-line lower bound can rule
    // out distant sightings without walking the entire continental trail again.
    private IEnumerable<(Sighting Sight, Patch Patch, (Cell Step, int Distance) Walk)> FoodRoutes(Person p)
    {
        int range = int.MaxValue;
        bool scouting = p.Goal.Code is Act.Scouting or Act.FollowingLead;
        int LowerBound(Sighting m) => p.At.Distance(patches[m.PatchId].Site, Wraps) - 1;
        var eligible = p.Memory.Where(m => m.Portions > 0 || tick - m.Tick >= RevisitHours);
        if (p.Memory.Length > 8) eligible = eligible.OrderBy(LowerBound);
        foreach (var sight in eligible)
        {
            if (!scouting && LowerBound(sight) > range)
            {
                if (p.Memory.Length > 8) yield break;
                continue;
            }
            var patch = patches[sight.PatchId];
            if (Valley.Route(terrain, p, patch.Site, 1, Wraps) is not { } walk) continue;
            if (sight.Portions > 0) scouting = false;
            range = Math.Min(range, walk.Distance + p.Detour);
            yield return (sight, patch, walk);
        }
    }

    private Sighting? FruitInReach(Person p) =>
        p.Memory.Where(m => m.Tick == tick && m.Portions > 0)
            .OrderByDescending(m => m.Portions).ThenBy(m => m.PatchId).FirstOrDefault();

    private Decision ChooseFoodOrWater(Person p, Sighting fruit, int thirstCost)
    {
        var patch = patches[fruit.PatchId];
        var course = new List<Cell>();
        var bank = WaterRoute(p, course)
            ?? throw new InvalidOperationException($"No familiar riverbank for {p.Name}.");
        var atWater = course.Count == 0 ? p : p with { At = course[^1] };
        var back = Valley.Route(terrain, atWater, patch.Site, 1, Wraps)
            ?? throw new InvalidOperationException($"No familiar route back to {patch.Name} for {p.Name}.");

        // Estimate in today's heat, using only familiar ground. A later change
        // of season or a competing claim can invalidate the plan.
        int walkCost = course.Sum(site => HourlyThirst(frontier!.Terrain(site)));
        var choice = new MealChoice(p.Hunger, p.Thirst, fruit.Portions, bank.Distance, back.Distance,
            walkCost, thirstCost);
        bool foodFirst = choice.FoodFirst;
        return () =>
        {
            events.Add(new Incident(tick, p.Id, Act.FoodOrWater, foodFirst ? "Food first" : "Water first", patch.Id)
            {
                MealChoice = choice
            });
            // Choosing the fruit only enters the ordinary harvest queue.
            return foodFirst ? (p, patch.Id) : (SeekWater(p, thirstCost, bank), null);
        };
    }
}
