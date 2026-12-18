using System.Text.Json;

namespace Firmament.Core;

public sealed partial class World
{
    public static Snapshot Revisit(Snapshot published, int hour, CancellationToken cancellation = default) =>
        Replay(published, hour, cancellation).Observe();

    private static World Replay(Snapshot published, int hour, CancellationToken cancellation,
        (int Hour, Action<Person[]> Read)? inspection = null, bool restoring = false)
    {
        if (hour < 0 || hour > published.Tick) throw new ArgumentOutOfRangeException(nameof(hour));
        cancellation.ThrowIfCancellationRequested();
        var replay = new World(published.Seed, published.Patches[0].RegrowHours != 0, published.Rules);
        if (restoring) replay.history = new ReplayIndex();
        else published.History?.Start(replay, published, inspection?.Hour - 1 ?? hour);
        void Reach(int target)
        {
            while (replay.tick < target)
            {
                cancellation.ThrowIfCancellationRequested();
                if (Frontier.HasAges(replay.rules) && replay.people.All(p => p.Dead))
                    replay.AdvanceEmptyTo(target);
                else replay.Advance();
                if (inspection is { } check && replay.tick == check.Hour) check.Read(replay.people);
                if (replay.events.Count > published.Events.Length)
                    throw new InvalidDataException("Incomplete recorded history.");
            }
        }
        foreach (var age in (published.NewAges ?? []).Skip(replay.newAges.Count))
        {
            if (age == null || age.RequestedAt < replay.tick || age.FoundedAt > published.Tick ||
                (long)age.FoundedAt - age.RequestedAt != Interval)
                throw new InvalidDataException("Invalid new age interval.");
            if (age.FoundedAt > hour) break;
            Reach(age.RequestedAt);
            if (replay.BeginNewAge(replay.newAges.Count + 1) != null || replay.newAges[^1] != age)
                throw new InvalidDataException($"Invalid founding at hour {age.FoundedAt}.");
        }
        Reach(hour);
        if (!published.Events.TakeWhile(e => e != null && e.Tick <= hour).SequenceEqual(replay.events) ||
            hour == published.Tick && published.Events.Length != replay.events.Count)
            throw new InvalidDataException($"Replay disagrees with the recorded history through hour {hour}.");
        return replay;
    }

