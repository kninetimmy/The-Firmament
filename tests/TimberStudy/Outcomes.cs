namespace Firmament.Core;

public sealed partial class World
{
    // Account for each wrap until the first change on its original shelf.
    // A later meal at a granary or in a sealed pot cannot also earn credit here.
    private HashSet<ClayWrap>? activeWraps;
    private long eatenBefore, eatenAfter, expiredWraps, lostRoof, preserved, withdrawn;
    private long cartAttempts, emptyCarts, cartPortions, railLoads, fullRailLoads;
    private readonly HashSet<(Cell Site, int Laid)> usedRails = [];
    private long voyages, fromPorts, commonHarvests, earlyMeals;

    partial void ObserveWrap(ClayWrap wrap) => activeWraps?.Add(wrap);

    partial void ObserveShelfExit(Provision food, bool eaten, bool early)
    {
        if (food.Cooling is not { } wrap || activeWraps?.Remove(wrap) != true) return;
        if (early) earlyMeals++;
        if (food.DriedAt != null) preserved++;
        else if (eaten)
        {
            if (tick < food.FreshFrom + (long)Provision.FreshHours) eatenBefore++;
            else eatenAfter++;
        }
        else if (tick >= food.SpoilsAt) expiredWraps++;
        else lostRoof++;
    }

    partial void ObserveCartLoad(Cell site, int? rails, int count)
    {
        if (activeWraps == null) return;
        cartAttempts++;
        cartPortions += count;
        if (count == 0) emptyCarts++;
        else if (rails is int laid)
        {
            usedRails.Add((site, laid));
            railLoads++;
            if (count == 3) fullRailLoads++;
        }
    }

    private void ObserveOutcomes()
    {
        activeWraps!.RemoveWhere(wrap =>
        {
            var camp = FindCamp(wrap.Site);
            var portion = camp?.Reserve?.FirstOrDefault(s => s.Food.Cooling == wrap);
            if (portion != null && portion.Food.DriedAt == null) return false;
            if (portion != null || camp?.Pot?.Portion?.Food.Cooling == wrap) preserved++;
            else withdrawn++;
            return true;
        });

        // A plan is logged by both hands before the fruit is awarded. Only
        // the leader of a surviving crossing actually spent three portions.
        foreach (var e in events)
        {
            if (e.Code == Act.StockedCamp && people[e.PersonId].Base is { } home && home.PatchId != e.PatchId)
                commonHarvests++;
            if (e.Code != Act.PlannedCrossing ||
                people[e.PersonId].Crossing is not { SupplyShore: null } ship ||
                ship.LeaderId != e.PersonId || ship.Since != tick) continue;
            voyages++;
            if (FindCamp(ship.Launch)?.Origin?.ReturnHeading != null) fromPorts++;
        }
    }

    private object TechnologyOutcomes(Func<Act, long> count)
    {
        int held = activeWraps!.Count;
        if (eatenBefore + eatenAfter + expiredWraps + lostRoof + preserved + withdrawn + held != count(Act.CooledFruit) ||
            cartAttempts != count(Act.HitchedCart) || cartAttempts - emptyCarts != count(Act.HauledFreight) ||
            usedRails.Count > count(Act.LaidWagonway))
            throw new InvalidDataException($"Unbalanced technology census on seed {seed} at H{tick}.");

        var ports = camps.Where(c => c.Origin?.ReturnHeading != null).Select(c => c.Site).ToHashSet();
        var portHomes = people.Where(p => !p.Dead && ports.Contains(p.Base?.Site ?? p.Home))
            .Select(p => p.Base?.Site ?? p.Home).ToArray();
        return new
        {
            cooling = new { eatenBefore, eatenAfter, expired = expiredWraps, lostRoof, preserved, withdrawn, held },
            freight = new
            {
                attempts = cartAttempts,
                deliveries = cartAttempts - emptyCarts,
                empty = emptyCarts,
                portions = cartPortions,
                lanesUsed = usedRails.Count,
                railLoads,
                fullRailLoads
            },
            votes = count(Act.BackedBoundary),
            commonHarvests,
            earlyMeals,
            illnesses = count(Act.FellIll),
            sea = new
            {
                voyages,
                fromPorts,
                provisions = 3 * voyages,
                occupiedPorts = portHomes.Distinct().Count(),
                residents = portHomes.Length,
                fitted = count(Act.FittedHull),
                supplyRuns = count(Act.ProvisionedShip),
                unloads = count(Act.SuppliedPort)
            }
        };
    }
}
