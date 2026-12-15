namespace Firmament.Core;

public sealed partial class World
{
    public static World Restore(Snapshot saved)
    {
        if (saved.Rules is not ("valley-2" or "valley-3"))
            throw new InvalidDataException($"Unsupported valley rules: {saved.Rules}.");
        if (saved.Seed < 0 || saved.Tick is < 0 or int.MaxValue || saved.Patches.Length == 0 ||
            saved.Patches[0] is null)
            throw new InvalidDataException("Invalid valley seed, hour or patch list.");

        // Reconstruct the immutable geography and identities from the recorded rules.
        var world = new World(saved.Seed, saved.Patches[0].RegrowHours != 0, saved.Rules == "valley-2");
        if (!saved.Terrain.SequenceEqual(world.terrain) || saved.Patches.Length != world.patches.Length ||
            saved.People.Length != world.people.Length)
            throw new InvalidDataException("The saved valley does not match its seed and rules.");

        for (int i = 0; i < world.patches.Length; i++)
        {
            var patch = saved.Patches[i];
            if (patch is null || patch.Portions < 0 || patch.Portions > patch.Capacity ||
                patch != world.patches[i] with { Portions = patch.Portions })
                throw new InvalidDataException($"Invalid saved patch {i}.");
            world.patches[i] = patch;
        }

        bool KnownPatch(int? id) => id is null || (id >= 0 && id < world.patches.Length);
        var goals = world.people.Select(p => p.Goal).ToArray();
        for (int i = 0; i < world.people.Length; i++)
        {
            var founder = world.people[i];
            var p = saved.People[i];
            if (p is null || p.Id != i || p.Name != founder.Name || p.Home != founder.Home ||
                p.Detour != founder.Detour || !Valley.Familiar(p.Home, p.At) || world.terrain[p.At.Y][p.At.X] == '~' ||
                p.Hunger is < 0 or > 100 || p.Thirst is < 0 or > 100 || p.Fatigue is < 0 or > 100 ||
                p.Goal is null || p.Memory is null || !KnownPatch(p.Goal.PatchId))
                throw new InvalidDataException($"Invalid saved forager {i}.");

            int previous = -1;
            foreach (var sight in p.Memory)
            {
                if (sight is null || !KnownPatch(sight.PatchId) || sight.PatchId <= previous ||
                    sight.Tick < 0 || sight.Tick > saved.Tick || sight.Portions < 0 ||
                    sight.Portions > world.patches[sight.PatchId].Capacity)
                    throw new InvalidDataException($"Invalid sighting for {p.Name}.");
                previous = sight.PatchId;
            }
            if (founder.Memory.Any(m => !p.Memory.Any(s => s.PatchId == m.PatchId)) ||
                (p.Goal.PatchId is int target && !p.Memory.Any(m => m.PatchId == target)))
                throw new InvalidDataException($"Missing sighting for {p.Name}.");
            world.people[i] = p with { Memory = [.. p.Memory] };
        }

        if (!saved.Events.Take(world.events.Count).SequenceEqual(world.events))
            throw new InvalidDataException("The founding observations are missing or damaged.");
        int hour = 0;
        foreach (var e in saved.Events)
        {
            if (e is null || e.Tick < hour || e.Tick > saved.Tick || e.PersonId < 0 ||
                e.PersonId >= world.people.Length || !KnownPatch(e.PatchId) ||
                string.IsNullOrWhiteSpace(e.Kind) || e.Kind.Length > 100 ||
                string.IsNullOrWhiteSpace(e.Detail) || e.Detail.Length > 1024)
                throw new InvalidDataException($"Invalid history at or after hour {hour}.");
            if (e.Kind is not ("Saw" or "Empty"))
                goals[e.PersonId] = new Goal(e.Kind, e.Detail, e.Tick, e.PatchId);
            hour = e.Tick;
        }
        if (!world.people.Select(p => p.Goal).SequenceEqual(goals))
            throw new InvalidDataException("Saved goals disagree with the last recorded decisions.");
        world.events.AddRange(saved.Events.AsSpan(world.events.Count));
        world.tick = saved.Tick;
        return world;
    }
}
