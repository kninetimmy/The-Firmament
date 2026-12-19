namespace Firmament.Core;

public sealed partial class World
{
    private object MeasureTradeCare(int years)
    {
        var routes = new HashSet<(Cell Home, Cell Stop)>();
        Dictionary<int, (Cell Home, Cell Tree)> loads = [];
        int storedAtHome = 0, neighborMeals = 0;
        int departures = 0, waits = 0;
        int exchanges = 0, caregiverSales = 0, returnsWithPole = 0, repeatTrips = 0, misses = 0, refusals = 0;
        long dependentHours = 0, hungryDependentHours = 0;
        int dependentStarvations = 0, feedings = 0;

        // Prime the withdrawal indexes before discarding past hours.
        _ = BoatMaterials;
        _ = Fish;
        while (tick < years * Year)
        {
            events.Clear();
            Advance();
            foreach (var e in events)
            {
                switch (e.Code)
                {
                    case Act.PackedCaravan when people[e.PersonId].Trek is { Caravan.Trade: not null } trek &&
                        trek.Since == tick:
                        departures++;
                        break;
                    case Act.WaitedForTrade: waits++; break;
                    case Act.ExchangedGoods: exchanges++; break;
                    case Act.MissedTrade: misses++; break;
                    // Local barter uses the same actions. Both parties report a refusal.
                    case Act.NoDeal when e.Exchange?.BuyerId == e.PersonId &&
                        people[e.PersonId].Trek?.Caravan?.Trade != null:
                        refusals++;
                        break;
                    case Act.Sold when people[e.Exchange!.BuyerId].Trek?.Caravan?.Trade != null &&
                        ChildOf(e.PersonId, tick) != null:
                        caregiverSales++;
                        break;
                    case Act.ReturnedFromTrade when people[e.PersonId].TimberFrom is Cell tree:
                        returnsWithPole++;
                        var road = people[e.PersonId].Road!;
                        loads[e.PersonId] = (e.CampSite!.Value, tree);
                        if (!routes.Add((e.CampSite!.Value, road.Course[road.Stop!.Index]))) repeatTrips++;
                        break;
                    // The origin may be a ruin by the time the buyer gets back.
                    case Act.StoredPole or Act.Supply when loads.Remove(e.PersonId, out var load):
                        if (e.Code == Act.StoredPole && e.CampSite == load.Home && e.Tree == load.Tree)
                            storedAtHome++;
                        break;
                    case Act.ReceivedNeighborShare: neighborMeals++; break;
                    case Act.Starved when Dependent(people[e.PersonId], tick): dependentStarvations++; break;
                    case Act.Feed: feedings++; break;
                }
            }
            foreach (var p in people)
            {
                if (p.Dead || !Dependent(p, tick)) continue;
                dependentHours++;
                if (p.Hunger >= Hungry) hungryDependentHours++;
            }
        }
        if (returnsWithPole > exchanges || caregiverSales > exchanges || waits > departures ||
            exchanges + misses + refusals > departures)
            throw new InvalidDataException($"Inconsistent trade counts on {rules.Label()} seed {seed}.");
        return new
        {
            seed,
            rules = rules.Label(),
            years = tick / Year,
            departures,
            waits,
            exchanges,
            caregiverSales,
            returnsWithPole,
            repeatTrips,
            storedAtHome,
            neighborMeals,
            misses,
            refusals,
            dependentHours,
            hungryDependentHours,
            dependentStarvations,
            feedings
        };
    }
}
