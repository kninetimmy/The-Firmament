namespace Firmament.Core;

// Call after Advance in a disposable copy of TimberStudy. Keep stdout for collect.mjs.
public sealed partial class World
{
    private SeaCrossing? supply;

    private void TraceSupply()
    {
        foreach (var e in events)
        {
            if (e.Code == Act.ProvisionedShip)
            {
                if (supply != null || people[e.PersonId].Crossing is not { SupplyShore: { } target } ship ||
                    ship.LeaderId != e.PersonId || ship.Since != tick)
                    throw new InvalidDataException($"Unexpected supply crew on {seed} at H{tick}.");
                supply = ship;
                Console.Error.WriteLine($"{seed} {rules.Label()} H{tick} {ship.LeaderId}+{ship.MateId} " +
                    $"{BoatPoint(ship.Launch)} to {BoatPoint(target)}");
            }
            if (e.Code is Act.LoadedShip or Act.DriedCargo or Act.LostShipment or Act.SuppliedPort)
                throw new InvalidDataException($"Unexpected cargo on {seed} at H{tick}: {e.Code}.");

            if (supply is not { SupplyShore: { } shore } run ||
                e.PersonId != run.LeaderId && e.PersonId != run.MateId) continue;
            var p = people[e.PersonId];
            if (e.Code is Act.ProvisionedShip or Act.BoardedShip or Act.SeaMeal or Act.MadeLandfall or
                Act.CheckedCargo or Act.NoSurplus or Act.ReturnedShip ||
                e.Code is Act.Sailed or Act.CrewRest && p.Crossing?.Returning == true && p.At.Distance(shore, Wraps) <= SailingSpeed)
                Console.Error.WriteLine($"H{tick} {p.Id} {p.Name} {e.Code} {e.Detail}");
        }

        if (supply is not { SupplyShore: { } source } trip) return;
        var leader = people[trip.LeaderId];
        var mate = people[trip.MateId];
        if (leader.Cargo != null || mate.Cargo != null)
            throw new InvalidDataException($"Expected an empty hold on {seed} at H{tick}.");

        // Look from the charted cell, not the ship, even on the last water step.
        if (leader.At.Distance(source, Wraps) <= 1)
        {
            foreach (int id in VisiblePatches(source, stackalloc int[5]))
            {
                var fruit = patches[id];
                Console.Error.WriteLine($"H{tick} #{id} {fruit.Name} {fruit.Portions}/{fruit.Capacity}");
                foreach (var e in events)
                    if (e.PatchId == id && e.Code is Act.Ate or Act.Offer or Act.SavedShare or Act.Feed or Act.Gave)
                        Console.Error.WriteLine($"  {e.PersonId} {people[e.PersonId].Name} {e.Code} {e.Detail}");
            }
        }

        if (leader.Crossing != null) return;
        if (leader.At != trip.Launch || mate.At != trip.Launch || mate.Crossing != null ||
            leader.Goal.Code != Act.ReturnedShip || mate.Goal.Code != Act.ReturnedShip)
            throw new InvalidDataException($"Missing crew on {seed} at H{tick}.");
        foreach (var site in frontier!.Neighbors(trip.Launch).Prepend(trip.Launch))
            if (FindCamp(site) is { } camp)
                Console.Error.WriteLine($"H{tick} {BoatPoint(site)} covered={camp.Shelter?.Covered == true} " +
                    $"ruin={camp.IsRuin(tick)} shelf={camp.Reserve?.Length ?? 0}/{ReserveCapacity}");
        supply = null;
    }
}
