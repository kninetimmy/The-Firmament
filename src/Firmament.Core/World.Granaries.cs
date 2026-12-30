using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record Granary(int BuilderId, int BuiltAt, CampPole Pole, ImmutableList<CampPortion> Stock);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Granary? Granary { get; init; }
}

public sealed partial class World
{
    internal const int GranaryCapacity = 12;

    // Like the household shelf, the bin loses its contents when the roof goes.
    // The frame itself can be used again after a repair, but not after ruin.
    private void AgeGranaries()
    {
        foreach (int i in campsToTend)
        {
            var camp = camps[i];
            if (camp.Granary is not { } bin) continue;
            bool ruin = camp.IsRuin(tick);
            int lost = 0;
            while (lost < bin.Stock.Count && (ruin || SpoiledAtCamp(camp, bin.Stock[lost], tick)))
            {
                var portion = bin.Stock[lost++];
                string why = ruin ? "The camp fell to ruin." : camp.Shelter!.Covered
                    ? "The food was too old." : "The roof gave way.";
                Record(people[portion.GathererId], Act.LostGranaryFood,
                    $"{why} Lost the portion from hour {portion.Food.PackedAt} in the granary built at hour {bin.BuiltAt}.",
                    portion.Food.PatchId, camp.Site, portion.Food.Crop);
            }
            if (ruin)
            {
                Record(people[bin.BuilderId], Act.LostGranary,
                    $"The camp fell to ruin. Lost the granary built at hour {bin.BuiltAt}.", null, camp.Site);
                camps[i] = camp with { Granary = null };
            }
            else if (lost > 0)
                camps[i] = camp with { Granary = bin with { Stock = bin.Stock.RemoveRange(0, lost) } };
        }
    }

    private void ArrangeGranaries(Person?[] partners)
    {
        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null && p.TimberFrom == null &&
            p.Ember == null && p.Provision == null && p.Fatigue + 2 < Tired &&
            !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) &&
            HasSpareHour(p) && LocalWorkCamp(p) >= 0;

        List<int> nearby = [];
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            bool full = camp.Reserve is { Length: ReserveCapacity };
            bool drying = rules.HasBulkPreservation && camp.Granary is { Stock.Count: >= 2 } && camp.Rack != null;
            bool rations = rules.HasDaughterTowns && camp.Granary is { Stock.Count: > 0 } bin &&
                (camp.Proposal != null || rules.HasGranaryAccess && bin.Stock[0].Food is { DriedAt: null } food &&
                    food.SpoilsAt == tick + 1L);
            if (!full && !drying && !rations || !GranaryWorkSpace(i)) continue;
            var residents = ResidentsAtShelf(camp.Site, nearby);
            if (residents.Any(MealDue)) continue;
            if (drying && DryGranaryBatch(i, camp, residents, Free)) continue;
            if (rations && DryRation(i, camp, residents, Free)) continue;
            if (!full) continue;

