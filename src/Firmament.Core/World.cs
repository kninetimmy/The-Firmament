namespace Firmament.Core;

public sealed class World
{
    public const int DemoSeed = 1407;
    public const int Hungry = 40;
    private const int Thirsty = 48;
    private const int Tired = 24;
    private const int RevisitHours = 24;
    private readonly int seed;
    private readonly string[] terrain;
    private readonly Patch[] patches;
    private readonly Person[] people;
    private readonly List<Incident> events = [];
    private int tick;

    public World(int seed = DemoSeed, bool regrowth = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        this.seed = seed;
        terrain = Valley.Landscape(seed);
        patches = Valley.Food(seed, regrowth);
        people = Valley.Founders(patches);
        foreach (var p in people)
            foreach (var sight in p.Memory)
                Record(p, "Saw", Evidence(patches[sight.PatchId], sight), sight.PatchId);
    }

    public Snapshot Observe() => new("valley-2", seed, tick, [.. terrain], [.. patches],
        people.Select(p => p with { Memory = [.. p.Memory] }).ToArray(), [.. events]);

    public void Advance()
    {
        tick++;
        for (int i = 0; i < patches.Length; i++)
            patches[i] = patches[i].Grow(tick);

        // Everyone sees the same pre-harvest stocks. Walking and gathering each cost an hour.
        var plans = people.Select(Decide).ToArray();
        foreach (var plan in plans)
            people[plan.Person.Id] = plan.Person;

        foreach (var group in plans.Where(p => p.Claim.HasValue).GroupBy(p => p.Claim!.Value))
            Resolve(patches[group.Key], group.Select(p => p.Person).ToArray());
    }

    private (Person Person, int? Claim) Decide(Person previous)
    {
        var person = previous with
        {
            Hunger = Math.Min(100, previous.Hunger + 1),
            Thirst = Math.Min(100, previous.Thirst + 2),
            Fatigue = Math.Min(100, previous.Fatigue + 1)
        };
        foreach (var patch in patches)
        {
            if (person.At.Distance(patch.Site) > 1)
                continue;

            var old = person.Memory.FirstOrDefault(m => m.PatchId == patch.Id);
            person = Remember(person, patch);
            bool revisited = old is { Portions: 0 } && tick - old.Tick >= RevisitHours;
            if (old?.Portions != patch.Portions || revisited)
            {
                string detail = patch.Portions == 0 && old is not null
                    ? old.Portions == 0
                        ? $"{patch.Name} is still empty. Last checked at hour {old.Tick}."
                        : $"{patch.Name} is empty. Last sighting: {Portions(old.Portions)} at hour {old.Tick}."
                    : Evidence(patch, new(patch.Id, patch.Portions, tick));
                Record(person, patch.Portions == 0 ? "Empty" : "Saw", detail, patch.Id);
            }
        }

        // A starving forager can still gather within reach, but cannot start another trip.
        if (person.Hunger == 100 && !person.Memory.Any(m => m.Tick == tick && m.Portions > 0))
            return (SetGoal(person, "Out of leads", "Too hungry to walk. No food is within arm's reach."), null);

        if (person.Thirst >= Thirsty && person.Hunger < 100)
            return (SeekWater(person), null);
        if (person.Hunger >= Hungry)
            return SeekFood(person);
        return (SeekCover(person), null);
    }

    private Person SeekWater(Person person)
    {
        var bank = Valley.ToWater(terrain, person)
            ?? throw new InvalidOperationException($"No familiar riverbank for {person.Name}.");
        if (bank.Distance == 0)
            return SetGoal(person with { Thirst = 0 }, "Drank", $"Drank at the river. Thirst fell from {person.Thirst} to 0.");

        string distance = bank.Distance == 1 ? "one step" : $"{bank.Distance} steps";
        string reason = $"Thirst reached {person.Thirst}. The nearest familiar riverbank is {distance} away.";
        person = SetGoal(person, "Seeking water", reason);
        return person with { At = bank.Step };
    }

    private Person SeekCover(Person person)
    {
        if (person.At != person.Home)
        {
            var home = Valley.Route(terrain, person, person.Home, 0)
                ?? throw new InvalidOperationException($"No route back to {person.Name}'s cover.");
            string reason = person.Fatigue >= Tired
                ? $"Fatigue reached {person.Fatigue}. Heading home to sleep under the trees."
                : "Food and water can wait. Walking back to familiar shelter.";
            person = SetGoal(person, "Returning to cover", reason);
            return person with { At = home.Step };
        }

        if (person.Fatigue < Tired && person.Goal.Action != "Resting")
            return SetGoal(person, "At cover", "Awake under the trees. Food and water can wait.");

        // Rest offsets this hour's effort and recovers eight more points.
        int fatigue = Math.Max(0, person.Fatigue - 9);
        var rested = person with { Fatigue = fatigue };
        return fatigue == 0
            ? SetGoal(rested, "Rested", "Woke under the trees with no fatigue.")
            : SetGoal(rested, "Resting", $"Fatigue reached {person.Fatigue}. Sleeping at familiar cover.");
    }

    private (Person Person, int? Claim) SeekFood(Person person)
    {
        // An old empty sighting is a reason to check again, never evidence of new fruit.
        var choice = person.Memory.Where(m => m.Portions > 0 || tick - m.Tick >= RevisitHours)
            .Select(m => (Sight: m, Patch: patches[m.PatchId],
                Walk: Valley.Route(terrain, person, patches[m.PatchId].Site, 1)))
            .Where(c => c.Walk.HasValue)
            .OrderBy(c => c.Walk!.Value.Distance)
            .ThenBy(c => c.Sight.PatchId)
            .FirstOrDefault();
        if (choice.Walk is not { } walk)
            return (SetGoal(person, "Waiting for fruit", "The familiar patches were empty too recently to check again."), null);
        if (walk.Distance == 0)
            return (person, choice.Patch.Id);

        bool checking = choice.Sight.Portions == 0;
        string reason = checking
            ? $"Hungry. The patch was empty at hour {choice.Sight.Tick}. A day has passed; checking for new fruit."
            : $"Hungry. {Evidence(choice.Patch, choice.Sight)} Shortest known walk to food: {walk.Distance} steps.";
        string action = checking ? "Checking" : "Seeking";
        person = SetGoal(person, $"{action} {choice.Patch.Name}", reason, choice.Patch.Id);
        return (person with { At = walk.Step }, null);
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
