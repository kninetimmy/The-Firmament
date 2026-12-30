using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed partial record Well
{
    internal const string Hole = "hole", Lined = "lined", Maintained = "maintained", Silted = "silted";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Stage { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ChangedAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StoneAt { get; init; }

    internal long Deadline => (long)(ChangedAt ?? DugAt) + (Stage switch
    {
        Hole => 5 * 24,  // Includes a caravan's four-day wait for its first orchard crop.
        Lined => 7 * 24,
        Maintained => 14 * 24,
        Silted => 7 * 24,
        _ => throw new InvalidOperationException($"No deadline for well stage {Stage}.")
    });
}

public sealed record WaterHole(Cell Site, long Until);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<WaterHole> WaterHoles { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<Cell> DryDigs { get; init; }
}

public sealed partial class World
{
    private string WellName(Cell site) =>
        rules.HasWellLifecycle && FindCamp(site)?.Well?.Stage == Well.Hole ? "watering hole" : "well";

    private void AgeWells()
    {
        int firstRemoved = camps.Count;
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Well is not { } well || tick < well.Deadline) continue;
            bool silted = well.Stage is Well.Lined or Well.Maintained;
            var kind = silted ? Act.SiltedWell : Act.CollapsedWell;
            var place = BoatPoint(camp.Site);
            var why = silted ? $"The well at {place} went without clearing. Silt blocked the water."
                : well.Stage == Well.Hole ? $"Loose banks filled the shallow watering hole at {place}."
                : $"The neglected lining at {place} collapsed into the well.";
            Record(people[well.DiggerId], kind, why, null, camp.Site);
            camps[i] = camp with
            {
                Well = silted
                ? well with { Stage = Well.Silted, ChangedAt = tick }
                : null
            };
            if (!silted && camp.Uses == 0) firstRemoved = Math.Min(firstRemoved, i);
        }
        if (firstRemoved == camps.Count) return;

        // Standalone holes are short-lived. Only camps after the first
        // collapse change row numbers. IndexCamps appends that suffix.
        int indexed = campIndexes.Count;
        for (int i = firstRemoved; i < indexed; i++) campIndexes.Remove(camps[i].Site);
        camps.RemoveAll(c => c.Uses == 0 && c.Well == null);
        nextRoofSurvey = 0;
    }

    private Person ForgetDryWells(Person p, Cell here, ICollection<Incident>? notices = null)
    {
        if (p.KnownWells.IsDefault) return p;
        var known = p.KnownWells;
        var holes = p.WaterHoles;
        foreach (var site in p.KnownWells)
        {
            bool local = here.Distance(site, Wraps) <= 1;
            if (local && WellAt(site)) continue;
            if (!local && (holes.IsDefault || !holes.Any(hole => hole.Site == site && tick >= hole.Until))) continue;
            if (local)
                notices?.Add(new(tick, p.Id, Act.LostWater, $"There is no drinking water left at {BoatPoint(site)}.")
                {
                    CampSite = site
                });
            known = known.Remove(site);
            if (!holes.IsDefault) holes = holes.RemoveAll(hole => hole.Site == site);
        }
        return known == p.KnownWells ? p : p with
        {
            KnownWells = known.IsEmpty ? default : known,
            WaterHoles = holes.IsDefaultOrEmpty ? default : holes
        };
    }

    private Person RememberWaterHole(Person p, Cell site, Well well)
    {
        var holes = p.WaterHoles;
        if (!holes.IsDefault)
        {
            if (well.Stage == Well.Hole && holes.Any(h => h.Site == site && h.Until == well.Deadline)) return p;
            holes = holes.RemoveAll(h => h.Site == site);
        }
        if (well.Stage == Well.Hole)
            holes = holes.IsDefault ? [new(site, well.Deadline)] : holes.Add(new(site, well.Deadline));
        return holes == p.WaterHoles ? p : p with { WaterHoles = holes.IsDefaultOrEmpty ? default : holes };
    }

    private bool CanTryEmergencyWell(Person p, (Cell Step, int Distance)? water, int thirstCost) =>
        (Adult(p, tick) || rules.HasWaterSearch && tick - p.BornAt >= IndependentAge) &&
        Arable(p.At) && CanTryDig(p) &&
        (p.Base?.Site == p.At && (water == null || water.Value.Distance > MaxWaterWalk) ||
            p.Thirst >= 72 && (water == null || (long)water.Value.Distance * thirstCost > 100 - p.Thirst));

    private Person ReclaimWell(Person p, int index, Well well)
    {
        var camp = camps[index];
        string reason = well.Stage == Well.Silted
            ? $"Spent an hour lifting silt out of the lining at {BoatPoint(camp.Site)}. Water is seeping in again."
            : $"Spent an hour clearing the lining and channel at {BoatPoint(camp.Site)}. The deeper well will stay clear longer.";
        camps[index] = camp with { Well = well with { Stage = Well.Maintained, ChangedAt = tick } };
        return WellLabor(p, Act.TendedWell, reason);
    }

    private Decision? WellWork(Person p)
    {
        if (p.Base?.Site != p.At || p.Fatigue >= Tired || !Adult(p, tick) ||
            p.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof ||
            p.LocalWeather is WeatherKind.Storm or WeatherKind.Hurricane || FreshAtLaunch(p.At) != null)
            return null;
        int index = CampIndex(p.At);
        if (index < 0 || camps[index] is not { Uses: > 0, Well: { } well } || well.ChangedAt == tick) return null;
        if (well.Stage == Well.Silted || well.Stage is Well.Lined or Well.Maintained && well.Deadline - tick <= 3 * 24)
            return () => (ReclaimWell(p, index, well), null);
        if (well.Stage != Well.Hole || well.DugAt == tick || well.StoneAt == tick) return null;
        if (well.StoneAt == null) return () =>
        {
            camps[index] = camps[index] with { Well = well with { StoneAt = tick } };
            return (WellLabor(p, Act.GatheredWellStone,
                $"Spent an hour lifting and sorting lining stones beside the hole at {BoatPoint(p.At)}."), null);
        };

        if (p.TimberFrom is Cell carried) return () =>
            (LineWell(p with { TimberFrom = null }, index, well, carried, "Used the pole I was carrying."), null);
        if (HasSpare(index)) return () =>
        {
            var pole = RemoveSpare(index);
            return (LineWell(p, index, well, pole.Tree, $"Used a spare pole. {Origin(pole)}"), null);
        };
        Cell? leaningStem = null;
        foreach (var site in frontier!.Neighbors(p.At).Prepend(p.At))
        {
            if (!p.AllowsBridgeStep(p.At, site)) continue;
            if (CanCut(p, site, beforeClaims: false))
            {
                if (p.WedgeAt < tick)
                    return () => TryFell(site, tick, p.Id)
                        ? (LineWell(p, index, well, site, $"Cut a stem at {BoatPoint(site)} for the well."), null)
                        : throw new InvalidOperationException($"The well pole at {BoatPoint(site)} was already claimed.");
                if (p.WedgeAt == null && p.Lesson?.Tick < tick) leaningStem ??= site;
            }
            if (frontier.Terrain(site) == 'b' && BoatStockReady(BoatMaterials, site, ShoreRecoveryHours))
                return () =>
                {
                    BoatMaterials[site] = tick;
                    return (LineWell(p, index, well, site, $"Used a piece of driftwood from {BoatPoint(site)}.", driftwood: true), null);
                };
        }
        return leaningStem is Cell stem ? () => (TimberGoal(p with { WedgeAt = tick }, Act.Discover, stem), null) : null;
    }

    private Person LineWell(Person p, int index, Well well, Cell source, string material, bool driftwood = false)
    {
        camps[index] = camps[index] with { Well = well with { Stage = Well.Lined, ChangedAt = tick, StoneAt = null } };
        string detail = $"{material} Fitted the stone gathered at hour {well.StoneAt} and set the pole at {BoatPoint(p.At)}.";
        return WellLabor(p, Act.LinedWell, detail, tree: driftwood ? null : source, shore: driftwood ? source : null);
    }

    private Person WellLabor(Person p, Act action, string detail, Cell? tree = null, Cell? shore = null)
    {
        events.Add(new(tick, p.Id, action, detail) { CampSite = p.At, Tree = tree, RiverStep = shore });
        return p with { Fatigue = Math.Min(100, p.Fatigue + 2), Goal = new(action, detail, tick) };
    }

    private static void ValidateWells(Snapshot saved)
    {
        foreach (var camp in saved.CampRows ?? [])
        {
            if (camp?.Well is not { } well) continue;
            bool valid = saved.Level.HasWellLifecycle
                ? well.DiggerId >= 0 && well.DiggerId < saved.PersonRows.Length && well.DugAt > 0 &&
                    well.DugAt <= saved.Tick && Frontier.Contains(camp.Site, saved.Wraps) && !Frontier.InVale(camp.Site) &&
                    (well.Stage switch
                    {
                        Well.Hole => well.ChangedAt == null &&
                            (well.StoneAt == null || camp.Uses > 0 && well.StoneAt > well.DugAt && well.StoneAt <= saved.Tick),
                        Well.Lined or Well.Maintained or Well.Silted => camp.Uses > 0 && well.StoneAt == null &&
                            well.ChangedAt > well.DugAt && well.ChangedAt <= saved.Tick,
                        _ => false
                    }) && saved.Tick < well.Deadline
                : well.Stage == null && well.ChangedAt == null && well.StoneAt == null;
            if (!valid) throw new InvalidDataException($"Invalid well at {BoatPoint(camp.Site)} at hour {saved.Tick}.");
        }
        foreach (var p in saved.PersonRows)
        {
            if (p == null) continue;
            if (!p.DryDigs.IsDefault && (!saved.Level.HasWellLifecycle || p.DryDigs.IsEmpty ||
                p.DryDigs.Distinct().Count() != p.DryDigs.Length ||
                p.DryDigs.Any(site => !Frontier.Contains(site, saved.Wraps) || Frontier.InVale(site))))
                throw new InvalidDataException($"Invalid dry dig memory for {p.Name} at hour {saved.Tick}.");
            if (p.WaterHoles.IsDefault) continue;
            if (!saved.Level.HasWellLifecycle || p.WaterHoles.IsEmpty || p.KnownWells.IsDefault ||
                p.WaterHoles.Select(h => h?.Site).Distinct().Count() != p.WaterHoles.Length ||
                p.WaterHoles.Any(h => h == null || !Frontier.Contains(h.Site, saved.Wraps) || !p.KnownWells.Contains(h.Site) ||
                    (!p.Dead && h.Until <= saved.Tick) || h.Until > (long)saved.Tick + 5 * 24))
                throw new InvalidDataException($"Invalid watering hole memory for {p.Name} at hour {saved.Tick}.");
        }
    }
}
