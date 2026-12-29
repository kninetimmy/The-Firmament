using System.Text.Json.Serialization;

namespace Firmament.Core;

// The last fuel count is historical: wood can arrive after the ashes cool.
public record Hearth(int PlotId, int LitAt, int OutAt, int? WoodAtBurnout = null)
{
    // PlotId identifies the home plot at ignition, even after a change of resident.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? CampSite { get; init; }
}

public sealed partial class World
{
    private const int BurnHours = 4;
    private readonly Hearth? lightning;
    // Index zero is the original strike. A relit site gets a new journal identity.
    private readonly List<Hearth> fires = [];
    // Keep the journal IDs, but skip the cold prefix when looking for heat.
    private int firstWarm;

    public static bool IsFireEvent(Act kind) =>
        kind is Act.SawFire or Act.Tended or Act.TookEmber or Act.Carrying or Act.Kindled or Act.LostEmber or
            Act.Cooled or Act.FiredPot or Act.LitHearth or Act.LearnedFiring;

    // One strike in the first three days. Neither attendance nor the state
    // of construction influences where or when the fallen limb catches.
    private static Hearth Strike(Frontier land, int plots)
    {
        int plot = land.Sample(0, 0, 34) % plots;
        int hour = 1 + land.Sample(0, 0, 35) % 72;
        return new(plot, hour, hour + BurnHours);
    }

    private Cell FireSite(Hearth hearth) => hearth.CampSite ?? people[hearth.PlotId].Home;

    private ShelterPlot Fuel(Hearth hearth) => hearth.CampSite is { } site
        ? camps.Single(c => c.Site == site).Shelter! : shelters![hearth.PlotId];

    // Shared construction, timber deliveries and fires compete for the same bed.
    private ShelterPlot? AvailableBough(Hearth hearth, int hour)
    {
        var bed = Fuel(hearth);
        if (bed.Branches == 0) return null;
        if (hearth.CampSite != null)
        {
            int index = camps.FindIndex(c => c.Site == bed.Site);
            if (camps[index].IsRuin(hour) || campWork.ContainsKey(index)) return null;
        }
        return bed;
    }

    private void SpendBough(Hearth hearth, ShelterPlot bed, int hour, bool restoring)
    {
        var after = bed with { Branches = bed.Branches - 1 };
        if (hearth.CampSite == null) shelters![hearth.PlotId] = after;
        else
        {
            int index = camps.FindIndex(c => c.Site == bed.Site);
            campWork.Add(index, after);
            // During restore there is no end-of-hour VisitCamps pass.
            if (restoring) camps[index] = camps[index].Use(hour) with { Shelter = after };
        }
    }

    private void AdvanceFire(int hour)
    {
        if (lightning == null || hour < lightning.LitAt) return;
        if (fires.Count == 0) fires.Add(lightning);
        for (int i = firstWarm; i < fires.Count; i++)
        {
            var fire = fires[i];
            if (hour >= fire.OutAt && fire.WoodAtBurnout == null)
                fires[i] = fire with { WoodAtBurnout = Fuel(fire).Branches };
            if (i == firstWarm && hour >= fire.OutAt) firstWarm++;
        }
    }

    private int NearbyFire(Person p)
    {
        // Lightning precedes decisions. A neighbour's new flame is visible next hour.
        for (int i = firstWarm; i < fires.Count; i++)
        {
            var fire = fires[i];
            if (tick < fire.OutAt && (i == 0 || fire.LitAt < tick) &&
                p.At.Distance(FireSite(fire), Wraps) <= 1) return i;
        }
        return -1;
    }

    private string Sighting(int index)
    {
        var site = FireSite(fires[index]);
        string source = index == 0 ? "A fallen limb" : "A bough beside the bed";
        return $"{source} is burning at ({site.X}, {site.Y}). The smaller twigs catch as the flame reaches them.";
    }

    private Incident? NoticeFire(Person p)
    {
        if (p.SawFireAt != null || p.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof) return null;
        int index = NearbyFire(p);
        return index < 0 ? null : FireRecord(p, Act.SawFire, Sighting(index), index);
    }

