using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record HullCaulking(int WorkerId, int Tick);
public sealed record PassageLog(int WorkerId, int Tick);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PassageLog? PassageLog { get; init; }
}

public sealed partial class World
{
    // Only an idle yard can do the crew's seam work in advance. A ship
    // that already has a crew and provisions leaves without waiting.
    private Freighter? HullToCaulk(Camp camp, Person worker) =>
        camp.Freighter is { Hull: { } hull, Caulking: null } frame &&
        camp.Origin?.ReturnHeading != null && hull.FittedAt < tick && !RoofDue(camp.Shelter!) &&
        (worker.Id == hull.FitterId || KnowsPractice(worker, Act.CaulkedHull)) ? frame : null;

    private bool TryCaulkHull(int index, Camp camp, Person worker)
    {
        var frame = HullToCaulk(camp, worker);
        if (frame?.Hull is not { } hull || FreightTimber(index) is not { } wood) return false;
        camps[index] = camps[index] with { Freighter = frame with { Caulking = new(worker.Id, tick) } };
        FinishPractice(index, worker, Act.CaulkedHull,
            $"The hull fitted at hour {hull.FittedAt} is still here. {wood} I spent an hour packing the seams " +
            "with bark fiber. The crew will have one less hour of fitting to do.");
        return true;
    }

    // A founding voyage includes clearing the landing. Doubling it can
    // make even a shelf filled this hour look empty on every return.
    private long? LoggedReturnHours(BranchOrigin chart)
    {
        long hours = 2L * (chart.SettledAt - chart.DepartedAt);
        return rules.HasPassageEstimates && hours >= Provision.DriedHours ? null : hours;
    }

    private bool TryMeasurePassage(int index, Camp camp, Person worker)
    {
        if (camp.Origin is not { ReturnHeading: not null } chart || camp.LastClearance != null ||
            camp.PassageLog != null || chart.SettledAt >= tick ||
            worker.Id != chart.LeaderId && worker.Id != chart.PartnerId && !KnowsPractice(worker, Act.MeasuredPassage))
            return false;
        int hours = chart.SettledAt - chart.DepartedAt;
        camps[index] = camp with { PassageLog = new(worker.Id, tick) };
        string estimate = LoggedReturnHours(chart) is long allowance
            ? $"I'll allow at least {allowance} hours for a return trip."
            : "No fruit would still be good after twice that long. I'll use the distance instead.";
        FinishPractice(index, worker, Act.MeasuredPassage,
            $"I spent an hour marking the chart. From departure at hour {chart.DepartedAt} to settlement at " +
            $"hour {chart.SettledAt} took {hours} hours. {estimate} That first journey included clearing the landing.");
        return true;
    }

    private static void ValidatePortCraft(Snapshot state)
    {
        bool Experienced(int id, int hour, Act method) =>
            (uint)id < state.People.Length && state.People[id] is { } worker &&
            (!worker.Dead || worker.Goal.Since > hour) &&
            PracticeOf(worker, method)?.FirstUse is int first && first <= hour;
        foreach (var camp in state.CampRows ?? [])
        {
            if (camp?.PassageLog is { } log &&
                (camp.Origin is not { ReturnHeading: not null } origin || origin.DepartedAt >= origin.SettledAt ||
                log.Tick <= origin.SettledAt || log.Tick > state.Tick ||
                !Experienced(log.WorkerId, log.Tick, Act.MeasuredPassage)))
                throw new InvalidDataException($"Invalid passage log at hour {log.Tick}.");
            if (camp?.Freighter is { Caulking: { } seam } frame &&
                (frame.Hull == null || seam.Tick <= frame.Hull.FittedAt || seam.Tick > state.Tick ||
                !Experienced(seam.WorkerId, seam.Tick, Act.CaulkedHull)))
                throw new InvalidDataException($"Invalid hull caulking at hour {seam.Tick}.");
        }
        foreach (var p in state.People)
        {
            ValidateCrossingMemory(p, state);
            if (p.Crossing is { Caulking: { } seam } ship &&
                (ship.SupplyShore == null || seam.Tick >= ship.Since || ship.Since > state.Tick ||
                !Experienced(seam.WorkerId, seam.Tick, Act.CaulkedHull)))
                throw new InvalidDataException($"Invalid voyage with a sealed hull at hour {seam.Tick}.");
        }
    }
}
