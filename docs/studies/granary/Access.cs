namespace Firmament.Core;

public sealed partial class World
{
    private string gate = "";
    private readonly Dictionary<int, long> distances = [];
    private readonly Dictionary<string, Dictionary<string, long>> gates = [], outcomes = [], missed = [];
    private readonly Dictionary<string, Dictionary<string, long>> entryHours = [];
    private readonly Dictionary<int, int> readyAt = [];
    private long refused, choices, depositsSeen;

    private enum Opportunity { None, Nearby, First, EligibleRequest, EarlierExpiry }
    private sealed class DepositTrace(CampPortion item)
    {
        public CampPortion Item = item;
        public Opportunity Best;
        public bool DriedInBin;
    }

    // Restock can put the same dried record in two slots. Track both, and take
    // the oldest matching deposit in this bin: equal expiries keep arrival order.
    private readonly Dictionary<Cell, List<DepositTrace>> stockTraces = [];
    private DepositTrace TraceAt(Cell site, CampPortion portion) =>
        stockTraces[site].Find(trace => ReferenceEquals(trace.Item, portion)) ??
            throw new InvalidDataException($"Untracked granary portion at {site} at H{tick}.");

    private static void Add(Dictionary<string, Dictionary<string, long>> table, string row, string column)
    {
        if (!table.TryGetValue(row, out var counts)) table.Add(row, counts = []);
        counts[column] = counts.GetValueOrDefault(column) + 1;
    }

    private string FoodSource(Provision food) =>
        food.FarmCrop != null ? "field" : food.Crop != null ? "row" :
            patches[food.PatchId].Orchard != null ? "orchard" : "otherFruit";

    private void EnterBin(Cell site, CampPortion portion)
    {
        if (!stockTraces.TryGetValue(site, out var traces)) stockTraces.Add(site, traces = []);
        traces.Add(new(portion));
        depositsSeen++;
        // Sample through the first census. A crop's clock starts at ripening,
        // not when somebody finally picks it or moves it off the shelf.
        if (tick > 4 * Year) return;
        var food = portion.Food;
        string state = food.DriedAt == null ? "undried" : "dried";
        Add(entryHours, $"{FoodSource(food)}.{state}", (food.SpoilsAt - tick).ToString());
    }

    private CampPortion DryInBin(Cell site, CampPortion before, CampPortion after)
    {
        var trace = TraceAt(site, before);
        if (before.Food.DriedAt != null || after.Food.DriedAt != tick)
            throw new InvalidDataException($"Untracked drying at H{tick}.");
        trace.DriedInBin = true;
        trace.Item = after;
        return after;
    }

    private void LeaveBin(Cell site, CampPortion portion, string outcome)
    {
        var trace = TraceAt(site, portion);
        stockTraces[site].Remove(trace);
        if (stockTraces[site].Count == 0) stockTraces.Remove(site);
        var food = portion.Food;
        string state = food.DriedAt == null ? "undried" : trace.DriedInBin ? "binDried" :
            food.MillerId != null ? "milled" : "shelfDried";
        Add(outcomes, $"{FoodSource(food)}.{state}", outcome);
        if (outcome is "expired" or "roof" or "ruins")
            Add(missed, state, trace.Best.ToString());
    }

    // Called once before executing the selected branch, after this hour's
    // perception and all earlier residents' withdrawals. Never run an alternative.
    private void InspectMeal(Person p, Person? guardian)
    {
        if (guardian != null || p.Hunger < Hungry && ChildOf(p.Id, tick) is not { Hunger: >= Hungry }) return;
        choices++;
        int distance = int.MaxValue;
        foreach (var camp in camps)
        {
            if (camp.Granary is not { Stock.Count: > 0 }) continue;
            int steps = p.At.Distance(camp.Site, Wraps);
            distance = Math.Min(distance, steps);
            if (steps <= 1)
                foreach (var nearby in stockTraces[camp.Site])
                    if (nearby.Best == Opportunity.None) nearby.Best = Opportunity.Nearby;
        }
        if (distance == int.MaxValue) distance = -1;
        distances[distance] = distances.GetValueOrDefault(distance) + 1;
        string range = distance switch { -1 => "empty", 0 => "here", 1 => "next", <= 24 => "2-24", _ => "far" };

        if (gate == "blocked")
            gate = p.Fatigue >= Tired ? "tired" : p.Thirst >= Thirsty ? "thirst" : "otherRestriction";
        if (distance is 0 or 1)
        {
            int index = GranaryInReach(p.At, stocking: false);
            var first = camps[index].Granary!.Stock[0];
            var best = Opportunity.First;
            if (gate == "request" && FreeForGranary(p))
            {
                readyAt[p.Id] = tick;
                var home = RequiredCamp(p.At);
                long shelfExpiry = home.Reserve?[0].Food.SpoilsAt ?? home.Pot!.SpoilsAt!.Value;
                bool earlier = first.Food.SpoilsAt < shelfExpiry;
                gate = earlier ? "requestEarlierBin" : "requestEligible";
                best = earlier ? Opportunity.EarlierExpiry : Opportunity.EligibleRequest;
            }
            var trace = TraceAt(camps[index].Site, first);
            if (trace.Best < best) trace.Best = best;
            if (gate == "checked") gate = "meal";
        }
        else if (gate == "checked") gate = "otherFood";
        else if (gate == "noWalk") gate = FruitInReach(p) != null ? "fruit" : "noViableTally";
        Add(gates, range, gate);
    }

    private object AccessReport(Dictionary<Act, long> counts)
    {
        foreach (var camp in camps)
            if (camp.Granary is { } bin)
                foreach (var portion in bin.Stock) LeaveBin(camp.Site, portion, "remaining");
        static long Total(Dictionary<string, Dictionary<string, long>> table, string column) =>
            table.Values.Sum(row => row.GetValueOrDefault(column));
        long losses = Total(outcomes, "expired") + Total(outcomes, "roof") + Total(outcomes, "ruins");
        if (stockTraces.Count != 0 || depositsSeen != counts.GetValueOrDefault(Act.StockedGranary) ||
            depositsSeen != outcomes.Values.Sum(row => row.Values.Sum()) ||
            losses != counts.GetValueOrDefault(Act.LostGranaryFood) || losses != missed.Values.Sum(row => row.Values.Sum()) ||
            Total(outcomes, "packed") != counts.GetValueOrDefault(Act.LedParty) + counts.GetValueOrDefault(Act.JoinedFounders) ||
            Total(outcomes, "meal") != counts.GetValueOrDefault(Act.GranaryMeal) ||
            Total(gates, "meal") != Total(outcomes, "meal") || Total(gates, "walk") != counts.GetValueOrDefault(Act.SoughtGranary) ||
            choices != distances.Values.Sum() || choices != gates.Values.Sum(row => row.Values.Sum()))
            throw new InvalidDataException($"Access and journal disagree for {seed} at H{tick}.");
        return new { choices, distances, gates, refused, outcomes, missed, entryThrough = Math.Min(tick, 4 * Year), entryHours };
    }
}
