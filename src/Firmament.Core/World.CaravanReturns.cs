namespace Firmament.Core;

public sealed partial class World
{
    private static void ValidateCaravanReturns(Snapshot saved)
    {
        foreach (var p in saved.PersonRows)
        {
            if (p?.Trek is not { Caravan: { ReturningForWater: true } trip } trek) continue;
            InvalidDataException Error() => new($"Invalid caravan return for {p.Name} at hour {saved.Tick}.");
            int capacity = p.Mount?.LearnedAt != null ? 5 : 3;
            if (!saved.Level.HasCaravanReturns || p.Dead || trek.Since < 0 || trek.Since >= saved.Tick ||
                trek.LeaderId != p.Id || trek.PartnerId != null || trek.Food != null || trek.March != null || trek.Exploration != null ||
                trek.BringingFood || trip.SeekingBed || trip.Orchard != null ||
                trip.Trade is { } trade && (!trade.Returning || p.Road?.Course == null ||
                    (uint)trade.Index >= (uint)p.Road.Course.Count) ||
                trip.Drinks < 0 || trip.Drinks > capacity || trip.Stores.IsDefault || trip.Stores.Length > capacity ||
                trip.Course is not { Count: > 0 } || trip.Course[0] != trek.From ||
                trip.Trade == null && trip.Course[^1] != p.At)
                throw Error();
            int last = trek.Since - 1;
            foreach (var food in trip.Stores)
            {
                if (food == null || (uint)food.PatchId >= (uint)saved.Patches.Length ||
                    food.PackedAt <= last || food.DriedAt is not int dried || dried <= food.PackedAt ||
                    dried > saved.Tick || food.StoredAt != null || food.SpoilsAt <= saved.Tick)
                    throw Error();
                last = dried;
            }
        }
    }

    private Person? CaravanTurn(Person p, Trek trek, Caravan trip)
    {
        if (trip.Trade is { Returning: true } && p.At == trek.From) return null;
        var course = new List<Cell>();
        if (WaterRoute(p, course) is not { Distance: > 0 } bank) return null;

        // A remembered hole has its own deadline. Count packed meals only
        // if they will still be edible when hunger calls for them.
        int returnHours = bank.Distance + 1;
        if (!p.WaterHoles.IsDefault && p.WaterHoles.Any(h => h.Site == course[^1] && h.Until <= (long)tick + returnHours))
            return null;
        int foodBudget = 100 - p.Hunger;
        long nextMeal = (long)tick + Math.Max(1, Hungry - p.Hunger);
        foreach (var food in trip.Stores)
        {
            if (nextMeal >= food.SpoilsAt) continue;
            foodBudget += Hungry;
            nextMeal += Hungry;
        }
        if (returnHours >= foodBudget) return null;

        // As for a food stop, estimate in today's heat on known ground. Budget the
        // hottest step for the detour, the turn and stops to drink, eat or feed.
        int cost = course.Sum(site => HourlyThirst(frontier!.Terrain(site)));
        int budget = 100 - p.Thirst + (Thirsty - 4) * trip.Drinks;
        int hours = returnHours + 2 + trip.Drinks;
        int meals = ChildOf(p.Id, tick) == null
            ? Math.Min(trip.Stores.Length, (p.Hunger + hours + trip.Stores.Length) / Hungry)
            : trip.Stores.Length * 2;
        int extra = HourlyThirst(frontier!.Terrain(p.At)) + HourlyThirst('d') * (2 + trip.Drinks + meals);
        if (cost + extra < budget && hours < foodBudget) return null;
        return TurnCaravan(p, trek, trip, $"Fresh water is {Steps(bank.Distance)} back along my trail.");
    }

    private Person TurnCaravan(Person p, Trek trek, Caravan trip, string why)
    {
        // A merchant's outbound steps are on the map, not in the scout's course.
        var back = trip with
        {
            ReturningForWater = true,
            Trade = trip.Trade is { } trade ? trade with { Returning = true } : null,
            SeekingBed = false,
            Orchard = null
        };
        return SetGoal(p with { Trek = trek with { Caravan = back } }, Act.AbandonedRoad,
            $"I left {BoatPoint(trek.From)} at hour {trek.Since}. {why} I'll turn for water with {Portions(trip.Stores.Length)}.");
    }

    private Person ReturnToWater(Person p, Trek trek, Caravan trip)
    {
        int cost = HourlyThirst(frontier!.Terrain(p.At));
        var water = WaterRoute(p);
        if (water is not { Distance: <= MaxWaterWalk } && CanTryEmergencyWell(p, water, cost)) return DigWell(p);
        if (water == null && trip.Stores.IsEmpty)
            return SeekWater(p with { Trek = null }, cost);
        var moving = SeekWater(p, cost, water);
        if (moving.At == p.At || trip.Trade != null) return moving;
        var road = trip with { Course = trip.Course.Add(moving.At) };
        return moving with { Trek = trek with { Caravan = road } };
    }

    private Person DrinkAfterReturn(Person p, Trek trek, Caravan trip)
    {
        // Once safe, an empty caravan ends. A provisioned scout keeps the
        // walked course and original deadline but not the failed heading.
        var onward = trip.Stores.IsEmpty ? null : trek with
        {
            Heading = (trek.Heading + 2) % 4,
            Caravan = trip with { ReturningForWater = false }
        };
        return SetGoal(p with { Trek = onward, Thirst = 0 }, Act.Drank,
            $"Back at drinking water at {BoatPoint(p.At)}. I have {Portions(trip.Stores.Length)} left.");
    }
}
