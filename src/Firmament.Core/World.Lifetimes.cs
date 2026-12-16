namespace Firmament.Core;

public sealed partial class World
{
    internal const string Died = "Died";
    private const int StrandedLimit = 3 * 24;

    // Founders are already adults. Birth hours precede the first observation;
    // family links put each parent before their child in founding order.
    private void SetBirthHours()
    {
        const int year = Frontier.HoursPerYear;
        foreach (var p in people)
        {
            int Draw(int layer) => frontier!.Sample(p.Home.X, p.Home.Y, layer);
            int born = p.ParentId is int parent
                ? people[parent].BornAt!.Value + (20 + Draw(28) % 10) * year
                : -(49 + Draw(28) % 23) * year - Draw(29) * year / 256;
            people[p.Id] = p with { BornAt = born };
        }
    }

    private string? CauseOfDeath(Person p, Goal previous, int hour)
    {
        int lifespan = 72 + frontier!.Sample(p.Home.X, p.Home.Y, 30) % 13;
        if (hour >= p.BornAt + lifespan * Frontier.HoursPerYear) return "old age";
        return previous.Action == "Out of leads" && hour - previous.Since >= StrandedLimit ? "hunger" : null;
    }

    private static string LastEntry(Person p, int hour, string cause)
    {
        int age = (hour - p.BornAt!.Value) / Frontier.HoursPerYear;
        string detail = $"{p.Name} died of {cause} at ({p.At.X}, {p.At.Y}), aged {age}.";
        return cause == "hunger" ? $"{detail} Too weak to walk since hour {hour - StrandedLimit}." : detail;
    }

    private void EndLives()
    {
        foreach (var p in people)
        {
            if (p.Dead || CauseOfDeath(p, p.Goal, tick) is not { } cause) continue;
            // Keep identity, work, memories and the lesson chain for the observer.
            var record = p with
            {
                Base = null,
                Lead = null,
                Sites = null,
                TimberFrom = null,
                Provision = null,
                Ember = null,
                Expedition = null
            };
            people[p.Id] = SetGoal(record, Died, LastEntry(p, tick, cause));
        }
    }

    private void CheckLifeEvent(Incident e, Goal previous, CampBase?[] bases)
    {
        var person = people[e.PersonId];
        if (person.BornAt == null || previous.Action == Died)
            throw new InvalidDataException($"Invalid life history for {person.Name} at hour {e.Tick}.");
        var cause = CauseOfDeath(person, previous, e.Tick);
        if (cause == null && e.Kind != Died) return;
        if (cause == null || e.Kind != Died || e.PatchId != null || e.CampSite != null ||
            CauseOfDeath(person, previous, e.Tick - 1) != null || person.Lead != null || person.Sites != null ||
            e.Detail != LastEntry(person, e.Tick, cause))
            throw new InvalidDataException($"Invalid death record for {person.Name} at hour {e.Tick}.");
        bases[e.PersonId] = null;
    }
}
