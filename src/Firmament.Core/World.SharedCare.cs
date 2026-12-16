namespace Firmament.Core;

public record Caregiver(int PersonId, int Since);

public sealed partial class World
{
    private const string TakeIn = "Took in child";
    private const string NewCare = "New caregiver";

    private static bool Adult(Person p, int hour) => hour - p.BornAt >= 18 * Frontier.HoursPerYear;

    private static string PickUp(Person child, Cell site) =>
        $"Found {child.Name} alone at ({site.X}, {site.Y}). Spent this hour picking them up. I'll share my meals.";

    private static string InCareOf(Person previous, Person adult) =>
        $"{previous.Name} died. {adult.Name} took me in.";

    // Reach one cell before either person moves. Birth order breaks ties
    // between equally close adults and between children needing the same help.
    private void ArrangeCare()
    {
        foreach (var child in people)
        {
            if (child.Dead || !Dependent(child, tick)) continue;
            var previous = people[CarerId(child)];
            if (!previous.Dead) continue;
            var adult = people.Where(p => p.At.Distance(child.At, Wraps) <= 1 &&
                Adult(p, tick) && HasSpareHour(p) && ChildOf(p.Id, tick) == null)
                .MinBy(p => p.At.Distance(child.At, Wraps));
            if (adult == null) continue;

            people[child.Id] = child with { Caregiver = new(adult.Id, tick) };
            people[adult.Id] = SetGoal(adult, TakeIn, PickUp(child, child.At));
            Record(child, NewCare, InCareOf(previous, adult), null);
        }
    }

    // Rebuild each relationship as the two accounts appear in the journal.
    // Earlier meals and lessons still belong to the previous caregiver.
    private void RestoreCare(Incident? pickup, Incident entry, Goal[] goals)
    {
        var child = people[entry.PersonId];
        if (!Frontier.HasSharedCare(rules) || pickup == null || pickup.Tick != entry.Tick ||
            entry.Kind != NewCare || !Dependent(child, entry.Tick) || entry.Tick == child.BornAt)
            throw new InvalidDataException($"Unpaired care record at hour {entry.Tick}.");

        var previous = people[CarerId(child)];
        var adult = people[pickup.PersonId];
        if (goals[previous.Id].Action != Died || !Adult(adult, entry.Tick) || ChildOf(adult.Id, entry.Tick) != null ||
            pickup != new Incident(entry.Tick, adult.Id, TakeIn, PickUp(child, previous.At)) ||
            entry != new Incident(entry.Tick, child.Id, NewCare, InCareOf(previous, adult)))
            throw new InvalidDataException($"Invalid caregiver for {child.Name} at hour {entry.Tick}.");
        people[child.Id] = child with { Caregiver = new(adult.Id, entry.Tick) };
    }
}
