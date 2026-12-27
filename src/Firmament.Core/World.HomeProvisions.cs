namespace Firmament.Core;

public sealed partial class World
{
    // A meal elsewhere can reveal enough fruit for a return trip. The traveller
    // knows the walk and the last sight of the roof, not today's shelf contents.
    private Decision? PackForHome(Person p, List<(int Id, int Patch)> packers)
    {
        if (p.Goal is not { Code: Act.Ate or Act.TrailMeal, PatchId: int id } || p.Goal.Since != tick - 1 ||
            p.Base is not { } home || p.At == home.Site || p.Provision != null || p.TimberFrom != null ||
            p.Voyage != null || p.Trip is { EndedAt: null } ||
            p.Trek is { Caravan: not null } or { Exploration: not null } or { Food: not null } || p.Expedition?.Food != null ||
            !Adult(p, tick) || p.Thirst >= Thirsty || p.Hunger >= Hungry || p.Fatigue >= Tired ||
            KnownFruit(p, id) is not { Portions: > 1 } fruit || fruit.Tick != tick ||
            PriorSighting(p, home.Site) is not { Ruins: false } sight || !sight.Roofed && home.RepairBy == null)
            return null;

        // Budget the hottest step on the route. One portion must survive the entire walk.
        var meal = new Provision(id, tick);
        if (Valley.Route(terrain, p, home.Site, 0, Wraps) is not { } walk || tick + (long)walk.Distance >= meal.SpoilsAt ||
            p.Hunger + walk.Distance >= Hungry || p.Thirst + HourlyThirst('d') * walk.Distance >= 100 ||
            ChildOf(p.Id, tick) is { } child && child.Hunger + walk.Distance >= Hungry ||
            home.RepairBy <= tick + walk.Distance ||
            WaterRoute(p with { At = home.Site }) is not { Distance: <= MaxWaterWalk })
            return null;

        return () =>
        {
            packers.Add((p.Id, id));
            var trip = new Trek(tick, home.Site, p.Id, null, null, 0) { BringingFood = true };
            string roof = sight.Roofed ? $"I saw our roof at hour {sight.Tick}" : $"We have until hour {home.RepairBy} to repair";
            return (SetGoal(p with { Trek = trip, Expedition = null }, Act.SoughtProvisions,
                $"{roof} and know water nearby. I'll try for a spare portion at {patches[id].Name} " +
                $"and walk {Steps(walk.Distance)} back to {BoatPoint(home.Site)} instead of moving.", id, home.Site), null);
        };
    }

    private Person CarryMeal(Person p, Trek trip)
    {
        var food = trip.Food!;
        if (tick >= food.SpoilsAt)
            return SetGoal(p with { Trek = null }, Act.LostRation,
                $"The portion from hour {food.PackedAt} spoiled on the walk home.", food.PatchId, trip.From);
        if (p.Base?.Site != trip.From || Valley.Route(terrain, p, trip.From, 0, Wraps) is not { } walk)
            return EatCarriedMeal(p, food, "I can no longer return to that bed.");
        return SetGoal(p with { At = walk.Step }, Act.CarryingFood,
            $"Taking the portion from {patches[food.PatchId].Name} to {BoatPoint(trip.From)}. " +
            $"It spoils at hour {food.SpoilsAt}.", food.PatchId);
    }

    // Resolve arrivals after local harvests and carts, in resident order.
    private void DeliverMeal(Person p, Provision food)
    {
        int index = CampIndex(p.At);
        var camp = camps[index];
        if (camp.IsRuin(tick) || camp.Shelter?.Covered != true || camp.Reserve?.Length >= ReserveCapacity)
        {
            people[p.Id] = EatCarriedMeal(p, food, "No covered shelf space when I got back.");
            return;
        }
        var stored = food with { StoredAt = tick };
        Deposit(index, new(p.Id, stored));
        people[p.Id] = SetGoal(p with { Trek = null }, Act.BroughtMeal,
            $"I brought one portion from {patches[food.PatchId].Name}, picked at hour {food.PackedAt}, " +
            $"to our shelf at {BoatPoint(p.At)}. It will keep until hour {stored.SpoilsAt}.", food.PatchId, p.At);
    }

    private Person EatCarriedMeal(Person p, Provision food, string reason) =>
        SetGoal(p with { Trek = null, Hunger = AfterMeal(p, false) }, Act.AteRation,
            $"{reason} I ate the portion from hour {food.PackedAt}.", food.PatchId);
}
