using System.Text.Json.Serialization;

namespace Firmament.Core;

// The food belongs to the bed. Keep the contributor even after they move away.
public record CampPortion(int GathererId, Provision Food)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TradedAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoatPack? GoatPack { get; init; }

    internal int DepositedAt => TradedAt ?? Food.StoredAt ?? Food.PackedAt;
}

public sealed partial class World
{
    public static bool IsCampFoodEvent(Act kind) =>
        kind is Act.HarvestedField or Act.AteFieldCrop or Act.MilledFood or Act.ButcheredGoat or
            Act.CooledFruit or Act.TurnedWaterwheel ||
        kind is Act.StockedCamp or Act.StoredCrop or Act.CampMeal or Act.CampShare or Act.CampLoss or Act.Refused or
            Act.SavedForNeighbor or Act.FedNeighbor or Act.ReceivedNeighborShare or
            Act.SoughtProvisions or Act.PackedForHome or Act.BroughtMeal;

    // Adoption requires fruit within reach. Picking and stowing it at that
    // same bed costs one hour, after all ordinary meal claims resolve.
    private int? CampSurplus(Person p, List<(int Id, int Patch)> packers)
    {
        if (p.Base is not { } home || p.At != home.Site || p.TimberFrom != null || p.Provision != null ||
            p.Fatigue >= Tired || p.Goal.Code is Act.Sleep or Act.SleepUnderRoof || !Adult(p, tick)) return null;

        var fruit = KnownFruit(p, home.PatchId);
        bool usual = fruit.Tick == tick && fruit.Portions > 1;
        if (!usual && (!rules.HasCommonGround || p.Allegiance?.Seat != home.Site)) return null;
        if (packers.Any(order => people[order.Id].Base?.Site == home.Site)) return null;
        var camp = RequiredCamp(home.Site);
        if (!camp.Shelter!.Covered || (rules.HasReserves
            ? camp.Reserve?.Length >= ReserveCapacity : camp.Store != null)) return null;
        if (usual) return home.PatchId;

        // Read the marks at the seat. A mark cannot establish today's harvest.
        if (camp.Territory is not { } territory) return null;
        foreach (var sight in p.Memory)
        {
            if (sight.Tick != tick || sight.Portions <= 1) continue;
            var site = patches[sight.PatchId].Site;
            if (p.At.Distance(site, Wraps) <= 1 && territory.Claims.Any(m => m.Site == site))
                return sight.PatchId;
        }
        return null;
    }

    private string Stocking(Camp camp, Provision food) =>
        $"Spent an hour picking a spare portion at {patches[food.PatchId].Name} for the shared roof " +
        $"at ({camp.Site.X}, {camp.Site.Y}). " + (rules.HasReserves
            ? (camp.Mandate?.Open == true ? "The keeper can share the last portion. "
                : "If it's the last portion and I'm here, I have first claim. ") + $"Spoils at hour {food.SpoilsAt}."
            : $"Any resident here can eat it before hour {food.SpoilsAt}.");

    private Person StockCamp(Person p, CampBase home, int patch)
    {
        int index = CampIndex(home.Site);
        var camp = camps[index];
        var food = new Provision(patch, tick, tick);
        var portion = new CampPortion(p.Id, food);
        Deposit(index, portion, workReserved: p.Goal.Code == Act.LedPackGoat);
        string reason = Stocking(camp, food);
        if (patch != home.PatchId)
        {
            var territory = camp.Territory!;
            var mark = territory.Claims.First(m => m.Site == patches[patch].Site);
            reason += $" Our usual tree had no spare fruit. I used {territory.Name}'s claim from hour {mark.MarkedAt}.";
        }
        return SetGoal(p, Act.StockedCamp, reason, patch, home.Site);
    }

    private void Deposit(int index, CampPortion portion, bool workReserved = false)
    {
        // VisitCamps counts the reserved work once, however many portions came back.
        var camp = workReserved ? camps[index] : camps[index].Use(tick);
        camps[index] = rules.HasReserves
            ? camp with { Reserve = [.. (camp.Reserve ?? []).Append(portion).OrderBy(s => s.Food.SpoilsAt)] }
            : camp with { Store = portion };
    }

    private string FarmOrigin(Provision food)
    {
        string origin = food.FarmCrop is { } row
            ? $" {people[row.GrowerId].Name} sowed the plot at {BoatPoint(row.Site)} at hour {row.SownAt}."
            : "";
        if (food.MillerId is int miller)
            origin += $" {people[miller].Name} ground it into a cake at hour {food.DriedAt}.";
        if (food.Cooling is { } wrap)
            origin += $" {people[wrap.WorkerId].Name} cooled it in damp clay at hour {wrap.Tick}.";
        return origin;
    }

    private string FromCamp(Camp camp, CampPortion portion, bool share) =>
        $"Ate {(share ? "two thirds of " : "")}the portion {people[portion.GathererId].Name} left at camp " +
        $"({camp.Site.X}, {camp.Site.Y}) at hour {portion.DepositedAt}.{FarmOrigin(portion.Food)}";

    // Only a resident standing at the bed knows what is on the shelf.
    // The first hungry resident in decision order takes it exactly once.
    private Decision? CampMealDecision(Person p)
    {
        if (p.Base is not { } home || p.At != home.Site) return null;
        int index = CampIndex(home.Site);
        var camp = camps[index];
        if (camp.Store is not { } portion) return null;
        return () =>
        {
            camps[index] = camp.Use(tick) with { Store = null };
            return (EatPortion(p, camp, portion), null);
        };
    }

