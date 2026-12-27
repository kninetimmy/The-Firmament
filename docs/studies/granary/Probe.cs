namespace Firmament.Core;

public sealed partial class World
{
    // One worker. Record the branch actually selected, before it takes anything.
    private string gate = "";
    private readonly Dictionary<string, int> decisions = [], losses = [], town = [];
    private readonly HashSet<(int Hour, int Person)> ready = [];
    private int seekingNearby;
    private enum Exposure { None, Nearby, First, Shelf }
    private readonly Dictionary<CampPortion, Exposure> exposure = new(ReferenceEqualityComparer.Instance);

    private static void Count(Dictionary<string, int> counts, string key) =>
        counts[key] = counts.GetValueOrDefault(key) + 1;

    private void InspectMeal(Person p, Person? guardian)
    {
        if (guardian != null || p.Hunger < Hungry && ChildOf(p.Id, tick) is not { Hunger: >= Hungry }) return;
        int index = GranaryInReach(p.At, stocking: false);
        // Selection returns a delegate; never execute this alternative.
        if (index >= 0 && gate == "request")
        {
            gate = GranaryMealDecision(p) != null ? "request-ready" : "request-blocked";
            if (gate == "request-ready") ready.Add((tick, p.Id));
        }
        if (gate == "blocked" && p.Fatigue >= Tired) gate = "tired";
        string result = index >= 0 ? gate :
            camps.Any(c => c.Granary?.Stock.Count > 0 && c.Site.Distance(p.At, Wraps) <= 24) ? "2-24" : "none-within-24";
        Count(decisions, result);
        if (result == "2-24" && gate == "meal") seekingNearby++;
        if (seed == 2339 && tick > 986 && p.Base?.Site == p.At && p.At == new Cell(-30957, -5713))
            Count(town, result);
        if (index < 0) return;

        void Mark(CampPortion item, Exposure level)
        {
            if (level > exposure.GetValueOrDefault(item)) exposure[item] = level;
        }
        foreach (var site in frontier!.Neighbors(p.At).Prepend(p.At))
            if (FindCamp(site)?.Granary is { } bin)
                foreach (var item in bin.Stock) Mark(item, Exposure.Nearby);
        var first = camps[index].Granary!.Stock[0];
        Mark(first, gate == "request-ready" ? Exposure.Shelf : Exposure.First);
        if (seed == 2339 && p.Id == 49 && tick is 657 or 658)
            Console.WriteLine($"H{tick} {p.Name} at {p.At} hunger={p.Hunger} gate={gate} bin={camps[index].Site} " +
                $"first={first.Food.PackedAt} expires={first.Food.SpoilsAt}");
    }

    // Drying replaces a record; preserve earlier opportunities. Identical freight
    // portions can have the same gatherer, harvest hour and patch.
    private CampPortion TrackDrying(CampPortion before, CampPortion after)
    {
        if (exposure.Remove(before, out var level)) exposure[after] = level;
        return after;
    }

    private void InspectLoss(CampPortion item)
    {
        exposure.Remove(item, out var level);
        Count(losses, $"{(item.Food.DriedAt == null ? "fresh" : "dried")}-{level}");
    }

    internal void Report(int meals, int lost)
    {
        if (decisions.Count == 0) return;
        if (decisions.GetValueOrDefault("meal") != meals || losses.Values.Sum() != lost)
            throw new InvalidDataException($"Decision and journal counts disagree at H{tick}.");
        static string Totals(Dictionary<string, int> counts) =>
            string.Join(" ", counts.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"));
        Console.WriteLine($"decisions {Totals(decisions)}");
        Console.WriteLine($"losses {Totals(losses)}");
        if (town.Count > 0) Console.WriteLine($"at destination bed {Totals(town)}");
        int refused = 0;
        foreach (var e in ReadJournal().Events)
        {
            if (e.Code == Act.Refused && ready.Contains((e.Tick, e.PersonId))) refused++;
            if (seed == 2339 && e.Code == Act.FoundedTown && e.Tick == 986)
                Console.WriteLine($"H{e.Tick} {e.PersonId} {e.Code}: {e.Detail}");
            if (seed == 2339 && e.CampSite == new Cell(-30925, -5694) &&
                (e.Tick is 657 or 658 or 910 or 918 or 923 or 924 or 930 ||
                 e.Code == Act.StockedGranary && e.Tick < 658 && e.Detail.Contains("hour 610 ")))
                Console.WriteLine($"H{e.Tick} {e.PersonId} {e.Code}: {e.Detail}");
        }
        Console.WriteLine($"ready shelf requests refused={refused}; passed guards with nearest bin 2-24={seekingNearby}");
    }
}
