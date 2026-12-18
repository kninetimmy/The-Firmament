using System.Text.Json.Serialization;

namespace Firmament.Core;

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? NoPlotAt { get; init; }
}

public sealed partial class World
{
    private Decision? PlanFamilyDay(Person p, int thirstCost)
    {
        if (p.Fatigue >= Tired || p.TimberFrom != null || p.NoPlotAt / 24 == tick / 24 ||
            p.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof ||
            !FamilyDay(p, tick) || ChildOf(p.Id, tick) != null) return null;

        // A claim still competes with every other harvest. A drink, a meal
        // and the final walk each take time before a free hour under the roof.
        if (!FamilyNeedsMet(p))
        {
            if (p.Thirst >= FamilyThirst && Valley.ToWater(terrain, p, frontier) is { } water)
                return () =>
                {
                    if (p.Goal.Code != Act.SeekWater)
                        Record(p, Act.PrepareForFamily,
                            $"Thirst is {p.Thirst}. I'll get water before going home for family day.", null);
                    return (SeekWater(p, thirstCost, water), null);
                };
            if (p.Hunger >= FamilyHunger && p.At == Residence(p) && p.Provision is { StoredAt: not null } meal)
                return () =>
                {
                    Record(p, Act.PrepareForFamily, $"Hunger is {p.Hunger}. I'll use my stored meal before family day ends.", meal.PatchId);
                    return (RetrieveFood(p, meal), null);
                };
            if (p.Hunger >= FamilyHunger && FruitInReach(p) is { } fruit)
                return () =>
                {
                    Record(p, Act.PrepareForFamily,
                        $"Hunger is {p.Hunger}. I'll try for a portion at {patches[fruit.PatchId].Name} before family day ends.",
                        fruit.PatchId);
                    return (p, fruit.PatchId);
                };
            return null;
        }

        var home = p.Base?.Site ?? Residence(p);
        if (p.At == home)
        {
            if (!UnderCover(p)) return null;
            return () => (SetGoal(p, Act.FamilyHour,
                $"It's family day. I'll set aside this hour under the roof at ({home.X}, {home.Y}).",
                campSite: p.Base?.Site), null);
        }

        // A distant roof could have fallen. Check it only on arrival.
        if (Valley.Route(terrain, p, home, 0, Wraps) is not { } route ||
            route.Distance >= 24 - tick % 24 || route.Distance + p.Fatigue >= Tired) return null;
        return () => (SetGoal(p with { At = route.Step }, Act.ReturnForFamily,
            $"It's family day. I'll walk {Steps(route.Distance)} back to ({home.X}, {home.Y}) to check the roof.",
            campSite: p.Base?.Site), null);
    }
}
