using System.Text.Json;

namespace Firmament.Core;

public sealed partial class World
{
    public static Snapshot Revisit(Snapshot published, int hour, CancellationToken cancellation = default) =>
        Revisit(published, hour, cancellation, out _);

    internal static Snapshot Revisit(Snapshot published, int hour, CancellationToken cancellation,
        out (long Count, Incident[] Events)? recent) =>
        Replay(published, hour, cancellation, out recent).Observe();

    private static World Replay(Snapshot published, int hour, CancellationToken cancellation,
        out (long Count, Incident[] Events)? recent, (int Hour, Action<Person[]> Read)? inspection = null,
        bool restoring = false)
    {
        if (hour < 0 || hour > published.Tick) throw new ArgumentOutOfRangeException(nameof(hour));
        cancellation.ThrowIfCancellationRequested();
        var replay = new World(published.Seed, published.Patches[0].RegrowHours != 0,
            published.Level, restoring ? new ReplayIndex() : null, published.PopulationLimit);
        recent = restoring ? null : published.History?.Start(replay, published, inspection?.Hour - 1 ?? hour, cancellation);
        var journal = published.Events as PagedJournal;
        IIncidentPage MatchPage(Incident[] batch)
        {
            cancellation.ThrowIfCancellationRequested();
            var page = journal!.Pages[replay.journalPages.Count];
            if (!page.Read().SequenceEqual(batch))
                throw new InvalidDataException($"Replay disagrees with the recorded history through hour {hour}.");
            return page;
        }
        void Reach(int target)
        {
            while (replay.tick < target)
            {
                cancellation.ThrowIfCancellationRequested();
                if (replay.rules.HasAges && replay.people.All(p => p.Dead))
                    replay.AdvanceEmptyTo(target);
                else replay.Advance();
                if (inspection is { } check && replay.tick == check.Hour) check.Read(replay.people);
                if (replay.EventCount > published.IncidentCount)
                    throw new InvalidDataException("Incomplete recorded history.");
                // A cached open may have no early shortcuts. Share each verified
                // page instead of retaining another copy from founding.
                if (journal != null && replay.events.Count >= 2 * PagedJournal.PageSize)
                    replay.ArchiveJournal(MatchPage);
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
        cancellation.ThrowIfCancellationRequested();
        // A shortcut shares its immutable pages with the publication. Compare
        // the entire history if the caller supplied a different prefix.
        bool shared = journal != null &&
            journal.Pages.Take(replay.journalPages.Count).SequenceEqual(replay.journalPages);
        long skip = shared ? (long)replay.journalPages.Count * PagedJournal.PageSize : 0;
        bool ThroughHour(Incident e)
        {
            cancellation.ThrowIfCancellationRequested();
            return e != null && e.Tick <= hour;
        }
        if (!published.IncidentsFrom(skip).TakeWhile(ThroughHour)
                .SequenceEqual(shared ? replay.events : replay.Journal()) ||
            hour == published.Tick && published.IncidentCount != replay.EventCount)
            throw new InvalidDataException($"Replay disagrees with the recorded history through hour {hour}.");
        return replay;
    }

    public static World Restore(Snapshot saved)
    {
        var level = saved.Level;
        ValidateWorkSightings(saved);
        ValidateFoodTallies(saved);
        // The ages path below requires complete state equality with replay from founding.
        ValidateTownCenters(saved, allowLegacyPortMemories: saved.NewAges != null);
        ValidateWells(saved);
        if (level.HasCopper != (saved.Excavations != null))
            throw new InvalidDataException("Outcrop records do not match the rules.");
        if (saved.Seed < 0 || saved.Tick is < 0 or int.MaxValue || saved.Patches.Length == 0 ||
            saved.Patches[0] is null)
            throw new InvalidDataException("Invalid valley seed, hour or patch list.");

        if (level.HasAges != (saved.NewAges != null))
            throw new InvalidDataException("New age journal does not match the rules.");
        if (level.HasHusbandry != (saved.Ecology != null))
            throw new InvalidDataException("Regional populations do not match the rules.");
        foreach (var camp in saved.CampRows ?? [])
        {
            if (camp == null) throw new InvalidDataException("Missing camp record.");
            ValidateStreet(camp, level, saved.Tick);
            ValidatePortWatch(camp, level, saved.Tick);
        }
        if (saved.NewAges != null)
        {
            // Verify the entire disposable fixture, including the founder identities,
            // their local trails and stocks on both sides of each recorded input.
            var replay = Replay(saved, saved.Tick, default, out _, restoring: true);
            // Wildlife sightings are derived. Verify the raw grid against replay
            // before using any caller-supplied dimensions or coordinates.
            if (saved.Ecology != null && !replay.biosphere!.Matches(saved.Ecology))
                throw new InvalidDataException("Regional populations disagree with replay.");
            byte[] State(Snapshot s) => JsonSerializer.SerializeToUtf8Bytes(s with { Events = [], Ecology = null });
            if (!State(replay.Observe()).AsSpan().SequenceEqual(State(saved)))
                throw new InvalidDataException("Checkpoint disagrees with the replayed ages.");
            return replay;
        }

        // Reconstruct the immutable geography and identities from the recorded rules.
        bool regrowth = saved.Patches[0].RegrowHours != 0;
        var world = new World(saved.Seed, regrowth, level, history: null, saved.PopulationLimit);
        if (world.frontier != null)
        {
            var sites = new HashSet<Cell>();
            var expected = world.patches.ToList();
            foreach (var patch in saved.Patches.Skip(world.patches.Length))
            {
                if (patch == null || !sites.Add(patch.Site) ||
                    world.frontier.WildFruit(patch.Site, expected.Count, regrowth, world.rules.HasRiverbanks) is not { } generated)
                    throw new InvalidDataException("Invalid wild fruit site.");
                expected.Add(generated);
            }
            world.patches = [.. expected];
        }
        if (world.rules.HasFamilies) world.RestoreBirths(saved);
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
            if (p is null || p.Drying != null || p.Wage != null || p.RackMaking != null || p.LastPotFiredAt != null ||
                p.Streak != null || p.Rock != null || p.Smelting != null || p.Cloak != null ||
                p.Road != null || p.Claim != null || p.Expedition != null || p.Encounters != null || p.Custom != null ||
                p.Farming != null || p.Mount != null || p.LocalWeather != WeatherKind.Clear ||
                p.Pursuit != null || p.Pressure != null || p.Trek != null || p.LastTrekAt != null ||
                p.Boat != null || p.Voyage != null || p.Seamanship != 0 || p.Directions?.CheckedAt != null ||
                p.NoPlotAt != null ||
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
            if (!world.rules.HasSharedCamps) return;
            while (sightings.TryPeek(out var sight) && sight.Tick < next)
            {
                sightings.Dequeue();
                var camp = world.camps.Find(c => c.Site == sight.Site);
                var bed = camp?.Shelter;
                if (bed != null && world.rules.HasTimberRules) bed = Weather(bed, sight.Tick);
                if (camp == null || sight.Ruins != camp.IsRuin(sight.Tick) ||
                    sight.Roofed != (!sight.Ruins && bed?.Covered == true))
                    throw new InvalidDataException($"Invalid shared bed sighting at hour {sight.Tick}.");
            }
            world.campWork.Clear();
            world.AdvanceFire(Math.Min(next, saved.Tick));
            world.DecayShelters(Math.Min(next, saved.Tick));
            if (world.rules.HasTimberRules) world.WeatherRoofs(Math.Min(next, saved.Tick));
        }
        foreach (var e in saved.Events)
        {
            if (e is null || e.DryingJob != null || e.Code is Act.PreservedStock or Act.LearnedDrying or Act.NoDryingWork ||
                e.Code is Act.SavedForNeighbor or Act.FedNeighbor or Act.ReceivedNeighborShare || IsRackEvent(e.Code) ||
                e.Pot != null || IsPotEvent(e.Code) || e.Smelt != null || e.Blade != null || IsCopperEvent(e.Code) ||
                IsTextileEvent(e.Code) || IsConstructionEvent(e.Code) ||
                e.Diversion != null || IsIrrigationEvent(e.Code) ||
                e.TwinSeed != null || IsSeedEvent(e.Code) || e.Crop != null || e.Code == Act.StoredCrop ||
                IsLivestockEvent(e.Code) || IsReclamationEvent(e.Code) || IsSoilEvent(e.Code) ||
                IsSowingEvent(e.Code) || IsPracticeEvent(e.Code) || IsTerritoryEvent(e.Code) ||
                e.Exchange != null || e.MealChoice != null || IsExpansionEvent(e.Code) || IsBoatEvent(e) ||
                IsHouseholdEvent(e) || e.Tick < hour || e.Tick > saved.Tick || e.PersonId < 0 ||
                e.PersonId >= world.people.Length || !KnownPatch(e.PatchId) ||
                string.IsNullOrWhiteSpace(e.Kind) || e.Kind.Length > 100 ||
                string.IsNullOrWhiteSpace(e.Detail) || e.Detail.Length > 1024)
                throw new InvalidDataException($"Invalid history at or after hour {hour}.");
            if (e.Tick != hour) StartHour(e.Tick);
            hour = e.Tick;
            // Spoilage belongs to the camp even if the gatherer has since left or died.
            if (e.Code == Act.CampLoss)
            {
                world.RestoreCampStore(e, null, saved.Tick);
                continue;
            }
            if (world.rules.HasLifetimes || e.Code is Act.Died or Act.Starved)
                world.CheckLifeEvent(e, goals[e.PersonId], bases);
            if (e.MealPartnerId != null || e.Code is Act.Offer or Act.WaitForShare or Act.Gave or Act.Received)
            {
                if (e.Tree != null || e.CampSite != null || !exchanges.TryAdd((hour, e.PersonId), e))
                    throw new InvalidDataException($"Invalid food exchange at hour {hour}.");
            }
            if (pickup != null || e.Code == Act.NewCare)
            {
                world.RestoreCare(pickup, e, goals);
                pickup = null;
                continue;
            }
            if (e.Code == Act.TakeIn) pickup = e;
            if (teacher != null || e.Code == Act.HeardRoute)
            {
                world.RestoreRoute(teacher, e, saved.Tick);
                teacher = null;
            }
            if (e.Code == Act.ToldRoute) teacher = e;
            if (world.rules.HasFamilies) world.CheckFamilyEvent(e, goals, meals);
            else if (e.Code is Act.Born or Act.Welcome or Act.SavedShare or Act.Feed or Act.Fed)
                throw new InvalidDataException($"Unexpected family record at hour {hour}.");
            if (e.Code is Act.Died or Act.Starved)
            {
                world.people[e.PersonId] = world.people[e.PersonId] with { Ember = null };
                loads[e.PersonId] = null;
                provisions[e.PersonId] = null;
            }
            if (e.Code is Act.Packed or Act.Stored or Act.AteStored or Act.StoredShare or Act.Spoiled)
            {
                world.RestoreFood(e, goals[e.PersonId], ref provisions[e.PersonId]);
                if (e.Code == Act.Spoiled) continue;
            }
            if (e.FireId != null || e.Code is Act.SawFire or Act.Tended or Act.TookEmber)
            {
                if (e.Code == Act.TookEmber && (loads[e.PersonId] != null || provisions[e.PersonId] is { StoredAt: null }))
                    throw new InvalidDataException($"Occupied hands at hour {hour}.");
                world.RestoreFire(e, saved.Tick, bases[e.PersonId]);
                if (e.Code == Act.SawFire) continue;
            }
            if (e.Code is Act.Carrying or Act.Kindled or Act.LostEmber or Act.Cooled)
            {
                world.RestoreEmber(e, bases[e.PersonId], saved.Tick);
                if (e.Code == Act.Cooled) continue;
            }
            if (e.RiverStep != null || e.Code == Act.BankStep || IsTravel(e.Code))
                world.RestoreRiver(e, ref provisions[e.PersonId]);
            if (e.Tree != null || e.Code is Act.Discover or Act.Fell or Act.Supply)
                world.RestoreTimber(e, bases[e.PersonId], wedges, loads);
            else if (e.Code == Act.Teach)
            {
                if (!world.rules.CanTeach || !demonstrations.TryAdd((hour, e.PersonId), e))
                    throw new InvalidDataException($"Invalid demonstration at hour {hour}.");
            }
            else if (e.Code == Act.Practice)
            {
                expectedLessons.Add(world.RestorePractice(e, lastWork[e.PersonId]));
                lastWork[e.PersonId] = hour;
            }
            else if (e.Code is Act.Study or Act.Learn || IsWork(e.Code))
            {
                if (e.CampSite is { } site && IsWork(e.Code))
                    world.RestoreCampWork(e, site, bases[e.PersonId], lastWork[e.PersonId]);
                else
                    world.RestoreShelterWork(e, lastWork[e.PersonId]);
                lastWork[e.PersonId] = hour;
                if (e.Code == Act.Learn) continue;
            }
            else if (IsCampFoodEvent(e.Code))
                world.RestoreCampStore(e, bases[e.PersonId], saved.Tick);
            else if (UsesCamp(e.Code) || e.Code == Act.Leave || e.CampSite != null)
            {
                world.RestoreCampUse(e, goals[e.PersonId], bases);
                if (e.Code == Act.Leave) continue;
            }
            if (e.Code is Act.Saw or Act.Empty || (world.frontier != null && e.Code == Act.Entered) ||
                (world.Wraps && e.Code == Act.SawWater) ||
                (world.rules.CanWatch && e.Code == Act.Watched) ||
                (world.rules.HasCamps && e.Code is Act.SawCamp or Act.FoundRuins) ||
                (world.rules.HasSharedCamps && e.Code == Act.SawRoof)) continue;
            goals[e.PersonId] = new Goal(e.Code, e.Detail, e.Tick, e.PatchId)
            {
                Action = e.Kind,
                MealPartnerId = e.MealPartnerId
            };
        }
        StartHour(saved.Tick + 1);
        if (meals.Count != 0) throw new InvalidDataException("Missing record of a child's meal.");
        world.CheckExchanges(exchanges, saved.Tick);
        if (pickup != null || !world.people.Select(p => p.Caregiver).SequenceEqual(saved.People.Select(p => p.Caregiver)))
            throw new InvalidDataException("Saved caregivers disagree with the care history.");
        if (world.rules.HasFamilies) world.CheckDependents(saved.Tick);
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
        if (world.rules.HasLifetimes)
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
            if (!world.rules.CanWatch ||
                lead.PersonId < 0 || lead.PersonId >= world.people.Length ||
                lead.PersonId == p.Id || lead.Tick <= 0 || saved.Tick - lead.Tick is < 0 or >= RevisitHours ||
                !Valley.Familiar(p.Home, lead.From) || Valley.Familiar(p.Home, lead.To) ||
                !Frontier.Contains(lead.To, world.Wraps) || lead.From.Distance(lead.To, world.Wraps) != 1 ||
                Frontier.Water(world.frontier!.Terrain(lead.From)) || Frontier.Water(world.frontier.Terrain(lead.To)) ||
                !saved.Events.Contains(new Incident(lead.Tick, p.Id, Act.Watched, world.Crossing(lead))))
                throw new InvalidDataException($"Invalid witnessed crossing for {p.Name}.");
        }
        world.events.AddRange(saved.Events.Skip(world.events.Count));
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
