namespace Firmament.Core;

// Fruit picked from a row is already as old as the ripe crop.
// A roof buys a second day except in summer heat.
public partial record Provision(int PatchId, int PackedAt, int? StoredAt = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? DriedAt { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CropSource? Crop { get; init; }

    internal int FreshFrom => FarmCrop?.RipeAt ?? Crop?.RipeAt ?? PackedAt;
    internal const int FreshHours = 24;
    internal const int DriedHours = 14 * 24;

    public long SpoilsAt => (long)FreshFrom +
        (DriedAt != null ? DriedHours :
            Cooling != null || StoredAt != null && Frontier.SeasonAt(RuleSet.FoodStorage, PackedAt) != Season.Summer
                ? 48 : FreshHours);
}

public sealed partial class World
{
    private bool CanPack(Person p) =>
        p.Goal is { Code: Act.Ate, PatchId: int id } && p.Goal.Since == tick - 1 &&
        p.Provision == null && p.TimberFrom == null && p.Base == null && Adult(p, tick) &&
        (Frontier.InVale(p.At) || p.At == Residence(p)) && shelters![p.PlotId].Covered &&
        p.Memory.Any(s => s.PatchId == id && s.Tick == tick && s.Portions > 1);

    private static string Packing(Patch patch) =>
        $"Spent an hour gathering one extra portion at {patch.Name}. I'll carry it home to my roof.";

    // All meal claims resolve first. In decision order, take only what still
    // leaves fruit for the next visitor. A failed attempt costs the hour too.
    private void PackSurplus(Person p, int id)
    {
        var patch = patches[id];
        if (rules.HasLivestock && p.Goal.Code == Act.LedPackGoat && p.Goal.Since == tick)
            patch = LoadPackGoat(p, patch);
        if (patch.Portions <= 1)
        {
            if (p.Trek?.BringingFood == true) p = p with { Trek = null };
            people[p.Id] = SetGoal(Remember(p, patch), Act.NoSurplus,
                $"After the other claims, only {Portions(patch.Portions)} remained at {patch.Name}. I took nothing.", id);
            return;
        }
        patches[id] = patch with { Portions = patch.Portions - 1 };
        var updated = Remember(p, patches[id]);
        if (p.Trek is { BringingFood: true } walk)
        {
            people[p.Id] = SetGoal(updated with { Trek = walk with { Food = new(id, tick) } }, Act.PackedForHome,
                $"Packed one portion at {patch.Name} for {BoatPoint(walk.From)}. Left {Portions(patch.Portions - 1)}.", id, walk.From);
            return;
        }
        if (p.Trek is { Caravan: not null } caravan)
        {
            people[p.Id] = SetGoal(updated with { Trek = caravan with { Food = new(id, tick) } },
                Act.PackedCaravan, $"Picked a portion at {patch.Name} for the road. Left {Portions(patch.Portions - 1)}.", id);
            return;
        }
        if (p.Voyage != null)
        {
            people[p.Id] = PackBoat(updated, patch);
            return;
        }
        if (p.Expedition is { } expedition)
        {
            people[p.Id] = PackForTrail(updated, expedition, patch);
            return;
        }
        if (p.Base is { } camp)
        {
            people[p.Id] = StockCamp(updated, camp, id);
            return;
        }
        var loaded = updated with { Provision = new(id, tick) };
        people[p.Id] = SetGoal(loaded, Act.Packed, Packing(patch), id);
    }

    private string Storing(Provision food) =>
        $"Put one portion from {patches[food.PatchId].Name} under my roof. Picked at hour {food.PackedAt}. " +
        $"It will spoil at hour {food.SpoilsAt}.";

    private Person BringFood(Person p, Provision load)
    {
        if (p.At != Residence(p))
        {
            if (Valley.Route(terrain, p, Residence(p), 0, Wraps) is not { } route)
                return EatCarriedMeal(p with { Provision = null }, load, "I don't know a way home.");
            return SetGoal(p with { At = route.Step }, Act.CarryingFood,
                $"Taking one portion from {patches[load.PatchId].Name} home before it spoils at hour {load.SpoilsAt}.",
                load.PatchId);
        }

        var stored = load with { StoredAt = tick };
        return SetGoal(p with { Provision = stored }, Act.Stored, Storing(stored), stored.PatchId);
    }

    private string StoredMeal(Provision food, bool share) =>
        $"Ate {(share ? "two thirds of " : "")}the portion from {patches[food.PatchId].Name} " +
        $"stored under my roof at hour {food.StoredAt}.";

    private Choice? StoredMealDecision(Person p, Provision food)
    {
        if (p.At == Residence(p)) return new(() => (RetrieveFood(p, food), null), true);
        if (p.Hunger == 100 || Valley.Route(terrain, p, Residence(p), 0, Wraps) is not { } route) return null;
        return new(() => (SetGoal(p with { At = route.Step }, Act.ReturningForFood,
            $"I left one portion at home at hour {food.StoredAt}. Heading back for it.", food.PatchId), null), true);
    }

    private Person RetrieveFood(Person p, Provision food)
    {
        var (hunger, share, reserved) = DivideStoredMeal(p);
        return SetGoal(p with { Provision = null, Hunger = hunger }, share ? Act.StoredShare : Act.AteStored,
            $"{StoredMeal(food, share)}{reserved} Hunger fell from {p.Hunger} to {hunger}.", food.PatchId);
    }

    private (int Hunger, bool Share, string Reserved) DivideStoredMeal(Person p)
    {
        var child = ChildOf(p.Id, tick + 1);
        bool share = CanSpareThird(p) && child is { Hunger: >= ShareSize };
        return (AfterMeal(p, share), share, share ? $" Set aside a third for {child!.Name}." : "");
    }

    private string Spoilage(Provision food, bool covered)
    {
        if (!covered && food.StoredAt == null)
            return $"Back home without a roof. Lost the portion from {patches[food.PatchId].Name} packed at hour {food.PackedAt}.";
        string where = food.StoredAt is int hour ? $"stored at hour {hour}" : $"packed at hour {food.PackedAt}";
        string why = !covered ? "The roof gave way." : food.SpoilsAt - food.PackedAt == 48
            ? "Two days since picking." : food.StoredAt != null ? "A day in summer heat." : "A day on the road.";
        return $"{why} The portion from {patches[food.PatchId].Name} {where} spoiled uneaten.";
    }

    private void SpoilFood()
    {
        foreach (var p in people)
        {
            if (p.Provision is not { } food) continue;
            bool covered = shelters![p.PlotId].Covered;
            if (tick < food.SpoilsAt && (covered || food.StoredAt == null && p.At != Residence(p))) continue;
            Record(p, Act.Spoiled, Spoilage(food, covered), food.PatchId);
            people[p.Id] = p with { Provision = null };
        }
    }

    // Rebuild the single portion from its source, not from the checkpoint's
    // claimed stock. A meal or loss closes that chain exactly once.
    private void RestoreFood(Incident e, Goal previous, ref Provision? food)
    {
        int id = e.PersonId;
        var p = people[id];
        InvalidDataException Error() => new($"Invalid food storage for {p.Name} at hour {e.Tick}.");
        if (!rules.HasFoodStorage || !Adult(p, e.Tick) || e.PatchId is not int patch ||
            e.CampSite != null || e.Tree != null || e.MealPartnerId != null ||
            !p.Memory.Any(s => s.PatchId == patch)) throw Error();

        bool covered = shelters![id].Covered;
        if (e.Code == Act.Packed)
        {
            if (food != null || !covered || previous.Code != Act.Ate || previous.PatchId != patch ||
                previous.Since != e.Tick - 1 || e.Detail != Packing(patches[patch])) throw Error();
            food = new(patch, e.Tick);
            return;
        }
        if (food == null || food.PatchId != patch || e.Tick <= (food.StoredAt ?? food.PackedAt)) throw Error();
        if (e.Code == Act.Spoiled)
        {
            if (e.Tick > food.SpoilsAt || covered && e.Tick < food.SpoilsAt ||
                e.Detail != Spoilage(food, covered)) throw Error();
            food = null;
            return;
        }
        if (!covered || e.Tick >= food.SpoilsAt) throw Error();
        if (e.Code == Act.Stored)
        {
            if (food.StoredAt != null) throw Error();
            food = food with { StoredAt = e.Tick };
            if (e.Detail != Storing(food)) throw Error();
            return;
        }
        if (food.StoredAt == null || !e.Detail.StartsWith(StoredMeal(food, e.Code == Act.StoredShare), StringComparison.Ordinal))
            throw Error();
        food = null;
    }
}
