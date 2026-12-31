using Firmament.Core;

namespace Firmament.Host;

internal sealed record PortHistory(Cell Site, BranchOrigin Origin, List<Incident> Events)
{
    // The launch and the open sea have no camp address. Join the navigator's
    // crossing to the landing, then follow the place, whoever lives there.
    internal static PortHistory[] Read(Snapshot state, int through, CancellationToken cancellation)
    {
        var sites = (state.CampRows ?? [])
            .Where(c => c.Origin is { PartnerId: not null } origin && origin.SettledAt <= through &&
                (!state.Level.HasSeaRoutes || origin.ReturnHeading != null))
            .ToDictionary(c => c.Site, c => new PortHistory(c.Site, c.Origin!, []));
        if (sites.Count == 0) return [];
        var voyages = sites.Values.ToLookup(port => port.Origin.LeaderId);
        var foundings = new List<PortHistory>();
        var seen = new HashSet<(Cell, Act)>();
        foreach (var e in state.Events)
        {
            cancellation.ThrowIfCancellationRequested();
            if (e.Tick > through) break;
            if (e.Code is Act.PlannedCrossing or Act.BoardedShip or Act.MadeLandfall or Act.DugWell or Act.PlantedOrchard)
            {
                foreach (var port in voyages[e.PersonId])
                    if (e.Tick >= port.Origin.DepartedAt && e.Tick < port.Origin.SettledAt)
                        port.Events.Add(e);
                continue;
            }
            if (e.Code is not (Act.FoundedPort or Act.ChartedPassage or Act.BeyondFoodRange or Act.CarriedCustom or
                Act.LaidRoof or Act.OrchardFruited or Act.Elected or Act.MarkedTally or Act.Born or Act.LedParty or
                Act.PlannedSupplyRun or Act.SuppliedPort or Act.LostShipment or Act.ClearedRuin)) continue;
            if (e.CampSite is not Cell site || !sites.TryGetValue(site, out var chapter) ||
                e.Tick < chapter.Origin.SettledAt) continue;
            if (e.Code == Act.FoundedPort)
            {
                // Before return charts, an overland pair had the same origin fields.
                if (e.Tick != chapter.Origin.SettledAt || e.PersonId != chapter.Origin.LeaderId) continue;
                foundings.Add(chapter);
            }
            if (seen.Add((site, e.Code))) chapter.Events.Add(e);
        }
        return [.. foundings];
    }
}
