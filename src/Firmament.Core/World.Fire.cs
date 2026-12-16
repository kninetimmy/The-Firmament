namespace Firmament.Core;

// The last fuel count is historical: wood can arrive after the ashes cool.
public record Hearth(int PlotId, int LitAt, int OutAt, int? WoodAtBurnout = null);

public sealed partial class World
{
    private const string SawFire = "Saw fire";
    private const string Tended = "Tended fire";
    private const int BurnHours = 4;
    private readonly Hearth? lightning;
    private Hearth? fire;

    // One strike in the first three days. Neither attendance nor the state
    // of construction influences where or when the fallen limb catches.
    private static Hearth Strike(Frontier land, int plots)
    {
        int plot = land.Sample(0, 0, 34) % plots;
        int hour = 1 + land.Sample(0, 0, 35) % 72;
        return new(plot, hour, hour + BurnHours);
    }

    private void AdvanceFire(int hour)
    {
        if (lightning == null || hour < lightning.LitAt) return;
        fire ??= lightning;
        if (hour >= fire.OutAt && fire.WoodAtBurnout == null)
            fire = fire with { WoodAtBurnout = shelters![fire.PlotId].Branches };
    }

    private static string Sighting(Cell site) =>
        $"A fallen limb is burning at ({site.X}, {site.Y}). The smaller twigs catch as the flame reaches them.";

    private Person NoticeFire(Person p)
    {
        if (fire == null || tick >= fire.OutAt || p.SawFireAt != null || p.Goal.Action is "Resting" or Sleep)
            return p;
        var site = shelters![fire.PlotId].Site;
        if (p.At.Distance(site, Wraps) > 1) return p;
        Record(p, SawFire, Sighting(site), null);
        return p with { SawFireAt = tick };
    }

    private static string Tending(ShelterPlot bed, int until) =>
        $"The flame was low at ({bed.Site.X}, {bed.Site.Y}). Spent an hour adding a fallen bough. " +
        $"{bed.Branches - 1} left here for shelter. Enough fuel until hour {until}.";

    // Both the living world and the journal draw from the same loose wood.
    // The first bough restores the flame, so a second keeper won't spend one.
    private string? AddFuel(Person p, int hour)
    {
        if (fire == null || fire.OutAt - hour is not (1 or 2) || !Adult(p, hour) ||
            p.SawFireAt is not int seen || seen >= hour) return null;
        var bed = shelters![fire.PlotId];
        if (bed.Branches == 0) return null;
        shelters[fire.PlotId] = bed with { Branches = bed.Branches - 1 };
        fire = fire with { OutAt = fire.OutAt + BurnHours };
        return Tending(bed, fire.OutAt);
    }

    private Person? TendFire(Person p)
    {
        if (fire == null || tick >= fire.OutAt || p.TimberFrom != null || p.Fatigue >= Tired ||
            p.Goal.Action is "Resting" or Sleep || p.At.Distance(shelters![fire.PlotId].Site, Wraps) > 1)
            return null;
        return AddFuel(p, tick) is { } detail ? SetGoal(p, Tended, detail) : null;
    }

    private void RestoreFire(Incident e, int savedHour)
    {
        var p = people[e.PersonId];
        InvalidDataException Error() => new($"Invalid fire record for {p.Name} at hour {e.Tick}.");
        if (fire == null || e.Tick >= fire.OutAt || e.PatchId != null || e.CampSite != null ||
            e.Tree != null || e.MealPartnerId != null) throw Error();
        var site = shelters![fire.PlotId].Site;
        if (e.Kind == SawFire)
        {
            if (p.SawFireAt != null || e.Detail != Sighting(site) ||
                e.Tick == savedHour && p.At.Distance(site, Wraps) > 2) throw Error();
            people[p.Id] = p with { SawFireAt = e.Tick };
        }
        else if (e.Detail != AddFuel(p, e.Tick) ||
            e.Tick == savedHour && (p.At.Distance(site, Wraps) > 1 || p.Goal.Action != Tended)) throw Error();
    }
}
