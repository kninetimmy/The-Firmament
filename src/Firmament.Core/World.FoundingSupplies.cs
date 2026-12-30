namespace Firmament.Core;

public sealed record FoundingCart(FreightYard Yard, CampPole Pole, bool Horse);

public sealed partial class World
{
    private bool CanProvisionFounding(List<Person> adults, List<(int Index, CampPortion Portion)> meals,
        Cell origin, LandReport report, bool pullingCart)
    {
        int gatheringThirst = adults.Max(p => Math.Min(100, p.Thirst + HourlyThirst(frontier!.Terrain(p.At))));
        int pace = adults.Max(FatigueCost);
        int fatigue = adults.Max(p => p.Fatigue + FatigueCost(p));
        if (FoundingCourseHours(adults[0], origin, report, 0, 0, gatheringThirst, fatigue, pace, pullingCart)
            is not int marching) return false;

        // In addition to gathering and walking, allow a meal, a child's
        // feeding hour and time to try for food if the report is wrong.
        int hours = 1 + marching + 2 + FoundingMealMargin;
        return adults.Select((p, i) => FoundingCanLast(p, meals[i].Portion.Food, hours)).All(canLast => canLast);
    }

    // Each neighboring bin can contribute a load. Leave its last portion
    // behind. The gathering takes place within one step of every donor.
    private List<(int Index, CampPortion Portion)> TravellingMeals(int index, int journey, int wanted)
    {
        List<(int, CampPortion)> supplies = [];
        void Offer(int i)
        {
            if (i < 0 || campWork.ContainsKey(i) || camps[i].Granary is not { } bin) return;
            int remaining = bin.Stock.Count;
            foreach (var portion in bin.Stock)
            {
                if (remaining <= 1 || supplies.Count == wanted) return;
                if (portion.Food.DriedAt == null || portion.Food.SpoilsAt <= (long)tick + Math.Min(journey, Hungry))
                    continue;
                supplies.Add((i, portion));
                remaining--;
            }
        }
        Offer(index);
        if (supplies.Count < wanted)
            foreach (var neighbor in frontier!.Neighbors(camps[index].Site)) Offer(CampIndex(neighbor));
        return supplies;
    }

    private FoundingCart? PackFoundingCart(Person guide, int index)
    {
        var site = camps[index].Site;
        if (camps[index].Freight is not { BuiltAt: int built, Loads: < CartLife } yard ||
            TakeTownPole(guide, index) is not { } pole) return null;
        bool horse = guide.Mount?.LearnedAt != null && biosphere!.Browse(site, 2);
        camps[index] = camps[index] with { Freight = new(yard.Trips) };
        string pull = horse ? "Fed two measures of browse and hitched my horse." : "I'll pull it myself.";
        string load = pole.StoredAt == tick ? "Loaded a fallen bough from beside the granary" :
            camps[index].Woodpile == null ? "The roof can wait for repairs. Loaded the last pole" :
            "Loaded the spare roof pole";
        Record(guide, Act.LoadedFoundingCart, $"{load} on the cart built at hour {built}. " +
            $"{Origin(pole)} {pull}", null, site);
        return new(yard with { Trips = 0, Loads = yard.Loads + 1 }, pole, horse);
    }

    private void UnloadFoundingCart(Person p, FoundingCart load)
    {
        int index = CampIndex(p.At);
        var camp = camps[index];
        if (camp.Freight != null || camp.Woodpile != null)
        {
            LoseFoundingCart(p, load);
            return;
        }
        camps[index] = camp with { Freight = load.Yard, Woodpile = [load.Pole] };
        Record(p, Act.DeliveredFoundingCart,
            $"Brought the cart from hour {load.Yard.BuiltAt} and a pole for the first roof. {Origin(load.Pole)}", null, p.At);
        if (load.Yard.Loads == CartLife)
            Record(p, Act.WornCart, "The axle split on arrival. The roof pole survived.", null, p.At);
    }

    private void LoseFoundingCart(Person p, FoundingCart load) =>
        Record(p, Act.LostFoundingCart,
            $"The cart built at hour {load.Yard.BuiltAt} and its pole were left at {BoatPoint(p.At)}. {Origin(load.Pole)}",
            null, p.Trek!.From);
}
