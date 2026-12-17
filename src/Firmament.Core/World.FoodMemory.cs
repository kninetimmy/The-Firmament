namespace Firmament.Core;

public sealed record FoodMemoryComparison(int PreviousTrip, Sighting Earlier, Sighting Latest, int AlternativePatchId);

public sealed partial class World
{
    // Run the decision in a disposable replay. The older count belongs to
    // this person's previous destination, never to the observer's inventory.
    public static FoodMemoryComparison? CompareFoodMemory(Snapshot published, int personId, int hour,
        CancellationToken cancellation = default)
    {
        if (hour < 1 || hour > published.Tick) throw new ArgumentOutOfRangeException(nameof(hour));
        if (personId < 0 || personId >= published.People.Length)
            throw new ArgumentOutOfRangeException(nameof(personId));

        var trips = published.Events.TakeWhile(e => e.Tick <= hour)
            .Where(e => e.PersonId == personId && e.PatchId is int id &&
                e.Kind == $"Seeking {published.Patches[id].Name}")
            .TakeLast(2).ToArray();
        if (trips.Length < 2 || trips[1].Tick != hour) return null;

        int patchId = trips[0].PatchId!.Value;
        Sighting? earlier = null;
        var trial = Replay(published, hour - 1, cancellation, (tick, people) =>
        {
            if (tick == trips[0].Tick)
                earlier = people[personId].Memory.FirstOrDefault(m => m.PatchId == patchId);
        });
        var person = trial.people[personId];
        int index = Array.FindIndex(person.Memory, m => m.PatchId == patchId);
        if (earlier == null || index < 0) throw new InvalidDataException("Missing sighting for the previous walk.");
        var latest = person.Memory[index];
        if (earlier.Portions == latest.Portions) return null;
        // A fresh observation at the start of the hour overrides any memory.
        if (person.At.Distance(trial.patches[patchId].Site, trial.Wraps) <= 1) return null;

        person.Memory[index] = latest with { Portions = earlier.Portions };
        trial.Advance();
        var alternative = trial.people[personId].Goal;
        if (alternative.PatchId is not int target || alternative.Action != $"Seeking {trial.patches[target].Name}")
            return null;
        return new(trips[0].Tick, earlier, latest, target);
    }
}
