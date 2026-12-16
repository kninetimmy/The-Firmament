namespace Firmament.Core;

// Age starts at harvest. A roof buys a second day except in summer heat.
public record Provision(int PatchId, int PackedAt, int? StoredAt = null)
{
    public long SpoilsAt => (long)PackedAt +
        (StoredAt != null && Frontier.SeasonAt(Frontier.FoodStorage, PackedAt) != Season.Summer ? 48 : 24);
}

public sealed partial class World
{
    private const string Packed = "Packed food";
    private const string Stored = "Stored food";
    private const string AteStored = "Ate stored food";
    private const string StoredShare = "Reserved a stored share";
    private const string Spoiled = "Food spoiled";

    private bool CanPack(Person p) =>
        p.Goal is { Action: "Ate", PatchId: int id } && p.Goal.Since == tick - 1 &&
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
        if (patch.Portions <= 1)
        {
            people[p.Id] = SetGoal(Remember(p, patch), "No surplus",
                $"After the other claims, only {Portions(patch.Portions)} remained at {patch.Name}. I took nothing.", id);
            return;
        }
        patches[id] = patch with { Portions = patch.Portions - 1 };
        var updated = Remember(p, patches[id]);
        if (p.Expedition is { } expedition)
        {
            people[p.Id] = PackForTrail(updated, expedition, patch);
            return;
        }
        if (p.Base is { } camp)
        {
            people[p.Id] = StockCamp(updated, camp);
            return;
        }
        var loaded = updated with { Provision = new(id, tick) };
        people[p.Id] = SetGoal(loaded, Packed, Packing(patch), id);
    }

    private Person WalkHomeForFood(Person p, Provision food, string action, string reason)
    {
        var route = Valley.Route(terrain, p, Residence(p), 0, Wraps)
            ?? throw new InvalidOperationException($"No food route home for {p.Name}.");
        return SetGoal(p with { At = route.Step }, action, reason, food.PatchId);
    }

    private string Storing(Provision food) =>
        $"Put one portion from {patches[food.PatchId].Name} under my roof. Picked at hour {food.PackedAt}. " +
        $"It will spoil at hour {food.SpoilsAt}.";

    private Person BringFood(Person p, Provision load)
    {
        if (p.At != Residence(p))
            return WalkHomeForFood(p, load, "Carrying food",
                $"Taking one portion from {patches[load.PatchId].Name} home before it spoils at hour {load.SpoilsAt}.");

        var stored = load with { StoredAt = tick };
        return SetGoal(p with { Provision = stored }, Stored, Storing(stored), stored.PatchId);
    }

    private string StoredMeal(Provision food, bool share) =>
        $"Ate {(share ? "two thirds of " : "")}the portion from {patches[food.PatchId].Name} " +
        $"stored under my roof at hour {food.StoredAt}.";

    private Person RetrieveFood(Person p, Provision food)
    {
        if (p.At != Residence(p))
            return WalkHomeForFood(p, food, "Returning for food",
                $"I left one portion at home at hour {food.StoredAt}. Heading back for it.");

        var (hunger, share, reserved) = DivideStoredMeal(p);
        return SetGoal(p with { Provision = null, Hunger = hunger }, share ? StoredShare : AteStored,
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
            Record(p, Spoiled, Spoilage(food, covered), food.PatchId);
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
        if (!Frontier.HasFoodStorage(rules) || !Adult(p, e.Tick) || e.PatchId is not int patch ||
            e.CampSite != null || e.Tree != null || e.MealPartnerId != null ||
            !p.Memory.Any(s => s.PatchId == patch)) throw Error();

        bool covered = shelters![id].Covered;
        if (e.Kind == Packed)
        {
            if (food != null || !covered || previous.Action != "Ate" || previous.PatchId != patch ||
                previous.Since != e.Tick - 1 || e.Detail != Packing(patches[patch])) throw Error();
            food = new(patch, e.Tick);
            return;
        }
        if (food == null || food.PatchId != patch || e.Tick <= (food.StoredAt ?? food.PackedAt)) throw Error();
        if (e.Kind == Spoiled)
        {
            if (e.Tick > food.SpoilsAt || covered && e.Tick < food.SpoilsAt ||
                e.Detail != Spoilage(food, covered)) throw Error();
            food = null;
            return;
        }
        if (!covered || e.Tick >= food.SpoilsAt) throw Error();
        if (e.Kind == Stored)
        {
            if (food.StoredAt != null) throw Error();
            food = food with { StoredAt = e.Tick };
            if (e.Detail != Storing(food)) throw Error();
            return;
        }
        if (food.StoredAt == null || !e.Detail.StartsWith(StoredMeal(food, e.Kind == StoredShare), StringComparison.Ordinal))
            throw Error();
        food = null;
    }
}
