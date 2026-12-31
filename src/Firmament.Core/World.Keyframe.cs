namespace Firmament.Core;

public partial record Snapshot
{
    // Only a keyframe carries this. It never reaches a save projection or an observer response.
    internal World.BoatWithdrawals? Withdrawals { get; init; }
}

public sealed partial class World
{
    // For the checkpoint writer only. The simulation replaces people, camps,
    // plots and their arrays instead of editing them, so holding the references
    // keeps this hour still while the clock moves on. Unlike Observe, these are
    // the living world's own arrays. Never hand them to an observer.
    internal Snapshot CaptureKeyframe() => new(rules.Label(), seed, tick, terrain, [.. patches], [.. people], Journal())
    {
        PopulationLimit = populationLimit,
        Excavations = rules.HasCopper ? [.. workings.Select(pair => new Excavation(pair.Key, pair.Value.Taken))] : null,
        Ecology = biosphere?.Capture(),
        Footpaths = CaptureFootpaths(),
        NewAges = rules.HasAges ? [.. newAges] : null,
        CampRows = rules.HasCamps ? camps.ToArray() : null,
        Shelters = shelters?.ToArray(),
        Fire = fires.FirstOrDefault(),
        Kindled = fires.Count > 1 ? [.. fires.Skip(1)] : null,
        Fellings = rules.HasTimberRules ? [.. fellings] : null,
        // Ask through the properties: a missing index means "not built yet", never "nothing taken".
        Withdrawals = rules.HasBoats ? new([.. BoatMaterials], [.. Fish]) : null
    };

    // Reads new incidents before paging moves them to disk.
    internal void VisitSince(long start, Action<Incident> visit)
    {
        foreach (var e in PagedJournal.Since(Journal(), start)) visit(e);
    }
}