    public static World Restore(Snapshot saved)
    {
        if (saved.Rules is not ("valley-2" or "valley-3") && !Frontier.IsFrontier(saved.Rules))
            throw new InvalidDataException($"Unsupported valley rules: {saved.Rules}.");
        if (saved.Seed < 0 || saved.Tick is < 0 or int.MaxValue || saved.Patches.Length == 0 ||
            saved.Patches[0] is null)
            throw new InvalidDataException("Invalid valley seed, hour or patch list.");

        if (Frontier.HasAges(saved.Rules) != (saved.NewAges != null))
            throw new InvalidDataException("New age journal does not match the rules.");
        if (saved.NewAges != null)
        {
            // Verify the entire disposable fixture, including the founder identities,
            // their local trails and stocks on both sides of each recorded input.
            var replay = Replay(saved, saved.Tick, default, restoring: true);
            var json = new JsonSerializerOptions { IgnoreReadOnlyProperties = true };
            byte[] State(Snapshot s) => JsonSerializer.SerializeToUtf8Bytes(s with { Events = [] }, json);
            if (!State(replay.Observe()).AsSpan().SequenceEqual(State(saved)))
                throw new InvalidDataException("Checkpoint disagrees with the replayed ages.");
            return replay;
        }

        // Reconstruct the immutable geography and identities from the recorded rules.
        bool regrowth = saved.Patches[0].RegrowHours != 0;
        var world = new World(saved.Seed, regrowth, saved.Rules);
        if (world.frontier != null)
        {
            var sites = new HashSet<Cell>();
            var expected = world.patches.ToList();
            foreach (var patch in saved.Patches.Skip(world.patches.Length))
            {
                if (patch == null || !sites.Add(patch.Site) ||
                    world.frontier.WildFruit(patch.Site, expected.Count, regrowth, world.HasRiverbanks) is not { } generated)
                    throw new InvalidDataException("Invalid wild fruit site.");
                expected.Add(generated);
            }
            world.patches = [.. expected];
        }
        if (Frontier.HasFamilies(world.rules)) world.RestoreBirths(saved);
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
        var seen = new HashSet<int>();
        var goals = world.people.Select(p => p.Goal).ToArray();
        for (int i = 0; i < world.people.Length; i++)
        {
            var founder = world.people[i];
            var p = saved.People[i];
            if (p is null || p.Claim != null || p.Expedition != null || p.Encounters != null || p.Custom != null ||
                p.Id != i || p.Name != founder.Name ||
                p.Home != founder.Home || p.BornAt != founder.BornAt ||
                p.Detour != founder.Detour || p.ParentId != founder.ParentId || !world.ValidTrail(p) ||
                p.Hunger is < 0 or > 100 || p.Thirst is < 0 or > 100 || p.Fatigue is < 0 or > 100 ||
                p.Goal is null || p.Memory is null || !KnownPatch(p.Goal.PatchId))
                throw new InvalidDataException($"Invalid saved forager {i}.");

            int previous = -1;
            foreach (var sight in p.Memory)
            {
                if (sight is null || !KnownPatch(sight.PatchId) || sight.PatchId <= previous || sight.Tick <= p.BornAt ||
                    sight.Tick < 0 || sight.Tick > saved.Tick || sight.Portions < 0 ||
                    sight.Portions > world.patches[sight.PatchId].Capacity)
                    throw new InvalidDataException($"Invalid sighting for {p.Name}.");
                var site = world.patches[sight.PatchId].Site;
                if (!Frontier.InVale(site) && p.Trail?.Any(c => c.Distance(site, world.Wraps) <= 1) != true)
                    throw new InvalidDataException($"Wild fruit outside {p.Name}'s trail.");
                seen.Add(sight.PatchId);
                previous = sight.PatchId;
            }
            if (founder.Memory.Any(m => !p.Memory.Any(s => s.PatchId == m.PatchId)) ||
                (p.Goal.PatchId is int target && !p.Memory.Any(m => m.PatchId == target)))
                throw new InvalidDataException($"Missing sighting for {p.Name}.");
            world.people[i] = CopyPerson(p with { Caregiver = null, SawFireAt = null, Ember = null, Trip = null, Directions = null });
        }

        if (seen.Count != world.patches.Length)
            throw new InvalidDataException("A saved patch has no witness.");
        if (!saved.Events.Take(world.events.Count).SequenceEqual(world.events))
            throw new InvalidDataException("The founding observations are missing or damaged.");
        int hour = 0;
        var lastWork = new int[world.people.Length];
        var demonstrations = new Dictionary<(int Hour, int Teacher), Incident>();
        var expectedLessons = new List<Incident>();
        var bases = new CampBase?[world.people.Length];
        var wedges = new int?[world.people.Length];
        var loads = new Cell?[world.people.Length];
        var provisions = new Provision?[world.people.Length];
        var meals = new HashSet<(int Child, int Hour)>();
        var exchanges = new Dictionary<(int Hour, int Person), Incident>();
        Incident? pickup = null;
        Incident? teacher = null;
        // Check remembered roofs against the last sighting, even if the camp
        // has since fallen down or somebody else finished the roof.
        var sightings = new Queue<CampSight>(world.people.SelectMany(p => p.Sites ?? [])
            .Where(s => s != null).OrderBy(s => s.Tick));
        void StartHour(int next)
        {
            if (!world.HasSharedCamps) return;
            while (sightings.TryPeek(out var sight) && sight.Tick < next)
            {
                sightings.Dequeue();
                var camp = world.camps.Find(c => c.Site == sight.Site);
                var bed = camp?.Shelter;
                if (bed != null && Frontier.HasTimberRules(world.rules)) bed = Weather(bed, sight.Tick);
                if (camp == null || sight.Ruins != camp.IsRuin(sight.Tick) ||
                    sight.Roofed != (!sight.Ruins && bed?.Covered == true))
                    throw new InvalidDataException($"Invalid shared bed sighting at hour {sight.Tick}.");
            }
            world.campWork.Clear();
            world.AdvanceFire(Math.Min(next, saved.Tick));
            world.DecayShelters(Math.Min(next, saved.Tick));
            if (Frontier.HasTimberRules(world.rules)) world.WeatherRoofs(Math.Min(next, saved.Tick));
        }
        foreach (var e in saved.Events)
        {
            if (e is null || e.Exchange != null || e.MealChoice != null ||
                e.Tick < hour || e.Tick > saved.Tick || e.PersonId < 0 ||
                e.PersonId >= world.people.Length || !KnownPatch(e.PatchId) ||
                string.IsNullOrWhiteSpace(e.Kind) || e.Kind.Length > 100 ||
                string.IsNullOrWhiteSpace(e.Detail) || e.Detail.Length > 1024)
                throw new InvalidDataException($"Invalid history at or after hour {hour}.");
            if (e.Tick != hour) StartHour(e.Tick);
            hour = e.Tick;
            // Spoilage belongs to the camp even if the gatherer has since left or died.
            if (e.Kind == CampLoss)
            {
                world.RestoreCampStore(e, null, saved.Tick);
                continue;
            }
            if (Frontier.HasLifetimes(world.rules) || e.Kind == Died)
                world.CheckLifeEvent(e, goals[e.PersonId], bases);
            if (e.MealPartnerId != null || e.Kind is Offer or WaitForShare or Gave or Received)
            {
                if (e.Tree != null || e.CampSite != null || !exchanges.TryAdd((hour, e.PersonId), e))
                    throw new InvalidDataException($"Invalid food exchange at hour {hour}.");
            }
            if (pickup != null || e.Kind == NewCare)
            {
                world.RestoreCare(pickup, e, goals);
                pickup = null;
                continue;
            }
            if (e.Kind == TakeIn) pickup = e;
            if (teacher != null || e.Kind == HeardRoute)
            {
                world.RestoreRoute(teacher, e, saved.Tick);
                teacher = null;
            }
            if (e.Kind == ToldRoute) teacher = e;
            if (Frontier.HasFamilies(world.rules)) world.CheckFamilyEvent(e, goals, meals);
            else if (e.Kind is Born or Welcome or SavedShare or Feed or Fed)
                throw new InvalidDataException($"Unexpected family record at hour {hour}.");
            if (e.Kind == Died)
            {
                world.people[e.PersonId] = world.people[e.PersonId] with { Ember = null };
                loads[e.PersonId] = null;
                provisions[e.PersonId] = null;
            }
            if (e.Kind is Packed or Stored or AteStored or StoredShare or Spoiled)
            {
                world.RestoreFood(e, goals[e.PersonId], ref provisions[e.PersonId]);
                if (e.Kind == Spoiled) continue;
            }
            if (e.FireId != null || e.Kind is SawFire or Tended or TookEmber)
            {
                if (e.Kind == TookEmber && (loads[e.PersonId] != null || provisions[e.PersonId] is { StoredAt: null }))
                    throw new InvalidDataException($"Occupied hands at hour {hour}.");
                world.RestoreFire(e, saved.Tick, bases[e.PersonId]);
                if (e.Kind == SawFire) continue;
            }
            if (e.Kind is Carrying or Kindled or LostEmber or Cooled)
            {
                world.RestoreEmber(e, bases[e.PersonId], saved.Tick);
                if (e.Kind == Cooled) continue;
            }
            if (e.RiverStep != null || e.Kind == BankStep || IsTravel(e.Kind))
                world.RestoreRiver(e, ref provisions[e.PersonId]);
            if (e.Tree != null || e.Kind is Discover or Fell or Supply)
                world.RestoreTimber(e, bases[e.PersonId], wedges, loads);
            else if (e.Kind == Teach)
            {
                if (!world.CanTeach || !demonstrations.TryAdd((hour, e.PersonId), e))
                    throw new InvalidDataException($"Invalid demonstration at hour {hour}.");
            }
            else if (e.Kind == Practice)
            {
                expectedLessons.Add(world.RestorePractice(e, lastWork[e.PersonId]));
                lastWork[e.PersonId] = hour;
            }
            else if (e.Kind is Study or Learn || IsWork(e.Kind))
            {
                if (e.CampSite is { } site && IsWork(e.Kind))
                    world.RestoreCampWork(e, site, bases[e.PersonId], lastWork[e.PersonId]);
                else
                    world.RestoreShelterWork(e, lastWork[e.PersonId]);
                lastWork[e.PersonId] = hour;
                if (e.Kind == Learn) continue;
            }
            else if (IsCampFoodEvent(e.Kind))
                world.RestoreCampStore(e, bases[e.PersonId], saved.Tick);
            else if (UsesCamp(e.Kind) || e.Kind == Leave || e.CampSite != null)
            {
                world.RestoreCampUse(e, goals[e.PersonId], bases);
                if (e.Kind == Leave) continue;
            }
            if (e.Kind is "Saw" or "Empty" || (world.frontier != null && e.Kind == "Entered") ||
                (world.Wraps && e.Kind == "Saw water") ||
                (world.CanWatch && e.Kind == "Watched") ||
                (world.HasCamps && e.Kind is "Saw camp" or "Found ruins") ||
                (world.HasSharedCamps && e.Kind == "Saw roof")) continue;
            goals[e.PersonId] = new Goal(e.Kind, e.Detail, e.Tick, e.PatchId) { MealPartnerId = e.MealPartnerId };
        }
        StartHour(saved.Tick + 1);
        if (meals.Count != 0) throw new InvalidDataException("Missing record of a child's meal.");
        world.CheckExchanges(exchanges, saved.Tick);
        if (pickup != null || !world.people.Select(p => p.Caregiver).SequenceEqual(saved.People.Select(p => p.Caregiver)))
            throw new InvalidDataException("Saved caregivers disagree with the care history.");
        if (Frontier.HasFamilies(world.rules)) world.CheckDependents(saved.Tick);
        world.CheckTimber(saved, wedges, loads);
        world.CheckJourneys(saved);
        if (teacher != null || world.people.Any(p => p.Directions == null ?
            saved.People[p.Id].Directions != null : !p.Directions.Matches(saved.People[p.Id].Directions)))
            throw new InvalidDataException("Saved directions disagree with the route lessons.");
        if (world.fires.FirstOrDefault() != saved.Fire || (world.fires.Count > 1) != (saved.Kindled != null) ||
            !world.fires.Skip(1).SequenceEqual(saved.Kindled ?? []) ||
            world.people.Any(p => p.SawFireAt != saved.People[p.Id].SawFireAt ||
                p.Ember != saved.People[p.Id].Ember || p.Ember?.ColdAt <= saved.Tick))
            throw new InvalidDataException("The fire or its witnesses disagree with the journal.");
        foreach (var p in world.people)
            if (p.Provision != provisions[p.Id] || p.Provision is { } food &&
                (saved.Tick >= food.SpoilsAt || food.StoredAt != null && !world.shelters![p.Id].Covered ||
                    p.TimberFrom != null || p.Base != null))
                throw new InvalidDataException($"Saved food disagrees with {p.Name}'s history.");
        if (Frontier.HasLifetimes(world.rules))
            foreach (var p in world.people)
                if (!p.Dead && world.CauseOfDeath(p, p.Goal, saved.Tick) != null)
                    throw new InvalidDataException($"Missing death record for {p.Name}.");
        if (expectedLessons.Count != demonstrations.Count ||
            expectedLessons.Any(e => demonstrations.GetValueOrDefault((e.Tick, e.PersonId)) != e))
            throw new InvalidDataException("The teacher and student histories disagree.");
        world.CheckCamps(saved);
        if (!world.people.Select(p => p.Base).SequenceEqual(bases))
            throw new InvalidDataException("Saved bases disagree with the migration history.");
        world.CheckShelters(saved, lastWork);
        if (!world.people.Select(p => p.Goal).SequenceEqual(goals))
            throw new InvalidDataException("Saved goals disagree with the last recorded decisions.");
        foreach (var p in world.people)
        {
            if (p.Lead is not { } lead) continue;
            if (!world.CanWatch ||
                lead.PersonId < 0 || lead.PersonId >= world.people.Length ||
                lead.PersonId == p.Id || lead.Tick <= 0 || saved.Tick - lead.Tick is < 0 or >= RevisitHours ||
                !Valley.Familiar(p.Home, lead.From) || Valley.Familiar(p.Home, lead.To) ||
                !Frontier.Contains(lead.To, world.Wraps) || lead.From.Distance(lead.To, world.Wraps) != 1 ||
                Frontier.Water(world.frontier!.Terrain(lead.From)) || Frontier.Water(world.frontier.Terrain(lead.To)) ||
                !saved.Events.Contains(new Incident(lead.Tick, p.Id, "Watched", world.Crossing(lead))))
                throw new InvalidDataException($"Invalid witnessed crossing for {p.Name}.");
        }
        world.events.AddRange(saved.Events.AsSpan(world.events.Count));
        world.tick = saved.Tick;
        return world;
    }

    private bool ValidTrail(Person person)
    {
        bool FamiliarLand(Cell c) => Valley.Familiar(person.Home, c) && terrain[c.Y][c.X] != '~';
        if (person.Trail == null) return FamiliarLand(person.At);
        if (frontier == null || person.Trail.Length == 0) return false;

        var known = new HashSet<Cell>();
        foreach (var c in person.Trail)
        {
            if (!Frontier.Contains(c, Wraps) || FamiliarLand(c) || Frontier.Water(frontier.Terrain(c)) ||
                !Valley.Neighbors(c, Wraps).Any(n => FamiliarLand(n) || known.Contains(n)) || !known.Add(c))
                return false;
        }
        return FamiliarLand(person.At) || known.Contains(person.At);
    }
}
