namespace Firmament.Core;

public sealed class World
{
    public const int DemoSeed = 1407;
    public const int Hungry = 40;
    private readonly int seed;
    private readonly string[] terrain;
    private readonly Patch[] patches;
    private readonly Person[] people;
    private readonly List<Incident> events = [];
    private int tick;

    public World(int seed = DemoSeed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        this.seed = seed;
        terrain = Valley.Landscape(seed);
        patches = Valley.Food(seed);
        people = Valley.Founders(patches);
        foreach (var p in people)
            foreach (var sight in p.Memory)
                Record(p, "Saw", Evidence(patches[sight.PatchId], sight), sight.PatchId);
    }

    public Snapshot Observe() => new("valley-1", seed, tick, [.. terrain], [.. patches],
        people.Select(p => p with { Memory = [.. p.Memory] }).ToArray(), [.. events]);

    public void Advance()
    {
        tick++;
        // Everyone sees the same pre-harvest stocks. Walking and gathering each cost an hour.
        var plans = people.Select(Decide).ToArray();
        foreach (var plan in plans)
            people[plan.Person.Id] = plan.Person;

        foreach (var group in plans.Where(p => p.Claim.HasValue).GroupBy(p => p.Claim!.Value))
            Resolve(patches[group.Key], group.Select(p => p.Person).ToArray());
    }

    private (Person Person, int? Claim) Decide(Person previous)
    {
        var person = previous with { Hunger = Math.Min(100, previous.Hunger + 1) };
        foreach (var patch in patches)
        {
            if (person.At.Distance(patch.Site) > 1)
                continue;

            var old = person.Memory.FirstOrDefault(m => m.PatchId == patch.Id);
            person = Remember(person, patch);
            if (old?.Portions != patch.Portions)
            {
                string detail = patch.Portions == 0 && old is not null
                    ? $"{patch.Name} is empty. Last sighting: {Portions(old.Portions)} at hour {old.Tick}."
                    : Evidence(patch, new(patch.Id, patch.Portions, tick));
                Record(person, patch.Portions == 0 ? "Empty" : "Saw", detail, patch.Id);
            }
        }

        if (person.Hunger < Hungry)
        {
            if (person.At == person.Home)
                return (SetGoal(person, "At cover", "Resting under the trees until hunger returns."), null);

            var home = Valley.Route(terrain, person, person.Home, 0)
                ?? throw new InvalidOperationException($"No route back to {person.Name}'s cover.");
            person = SetGoal(person, "Returning to cover", "Fed for now. Walking back to familiar shelter.");
            return (person with { At = home.Step }, null);
        }

        // Only a remembered quantity can put a food patch on the list. Geography never reports stock.
        var choice = person.Memory.Where(m => m.Portions > 0)
            .Select(m => (Sight: m, Patch: patches[m.PatchId],
                Walk: Valley.Route(terrain, person, patches[m.PatchId].Site, 1)))
            .Where(c => c.Walk.HasValue)
            .OrderBy(c => c.Walk!.Value.Distance)
            .ThenBy(c => c.Sight.PatchId)
            .FirstOrDefault();
        if (choice.Walk is not { } walk)
            return (SetGoal(person, "Out of leads", "Hungry, but no known food is within reach."), null);

        string reason = $"Hungry. {Evidence(choice.Patch, choice.Sight)} "
            + $"Shortest known walk to food: {walk.Distance} steps.";
        person = SetGoal(person, $"Seeking {choice.Patch.Name}", reason, choice.Patch.Id);
        return walk.Distance == 0 ? (person, choice.Patch.Id) : (person with { At = walk.Step }, null);
    }

    private void Resolve(Patch patch, Person[] claims)
    {
        // Rotate priority in stable ID order; record the result even for an unsuccessful claim.
        int first = (int)(((long)seed + tick + patch.Id) % claims.Length);
        int taken = Math.Min(claims.Length, patch.Portions);
        var after = patch with { Portions = patch.Portions - taken };
        patches[patch.Id] = after;
        for (int i = 0; i < claims.Length; i++)
        {
            var person = claims[(first + i) % claims.Length];
            person = Remember(person, after);
            if (i < taken)
            {
                int hunger = Math.Max(0, person.Hunger - 60);
                string competition = claims.Length > 1 ? $" Claim {i + 1} of {claims.Length}." : "";
                people[person.Id] = SetGoal(person with { Hunger = hunger }, "Ate",
                    $"Took one portion at {patch.Name}. Hunger fell from {person.Hunger} to {hunger}.{competition}", patch.Id);
            }
            else
            {
                var last = claims[(first + taken - 1) % claims.Length];
                people[person.Id] = SetGoal(person, "Missed out",
                    $"{last.Name} took the last portion at {patch.Name}. Time to reconsider.", patch.Id);
            }
        }
    }

    private Person Remember(Person person, Patch patch)
    {
        var sight = new Sighting(patch.Id, patch.Portions, tick);
        var known = person.Memory.Where(m => m.PatchId != patch.Id).Append(sight).OrderBy(m => m.PatchId);
        return person with { Memory = [.. known] };
    }

    private Person SetGoal(Person person, string action, string reason, int? patchId = null)
    {
        if (person.Goal.Action == action && person.Goal.PatchId == patchId)
            return person;
        Record(person, action, reason, patchId);
        return person with { Goal = new(action, reason, tick, patchId) };
    }

    private void Record(Person person, string kind, string detail, int? patchId) =>
        events.Add(new(tick, person.Id, kind, detail, patchId));

    private static string Portions(int n) => n == 1 ? "1 portion" : $"{n} portions";
    private static string Evidence(Patch patch, Sighting sight) =>
        $"Saw {Portions(sight.Portions)} at {patch.Name} at hour {sight.Tick}.";
}