    private Person EatPortion(Person p, Camp camp, CampPortion portion, bool early = false)
    {
        if (people[portion.GathererId] is { Dead: false } contributor && contributor.At == camp.Site)
            p = RememberEncounter(p, contributor, Act.ProvidedMeal);
        var (hunger, share, reserved) = DivideStoredMeal(p);
        if (rules.HasNeighborMeals && !share && SaveForNeighbor(p, camp, portion) is { } meal)
            return meal;
        string why = early ? $" I ate early because the wrap expires at hour {portion.Food.SpoilsAt}." : "";
        return SetGoal(p with { Hunger = hunger }, share ? Act.CampShare : Act.CampMeal,
            $"{FromCamp(camp, portion, share)}{why}{reserved} Hunger fell from {p.Hunger} to {hunger}.",
            portion.Food.PatchId, camp.Site, portion.Food.Crop);
    }

    private static bool SpoiledAtCamp(Camp camp, CampPortion portion, int hour) =>
        !camp.Shelter!.Covered || hour >= portion.Food.SpoilsAt;

    private string CampSpoilage(Camp camp, CampPortion portion)
    {
        string why = camp.Shelter!.Covered ? "The fruit was too old." : "The roof gave way.";
        string haul = portion.GoatPack is { } pack
            ? $" A pack goat carried it here after the herd was fed at hour {pack.FedAt}." : "";
        return $"{why} The portion {people[portion.GathererId].Name} stored at camp ({camp.Site.X}, {camp.Site.Y}) " +
            $"at hour {portion.DepositedAt} spoiled uneaten.{haul}";
    }

    private readonly List<int> campsToTend = [];

    // Take one roster in founding order. Until the council meets, upkeep can remove
    // work but cannot start it. Ruins still need recovery until their soil is rich again.
    private void IndexCampUpkeep()
    {
        campsToTend.Clear();
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Store != null || camp.Reserve != null || camp.Pot != null || camp.Mandate != null ||
                camp.Field != null || camp.TwinSeed != null || camp.Herd != null ||
                camp.Granary != null || camp.HandMill != null || camp.Hall != null || camp.MainRoad != null ||
                camp.Farmland != null || camp.Plough != null || camp.SeedHeap != null ||
                camp.Soil is { Fertility: < RichSoil } or { Clover: not null })
                campsToTend.Add(i);
        }
    }

    private void SpoilCampStores()
    {
        foreach (int i in campsToTend)
        {
            var camp = camps[i];
            if (rules.HasPottery && camp.Pot is { } pot && (!camp.Shelter!.Covered || tick >= pot.SpoilsAt))
                camps[i] = camp = BreakPot(camp);
            if (camp.SeedHeap is { } heap)
                camps[i] = camp = camp with { SeedHeap = WeatherHeap(camp, heap) };
            if (camp.Reserve != null)
            {
                SpoilReserve(i, camp);
                continue;
            }
            if (camp.Store is not { } portion || !SpoiledAtCamp(camp, portion, tick)) continue;
            Record(people[portion.GathererId], Act.CampLoss, CampSpoilage(camp, portion), portion.Food.PatchId, camp.Site);
            camps[i] = camp with { Store = null };
        }
    }

    private void RestoreCampStore(Incident e, CampBase? home, int savedHour)
    {
        InvalidDataException Error() => new($"Invalid camp food record at hour {e.Tick}.");
        if (!rules.HasCampStores || e.CampSite is not { } site || e.PatchId is not int patch ||
            e != new Incident(e.Tick, e.PersonId, e.Code, e.Detail, patch) { CampSite = site }) throw Error();
        int index = camps.FindIndex(c => c.Site == site);
        if (index < 0) throw Error();
        var camp = camps[index];
        var p = people[e.PersonId];
        if (e.Code == Act.CampLoss)
        {
            if (camp.Store is not { } loss || loss.GathererId != p.Id || loss.Food.PatchId != patch ||
                e.Tick > loss.Food.SpoilsAt || !SpoiledAtCamp(camp, loss, e.Tick) ||
                e.Detail != CampSpoilage(camp, loss)) throw Error();
            camps[index] = camp with { Store = null };
            return;
        }

        if (home?.Site != site || home.Since >= e.Tick || camp.IsRuin(e.Tick) || !camp.Shelter!.Covered ||
            !p.Memory.Any(m => m.PatchId == patch) || e.Tick == savedHour && p.At != site) throw Error();
        if (e.Code == Act.StockedCamp)
        {
            var food = new Provision(patch, e.Tick, e.Tick);
            if (camp.Store != null || !Adult(p, e.Tick) || home.PatchId != patch ||
                e.Detail != Stocking(camp, food)) throw Error();
            camps[index] = camp.Use(e.Tick) with { Store = new(p.Id, food) };
            return;
        }
        if (camp.Store is not { } portion || portion.Food.PatchId != patch ||
            portion.Food.PackedAt >= e.Tick || SpoiledAtCamp(camp, portion, e.Tick) ||
            !e.Detail.StartsWith(FromCamp(camp, portion, e.Code == Act.CampShare), StringComparison.Ordinal))
            throw Error();
        camps[index] = camp.Use(e.Tick) with { Store = null };
    }
}