    private Incident FireRecord(Person p, Act kind, string detail, int index) =>
        new(tick, p.Id, kind, detail) { FireId = rules.HasEmbers ? index : null };

    private Person FireGoal(Person p, Act kind, string detail, int index)
    {
        events.Add(FireRecord(p, kind, detail, index));
        return p with { Goal = new(kind, detail, tick) };
    }

    private static string Tending(ShelterPlot bed, int until) =>
        $"The flame was low at ({bed.Site.X}, {bed.Site.Y}). Spent an hour adding a fallen bough. " +
        $"{bed.Branches - 1} left here for shelter. Enough fuel until hour {until}.";

    // The first bough restores the flame, so a second keeper won't spend one.
    private ShelterPlot? FuelForFire(Person p, int index, int hour)
    {
        var fire = fires[index];
        if (fire.OutAt - hour is not (1 or 2) || !Adult(p, hour) ||
            p.SawFireAt is not int seen || seen >= hour) return null;
        return AvailableBough(fire, hour);
    }

    private string AddFuel(int index, ShelterPlot bed, int hour, bool restoring = false)
    {
        var fire = fires[index];
        SpendBough(fire, bed, hour, restoring);
        fires[index] = fire with { OutAt = fire.OutAt + BurnHours };
        return Tending(bed, fires[index].OutAt);
    }

    private Decision? ChooseFireWork(Person p)
    {
        if (p.TimberFrom != null || p.Fatigue >= Tired || p.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof) return null;
        int index = NearbyFire(p);
        if (index < 0) return rules.HasHouseholdCrafts ? WinterHearth(p) : null;
        if (rules.HasEmbers && p.At != (p.Base?.Site ?? Residence(p)) && AvailableEmber(p, index, tick) is { } ember)
            return () =>
            {
                TakeEmber(ember);
                return (FireGoal(p with { Ember = ember }, Act.TookEmber, Taking(ember), index), null);
            };
        if (FuelForFire(p, index, tick) is not { } bed) return null;
        return () => (FireGoal(p, Act.Tended, AddFuel(index, bed, tick), index), null);
    }

    private void RestoreFire(Incident e, int savedHour, CampBase? residence)
    {
        var p = people[e.PersonId] with { Base = residence };
        InvalidDataException Error() => new($"Invalid fire record for {p.Name} at hour {e.Tick}.");
        int index = e.FireId ?? 0;
        if (rules.HasEmbers != e.FireId.HasValue || index < 0 || index >= fires.Count ||
            e.PatchId != null || e.CampSite != null || e.Tree != null || e.MealPartnerId != null ||
            e.RiverStep != null) throw Error();
        var fire = fires[index];
        if (e.Tick >= fire.OutAt || index > 0 && fire.LitAt >= e.Tick) throw Error();
        var site = FireSite(fire);
        if (e.Code == Act.SawFire)
        {
            if (p.SawFireAt != null || e.Detail != Sighting(index) ||
                e.Tick == savedHour && p.At.Distance(site, Wraps) > 2) throw Error();
            people[p.Id] = people[p.Id] with { SawFireAt = e.Tick };
            return;
        }
        if (p.Ember != null || e.Tick == savedHour && (p.At.Distance(site, Wraps) > 1 || p.Goal.Code != e.Code))
            throw Error();
        if (e.Code == Act.TookEmber)
        {
            if (!rules.HasEmbers || AvailableEmber(p, index, e.Tick) is not { } ember ||
                e.Detail != Taking(ember) || e.Tick == savedHour && p.At == ember.Destination) throw Error();
            TakeEmber(ember);
            people[p.Id] = people[p.Id] with { Ember = ember };
        }
        else if (e.Code != Act.Tended || FuelForFire(p, index, e.Tick) is not { } bed ||
            e.Detail != AddFuel(index, bed, e.Tick, restoring: true)) throw Error();
    }
}
