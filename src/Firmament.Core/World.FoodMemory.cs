namespace Firmament.Core;

public sealed record FoodMemoryComparison(int PreviousTrip, Sighting Earlier, Sighting Latest, int AlternativePatchId);
public sealed record FoodMemoryReport(FoodMemoryComparison? Comparison, string? Reason);

public sealed partial class World
{
    // Run the decision in a disposable replay. The older count belongs to
    // this person's previous destination, never to the observer's inventory.
    public static FoodMemoryReport CompareFoodMemory(Snapshot published, int personId, int hour,
        CancellationToken cancellation = default)
    {
        if (hour < 1 || hour > published.Tick) throw new ArgumentOutOfRangeException(nameof(hour));
        if (personId < 0 || personId >= published.People.Length)
            throw new ArgumentOutOfRangeException(nameof(personId));

        var trips = published.Events.TakeWhile(e => e.Tick <= hour)
            .Where(e => e.PersonId == personId && e.PatchId is int id &&
                e.Kind == $"Seeking {published.Patches[id].Name}")
            .TakeLast(2).ToArray();
        if (trips.Length == 0 || trips[^1].Tick != hour)
            return new(null, "No walk toward remembered fruit began at this hour.");
        if (trips.Length == 1)
            return new(null, "This was the first walk toward remembered fruit. There is no earlier walk to compare.");

        int patchId = trips[0].PatchId!.Value;
        Sighting? earlier = null;
        var trial = Replay(published, hour - 1, cancellation, (trips[0].Tick, people =>
            earlier = people[personId].Memory.FirstOrDefault(m => m.PatchId == patchId)));
        var person = trial.people[personId];
        int index = Array.FindIndex(person.Memory, m => m.PatchId == patchId);
        if (earlier == null || index < 0) throw new InvalidDataException("Missing sighting for the previous walk.");
        var latest = person.Memory[index];
        // A fresh observation at the start of the hour overrides any memory.
        var patch = trial.patches[patchId];
        if (person.At.Distance(patch.Site, trial.Wraps) <= 1)
            return new(null, $"{person.Name} could see {patch.Name} before setting out. A fresh count replaced the remembered one.");
        if (earlier.Portions == latest.Portions)
            return new(null, $"The remembered count at {patch.Name} was the same for both walks.");

        person.Memory[index] = latest with { Portions = earlier.Portions };
        trial.Advance();
        var alternative = trial.people[personId].Goal;
        if (alternative.PatchId is not int target || alternative.Action != $"Seeking {trial.patches[target].Name}")
            return new(null, "With the earlier count, the decision led to no walk toward remembered fruit.");
        return new(new(trips[0].Tick, earlier, latest, target), null);
    }
}
