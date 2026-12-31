namespace Firmament.Core;

public sealed partial class World
{
    // A second supply of shore wood buys carrying capacity. Filling the
    // casks keeps both hands at the launch for another half day.
    private const int CaskHours = 12;
    private const int CaskLoad = 8;
    private const int SailingSpeed = 4;
    private readonly HashSet<int> catchesThisHour = [];

    private Cell? CaskTimber(Cell launch, Cell? except = null)
    {
        foreach (var site in frontier!.Neighbors(launch))
            if (site != except && frontier.Terrain(site) == 'b' && BoatStockReady(BoatMaterials, site, ShoreRecoveryHours)) return site;
        return null;
    }

    private void FitCasks(Person leader, Person mate, SeaCrossing ship)
    {
        if (CaskTimber(ship.Launch) is { } site)
        {
            BoatMaterials[site] = tick;
            var vessel = ship with { OceanRig = true };
            people[leader.Id] = leader with { Crossing = vessel };
            people[mate.Id] = mate with { Crossing = vessel };
            events.Add(new(tick, leader.Id, Act.FittedCasks,
                $"We can sail open water. Took extra driftwood at {BoatPoint(site)} for a larger rig and casks. " +
                (ship.SupplyShore != null ? "We can bring supplies back." :
                    KnowsSowing(leader) ? "We'll keep planting seed dry for two years." : "We can carry more drinking water."),
                ship.Food.PatchId)
            { RiverStep = site });
        }
    }

    // A catch belongs to one crew, even when another boat fishes here in
    // the same hour. The second sailor eats from the first sailor's catch.
    private Person? FishAtSea(Person p, SeaCrossing ship)
    {
        if (!catchesThisHour.Contains(ship.LeaderId))
        {
            if (frontier!.Terrain(p.At) is not ('o' or 'O') ||
                frontier.Sample(p.At.X, p.At.Y, unchecked(714 + tick)) >= 144 + 28 * people[ship.LeaderId].Seamanship ||
                !BoatStockReady(Fish, p.At, FishRecoveryHours)) return null;
            Fish[p.At] = tick;
            catchesThisHour.Add(ship.LeaderId);
            events.Add(new(tick, p.Id, Act.Fished, $"Caught a fish at {BoatPoint(p.At)} for the crew.")
            {
                RiverStep = p.At
            });
        }
        int hunger = Math.Max(0, p.Hunger - MealSize / 4);
        return BoatGoal(p with { Hunger = hunger }, Act.SharedCatch,
            $"Ate half the catch. Hunger fell from {p.Hunger} to {hunger}.", p.At);
    }

    private bool MustReturn(SeaCrossing ship, int distance, int hunger, int thirst)
    {
        // Budget the reverse bearing, plus half again for rest, fishing
        // and weather. A calm outward trip is no promise of a calm return.
        int hours = (distance + SailingSpeed - 1) / SailingSpeed;
        int reserve = hours + hours / 2 + 12;
        return thirst + reserve * HourlyThirst('o') >= Thirsty + ship.Drinks * (Thirsty - 6) ||
            hunger >= MealSize + 10 || tick + (long)reserve >= ship.Since + 2L * Frontier.HoursPerYear;
    }

    private Cell SailReach(SeaCrossing ship, int bearing, Cell first)
    {
        // Inspect each successive cell from the last one reached. A one-cell
        // island, river mouth or launch can never be skipped by a fast sail.
        var at = first;
        int speed = ship.Damaged ? 2 : SailingSpeed;
        for (int step = 1; step < speed; step++)
        {
            var next = Valley.Neighbors(at, Wraps)[bearing];
            if (next == ship.Launch || !Frontier.Contains(next, Wraps) ||
                frontier!.Terrain(next) is not ('o' or 'O')) break;
            at = next;
        }
        return at;
    }
}
