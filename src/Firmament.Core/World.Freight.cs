using System.Text.Json.Serialization;

namespace Firmament.Core;

// The ruts are local evidence, not a count of everybody who ever slept here.
public sealed record FreightYard(int Trips, int? WheelAt = null, int? BuiltAt = null,
    int Loads = 0, int? RepairedAt = null)
{
    // Loads measures wear on the working face, including on a founding march.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TendedAt { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FreightYard? Freight { get; init; }
}

public sealed partial class World
{
    private const int CartLife = 3;
    private const int FullCartStock = 4;
    private readonly List<(int Driver, int Camp, int Patch, int Capacity, int? Wagonway)> cartOrders = [];

    private void ArrangeFreight(Person?[] partners)
    {
        if (rules.HasStreets && tick % 24 == 0) StreetRunoff();
        foreach (var p in people)
        {
            if (p.Dead || p.Base?.Site != p.At || p.Goal.Since == tick || partners[p.Id] != null ||
                p.TimberFrom != null || p.Ember != null || p.Provision != null ||
                p.Fatigue + 3 >= Tired || !HasSpareHour(p) || MealDue(p) ||
                p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane) continue;
            int index = LocalWorkCamp(p);
            if (index < 0 || camps[index] is not { Freight: { Trips: >= 2 } yard } camp ||
                RoofDue(camp.Shelter!)) continue;

            if (yard.BuiltAt != null && yard.Loads < CartLife && OrderCart(p, index, camp, yard)) continue;
            if (p.Lesson == null || p.Pursuit?.Building is not { Proven: true } skill) continue;

            if (rules.HasRoadworks && yard.Trips >= 3 && ImproveRoute(p, index, camp, yard)) continue;
            if (yard.BuiltAt != null && yard.Loads < CartLife) continue;
            if (FreightTimber(index) is not { } wood) continue;

            Act work;
            string reason;
            if (yard.WheelAt == null)
            {
                work = Act.MadeWheel;
                reason = $"After {yard.Trips} loads came in, I tried rolling a round cut of timber. " +
                    $"I practiced building at hour {skill.PracticedAt}. Cut a pair of wheels.";
                yard = yard with { WheelAt = tick };
            }
            else if (yard.BuiltAt == null)
            {
                work = Act.BuiltCart;
                reason = $"Fitted an axle and a carrying frame to the wheels from hour {yard.WheelAt}. " +
                    "I can pull two portions. A trained horse could pull three.";
                yard = yard with { BuiltAt = tick };
            }
            else
            {
                work = Act.RepairedCart;
                int loads = yard.Loads + (yard.TendedAt == null ? 0 : CartLife - 1);
                reason = $"Replaced the worn axle on the cart from hour {yard.BuiltAt} after {loads} loads.";
                yard = yard with { Loads = 0, RepairedAt = tick, TendedAt = null };
            }
            camps[index] = camps[index] with { Freight = yard };
            people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 2 }, work, $"{reason} {wood}", campSite: p.At);
        }
    }

    // Use a fallen bough still lying at the bed, or the spare, never the roof pole.
    private string? FreightTimber(int index)
    {
        var bed = camps[index].Shelter!;
        if (bed.Branches == 0)
            return TakeSpare(index) is { } pole ? $"Used a spare pole. {Origin(pole)}" : null;
        campWork.Add(index, bed with { Branches = bed.Branches - 1 });
        return $"Used one fallen bough here. {bed.Branches - 1} left.";
    }

    private Patch? CartTree(Cell at)
    {
        Patch? tree = null;
        foreach (int id in VisiblePatches(at, stackalloc int[5]))
            if (patches[id].Site != at && patches[id].Portions > (tree?.Portions ?? 2))
                tree = patches[id];
        return tree;
    }

    // The same one-step trip as a hand gatherer or pack goat. Pay for the
    // work now; the driver has no priority over a hungry person at the tree.
    private bool OrderCart(Person p, int index, Camp camp, FreightYard yard)
    {
        int room = ReserveCapacity - (camp.Reserve?.Length ?? 0);
        if (room < 2 || CartTree(p.At) is not { } tree) return false;

        bool full = room >= 3 && tree.Portions >= FullCartStock;
        int? rails = full && rules.HasWagonways && camp.Roadworks?.WagonwayAt is int laid && laid < tick &&
            camp.Street is { PavedAt: not null, RunoffAt: null } lane && lane.Approach == tree.Site &&
            BlockingWall(camp.Site, lane) == null ? laid : null;
        bool horse = full && rails == null && p.Mount?.LearnedAt != null && biosphere!.Browse(p.At, 2);
        int capacity = horse || rails != null ? 3 : 2;
        bool graded = ImprovedRoad(p.At);
        int cost = (horse ? 2 : 3) - (graded ? 1 : 0);
        string pull = rails != null ? $"On the wooden rails from hour {rails} I can pull a third portion myself." :
            horse ? $"Fed two measures of browse to the horse I learned to ride at hour {p.Mount!.LearnedAt}." :
            "I'll take the shafts myself.";
        string road = graded ? " The level road saves one fatigue." : "";
        campWork.Add(index, camp.Shelter!);
        cartOrders.Add((p.Id, index, tree.Id, capacity, rails));
        people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + cost }, Act.HitchedCart,
            $"At {tree.Name} I see {Portions(tree.Portions)}. Hitched the cart built at hour {yard.BuiltAt}. " +
            $"{pull} Room for {Portions(capacity)}.{road}", tree.Id, p.At);
        return true;
    }

    // Implemented only by the headless census. Count what survived earlier claims.
    partial void ObserveCartLoad(Cell site, int? rails, int count);

    private void FinishFreight()
    {
        foreach (var (driver, index, patch, capacity, rails) in cartOrders)
        {
            var p = people[driver];
            var camp = camps[index];
            var tree = patches[patch];
            int room = ReserveCapacity - (camp.Reserve?.Length ?? 0);
            int count = Math.Min(capacity, Math.Min(room, Math.Max(0, tree.Portions - 1)));
            ObserveCartLoad(camp.Site, rails, count);
            if (count == 0)
            {
                people[driver] = SetGoal(Remember(p, tree), Act.NoSurplus,
                    $"After earlier claims I could not bring any fruit from {tree.Name} to the shelf. The cart came back empty.",
                    patch, camp.Site);
                continue;
            }

            patches[patch] = tree = tree with { Portions = tree.Portions - count };
            for (int i = 0; i < count; i++) Deposit(index, new(driver, new(patch, tick, tick)), workReserved: true);
            var yard = camp.Freight!;
            yard = yard with { Loads = yard.Loads + 1 };
            camps[index] = camps[index] with { Freight = yard };
            string pull = rails != null ? $"On the wagonway from hour {rails} I pulled" :
                capacity == 3 ? "The horse pulled" : "I pulled";
            string axle = yard.TendedAt is int turned ? $"since turning the axle at hour {turned}" : "on this axle";
            people[driver] = SetGoal(Remember(p, tree), Act.HauledFreight,
                $"{pull} {Portions(count)} from {tree.Name} to the shelf at {BoatPoint(camp.Site)} in one trip. " +
                $"Left {Portions(tree.Portions)} on the tree. Load {yard.Loads} {axle}.", patch, camp.Site);
            if (yard.Loads == CartLife)
                Record(p, Act.WornCart, $"The axle fitted at hour {yard.RepairedAt ?? yard.BuiltAt} split on return. " +
                    "We need timber before the cart can carry another load.", patch, camp.Site);
        }
        cartOrders.Clear();

        // Only completed deliveries from outside the bed wear the approach.
        foreach (var p in people)
        {
            if (p.Goal.Since != tick || p.Goal.Code is not (Act.StockedCamp or Act.HauledFreight or Act.StoredPole) ||
                p.Goal.PatchId is int patch && patches[patch].Site == p.At) continue;
            int index = CampIndex(p.At);
            var camp = camps[index];
            if (rules.HasStreets && p.Goal.PatchId is int source)
                camps[index] = camp = StreetDelivery(p, camp, patches[source]);
            if (camp.Freight is { Trips: >= 3 }) continue;
            var yard = camp.Freight ?? new FreightYard(0);
            camps[index] = camp with { Freight = yard with { Trips = yard.Trips + 1 } };
        }
    }
}