            int destination = GranaryInReach(camp.Site, stocking: true);
            foreach (var p in residents)
            {
                if (!Free(p)) continue;
                if (destination < 0)
                {
                    if (camp.Granary != null || p.Lesson == null || p.Pursuit?.Provisioning is not { Proven: true } ||
                        TakeTownPole(p, i) is not { } pole) continue;
                    camps[i] = camps[i] with { Granary = new(p.Id, tick, pole, []) };
                    string repair = pole.StoredAt == tick ? "I cut the brace from a fallen bough here." :
                        camps[i].Woodpile == null ? "We need another pole before the roof wears out." :
                        "We kept one pole for the roof.";
                    people[p.Id] = PoleWork(p, Act.BuiltGranary,
                        $"Our shelf is full. I braced a bin for {GranaryCapacity} portions against the beam. " +
                        $"Neighbors can put food in or take a meal. {repair} {Origin(pole)}",
                        camp.Site, pole);
                    break;
                }

                // Only give away one's own surplus. Leave two on the shelf for
                // eating and sowing; neither the row nor selected seed is stock.
                var shelf = camp.Reserve!;
                int own = Array.FindLastIndex(shelf, s => s.GathererId == p.Id && s.Food.SpoilsAt > tick + 1L);
                if (own < 0) continue;
                StockGranary(p, i, destination, shelf, own);
                break;
            }
        }
    }

    // Leave the work slot free for a grower inspecting paired seed, even
    // when the proposed deposit comes from the camp next door.
    private bool GranaryWorkSpace(int index) =>
        !campWork.ContainsKey(index) && camps[index].Shelter?.Covered == true &&
        !camps[index].IsRuin(tick) && camps[index].Field is not { Portions: > 1 };

    private int GranaryInReach(Cell site, bool stocking)
    {
        bool Available(int i) => i >= 0 && camps[i].Granary is { } bin &&
            (stocking ? bin.Stock.Count < GranaryCapacity && GranaryWorkSpace(i) : bin.Stock.Count > 0);

        int here = CampIndex(site);
        if (Available(here)) return here;
        foreach (var neighbor in frontier!.Neighbors(site))
        {
            int next = CampIndex(neighbor);
            if (Available(next)) return next;
        }
        return -1;
    }

    private void StockGranary(Person p, int from, int to, CampPortion[] shelf, int own)
    {
        var portion = shelf[own];
        var food = portion.Food;
        campWork.Add(from, camps[from].Shelter!);
        camps[from] = camps[from] with { Reserve = [.. shelf[..own], .. shelf[(own + 1)..]] };
        var camp = camps[to];
        if (from != to) campWork.Add(to, camp.Shelter!);
        var bin = camp.Granary!;
        int place = bin.Stock.FindIndex(s => s.Food.SpoilsAt > food.SpoilsAt);
        var stock = place < 0 ? bin.Stock.Add(portion) : bin.Stock.Insert(place, portion);
        camps[to] = camp with { Granary = bin with { Stock = stock } };
        people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 1 }, Act.StockedGranary,
            $"Moved my portion from hour {portion.DepositedAt} off the full shelf at ({p.At.X}, {p.At.Y}) " +
            $"into the granary at ({camp.Site.X}, {camp.Site.Y}). It keeps until hour {food.SpoilsAt}. " +
            $"Left two portions at home.", food.PatchId, camp.Site, food.Crop);
    }

    // Commitments and household claims come first. Needs already include
    // this hour's effort and weather; taking a meal uses the entire decision.
    private bool FreeForGranary(Person p) =>
        p.Goal.Since != tick && p.Fatigue < Tired && p.Thirst < Thirsty &&
        p.TimberFrom == null && p.Ember == null && p.Rock == null && p.Provision is not { StoredAt: null } &&
        p.Goal.Code is not (Act.Resting or Act.Sleep or Act.SleepUnderRoof or Act.SavedForNeighbor);

    private Decision? GranaryMealDecision(Person p)
    {
        if (!FreeForGranary(p)) return null;
        int index = GranaryInReach(p.At, stocking: false);
        if (index < 0) return null;
        var camp = camps[index];
        var bin = camp.Granary!;
        return () =>
        {
            camps[index] = camp.Use(tick) with { Granary = bin with { Stock = bin.Stock.RemoveAt(0) } };
            return (EatFromGranary(p, camp, bin.Stock[0]), null);
        };
    }

    private Person EatFromGranary(Person p, Camp camp, CampPortion portion)
    {
        var food = portion.Food;
        var (hunger, share, reserved) = DivideStoredMeal(p);
        var detail = $"At the granary at ({camp.Site.X}, {camp.Site.Y}) I ate {(share ? "two thirds of " : "")}" +
            $"the portion {people[portion.GathererId].Name} picked at hour {food.PackedAt}.{FarmOrigin(food)}" +
            $"{reserved} Hunger fell from {p.Hunger} to {hunger}.";
        var fed = SetGoal(p with { Hunger = hunger }, Act.GranaryMeal, detail, food.PatchId, camp.Site, food.Crop);
        return share ? SetGoal(fed, Act.CampShare, detail, food.PatchId, camp.Site, food.Crop) : fed;
    }
}
