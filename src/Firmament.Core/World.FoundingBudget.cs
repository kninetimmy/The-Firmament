namespace Firmament.Core;

public sealed partial class World
{
    // Leave, try for a meal, and allow an interruption such as drinking.
    private const int FoundingMealMargin = 3;

    private int FoundingChildHunger(Person child, int hours = 1)
    {
        int age = tick - 1 - child.BornAt!.Value;
        return child.Hunger + (age + hours) / 3 - age / 3;
    }

    private bool FoundingMealDue(Person adult, Provision food, int hours = 1) =>
        tick < food.SpoilsAt && (adult.Hunger + hours >= Hungry || (long)tick + hours >= food.SpoilsAt ||
            ChildOf(adult.Id, tick + 1) is { } child && FoundingChildHunger(child, hours) >= Hungry);

    private int FoundingLandingMeals(IReadOnlyList<int> adults) => Math.Max(2, adults.Count(id =>
        people[id].Hunger + 1 >= Hungry ||
        ChildOf(id, tick) is { } child && FoundingChildHunger(child) >= Hungry));

    private Person EatFoundingRation(Person p, Trek trek, Provision ration)
    {
        var child = ChildOf(p.Id, tick + 1);
        bool share = child != null && CanSpareThird(p) && FoundingChildHunger(child) >= ShareSize;
        string reserved = share ? $" Set aside a third for {child!.Name}." : "";
        return SetGoal(p with { Hunger = AfterMeal(p, share), Trek = trek with { Food = null } },
            share ? Act.SavedShare : Act.AteRation, $"Ate the granary ration packed at hour {ration.PackedAt}.{reserved}",
            ration.PatchId, ration.Crop?.Site, ration.Crop);
    }

    private bool FoundingCanLast(Person adult, Provision? food, int hours)
    {
        var child = ChildOf(adult.Id, tick + 1);
        int hunger = adult.Hunger + hours;
        int dependent = child == null ? 0 : FoundingChildHunger(child, hours);
        if (food != null && food.SpoilsAt > tick)
        {
            int eat = Math.Max(1, Hungry - adult.Hunger);
            if (child != null)
            {
                int childAge = tick - 1 - child.BornAt!.Value;
                eat = Math.Min(eat, Math.Max(1, (Hungry - child.Hunger) * 3 - childAge % 3));
            }
            // A ration can be eaten once, no later than the last sound hour.
            eat = (int)Math.Min(eat, food.SpoilsAt - tick);
            if (eat <= hours)
            {
                int atMeal = adult.Hunger + eat;
                bool share = child != null && eat < hours && atMeal < Hungry + MealSize - ShareSize &&
                    FoundingChildHunger(child, eat) >= ShareSize;
                hunger -= Math.Min(atMeal, MealSize - (share ? ShareSize : 0));
                if (share) dependent -= ShareSize;
            }
        }
        return hunger < 100 && dependent < 100;
    }

    // Price the charted ground, not a prediction of weather or distant stock.
    // Use the marked river and the guide's remembered wells, not live remote wells.
    private int? FoundingCourseHours(Person guide, Cell site, LandReport report, int step,
        int drinks, int thirst, int fatigue, int pace, bool pullingCart)
    {
        for (int hours = 1; hours < 100 + MealSize; hours++)
        {
            thirst += HourlyThirst(frontier!.Terrain(site));
            fatigue += pace;
            bool fresh = frontier.Shore(site) is { } water && Frontier.Fresh(water.Code) || RemembersWell(guide, site);
            if (fresh && (thirst >= 16 || drinks < 3))
            {
                thirst = 0;
                drinks = 3;
                continue;
            }
            if (thirst >= Thirsty - 4 && drinks > 0)
            {
                thirst = 0;
                drinks--;
                continue;
            }
            if (thirst >= 85) return null;
            if (step == report.Course.Count) return hours;
            if (fatigue >= Tired)
            {
                fatigue -= 13;
                continue;
            }
            var next = report.Course[step++];
            if (site.Distance(next, Wraps) != 1 || !guide.AllowsBridgeStep(site, next) ||
                Frontier.Water(frontier.Terrain(next)) && (step == report.Course.Count ||
                    Frontier.Water(frontier.Terrain(report.Course[step])))) return null;
            site = next;
            if (pullingCart) fatigue++;
        }
        return null;
    }

    private bool FoundingMealDeadline(Person guide, LandReport report, IReadOnlyList<int> adults,
        int thirst, int fatigue, int hunger, int childHunger, bool storm)
    {
        if (Math.Max(hunger, childHunger) < Hungry + ShareSize) return false;
        var march = guide.Trek!.March!;
        if (march.Step < report.Course.Count &&
            FoundingCourseHours(guide, guide.At, report, march.Step, march.Drinks, thirst, fatigue,
                adults.Max(id => FatigueCost(people[id])), march.Cart is { Horse: false }) is int hours)
        {
            if (storm) hours++;
            if (adults.Any(id => people[id].Trek!.Food is { } ration && FoundingMealDue(people[id], ration, hours)))
                hours += 2;
            // An old report can justify a course, not spending the last walking
            // hours on it. A patch actually in sight can justify the last steps.
            int portions = 0;
            foreach (int id in VisiblePatches(guide.At, stackalloc int[5]))
                if (patches[id].Site.Distance(report.Course[^1], Wraps) <= 1)
                    portions = Math.Max(portions, patches[id].Portions);
            if (portions >= FoundingLandingMeals(adults) &&
                adults.All(id => FoundingCanLast(people[id], people[id].Trek!.Food, hours)))
                return false;
            if (adults.Any(id => !FoundingCanLast(people[id], people[id].Trek!.Food,
                hours + FoundingMealMargin))) return true;
            if ((long)tick + hours - report.SeenAt < RevisitHours) return false;
        }

        foreach (int id in adults)
        {
            var p = people[id];
            if (p.Hunger + 1 < Hungry + ShareSize &&
                ChildOf(id, tick) is not { Hunger: >= Hungry + ShareSize - 1 }) continue;
            // After disbanding it is the traveller's own trail and memories,
            // not the scout's map or a distant inventory, that can get them fed.
            int? walk = FoodRoutes(p)
                .Where(route => route.Sight.Portions > 0 && (long)tick - route.Sight.Tick + route.Walk.Distance < RevisitHours)
                .Min(route => (int?)route.Walk.Distance);
            int leave = walk is int distance ? distance + p.Detour + FoundingMealMargin : RevisitHours;
            if (walk > 0 && p.Thirst + leave * HourlyThirst(frontier!.Terrain(p.At)) >= Thirsty)
                leave += WaterRoute(p) is { } water ? 2 * water.Distance : FoundingMealMargin;
            if (!FoundingCanLast(p, p.Trek!.Food, leave)) return true;
        }
        return false;
    }
}
