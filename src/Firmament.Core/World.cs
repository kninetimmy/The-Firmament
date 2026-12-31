using System.Collections.Immutable;

namespace Firmament.Core;

public sealed partial class World
{
    public const int DemoSeed = 1407;
    public const int MaxPopulation = 15_000;
    public const int Hungry = 40;
    private const int MealSize = 60;
    private const int Thirsty = 48;
    private const int Tired = 24;
    private const int RevisitHours = 24;
    private readonly RuleSet rules;
    private readonly int? populationLimit;
    private readonly int seed;
    private readonly string[] terrain;
    private Patch[] patches;
    private readonly Frontier? frontier;
    private Person[] people;
    private ImmutableList<Incident>.Builder events = ImmutableList.CreateBuilder<Incident>();
    private int tick;

    private bool Wraps => rules.Wraps;
    private Season? CurrentSeason => Frontier.SeasonAt(rules, tick);

    public World(int seed = DemoSeed, bool regrowth = true, RuleSet rules = RuleSet.Valley, int? populationLimit = null)
        : this(seed, regrowth, rules, new ReplayIndex(), populationLimit ?? DefaultLimit(rules)) { }

    // Headless studies can omit the replay index when starting a fresh world.
    private World(int seed, bool regrowth, RuleSet rules, ReplayIndex? history)
        : this(seed, regrowth, rules, history, DefaultLimit(rules)) { }

    private static int? DefaultLimit(RuleSet rules) => rules.HasPopulationLimit ? MaxPopulation : null;

    internal static void ValidatePopulationLimit(int seed, RuleSet rules, int? limit)
    {
        if (rules.HasPopulationLimit != limit.HasValue)
            throw new InvalidDataException("Population limit does not match the world's rules.");
        if (limit is not int count) return;
        int founders = CoastalVillage.Population(seed);
        if (count < founders || count > MaxPopulation)
            throw new InvalidDataException($"Population limit must be between {founders} founders for seed {seed} and {MaxPopulation}.");
    }

    private World(int seed, bool regrowth, RuleSet rules, ReplayIndex? history, int? populationLimit)
    {
        if (!Enum.IsDefined(rules)) throw new ArgumentOutOfRangeException(nameof(rules));
        this.history = history;
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        ValidatePopulationLimit(seed, rules, populationLimit);
        this.populationLimit = populationLimit;
        bool explore = rules.IsFrontier;
        bool firstWeek = rules == RuleSet.FirstWeek;
        this.seed = seed;
        this.rules = rules;
        frontier = explore ? new Frontier(seed, Wraps, rules.HasWaterways) : null;
        if (rules.HasHusbandry) biosphere = new Biosphere(frontier!);
        terrain = Valley.Landscape(seed);
        if (rules.HasCoastalFounders)
            (patches, people) = CoastalVillage.Found(frontier!, seed, regrowth);
        else
        {
            patches = Valley.Food(seed, regrowth, firstWeek, explore);
            people = Valley.Founders(patches, firstWeek);
            if (rules.HasCamps) Valley.LinkFamilies(people);
        }
        if (rules.HasLifetimes) SetBirthHours();
        if (rules.HasAspirations)
            foreach (var p in people) people[p.Id] = GiveAspiration(p);
        if (rules.HasShelters) shelters = people.Select(p => frontier!.Bed(p.Home)).ToArray();
        if (rules.HasFire) lightning = Strike(frontier!, people.Length);
        foreach (var p in people)
            foreach (var sight in p.Memory)
                Record(p, Act.Saw, Evidence(patches[sight.PatchId], sight), sight.PatchId);
    }

    public Snapshot Observe() => Capture(history);

    // Recovery checks every batch without copying people, camps and terrain every hour.
    public (int Tick, IReadOnlyList<Incident> Events) ReadJournal() => (tick, Journal());

    private Snapshot Capture(ReplayIndex? index = null) => new(rules.Label(), seed, tick, [.. terrain],
        [.. patches], [], Journal())
    {
        PersonRows = [.. people],
        PopulationLimit = populationLimit,
        History = index,
        Footpaths = CaptureFootpaths(),
        Excavations = rules.HasCopper ? [.. workings.Select(pair => new Excavation(pair.Key, pair.Value.Taken))] : null,
        Ecology = biosphere?.Capture(),
        NewAges = rules.HasAges ? [.. newAges] : null,
        CampRows = rules.HasCamps ? camps.ToArray() : null,
        ShelterRows = shelters?.ToArray(),
        Fire = fires.FirstOrDefault(),
        Kindled = fires.Count > 1 ? [.. fires.Skip(1)] : null,
        Fellings = rules.HasTimberRules ? [.. fellings] : null
    };

    internal static Person[] CapturePeople(Person[] source)
    {
        int groups = CampGroupCount(source.Length, Environment.ProcessorCount);
        var copies = new Person[source.Length];
        void CopyGroup(int group)
        {
            int start = (int)((long)source.Length * group / groups);
            int end = (int)((long)source.Length * (group + 1) / groups);
            for (int i = start; i < end; i++)
                copies[i] = source[i].Copy(forSnapshot: true);
        }

        if (groups == 1) CopyGroup(0);
        else Parallel.For(0, groups, CopyGroup);
        return copies;
    }

    private static Person CopyPerson(Person p) => p.Copy(forSnapshot: false);

    public void Advance() => AdvanceHour();

    // A disk replay point may have already captured this hour for publication.
    internal Snapshot? AdvanceHour()
    {
        tick++;
        if (rules.HasLifetimes) EndLives();
        if (rules.HasWellLifecycle) AgeWells();
        if (rules.HasSharedCamps) DecayShelters(tick);
        if (rules.HasTimberRules) WeatherRoofs(tick);
        if (rules.HasHusbandry) AdvanceRegions();
        if (rules.HasFoodStorage) SpoilFood();
        if (rules.HasCampStores)
        {
            IndexCampUpkeep();
            SpoilCampStores();
        }
        if (rules.HasGranaries) AgeGranaries();
        if (rules.HasSettlementStreets) AgeFootpaths();
        if (rules.HasTownCenters)
        {
            AgeMills();
            AgeTownHalls();
            AgeMainRoads();
        }
        if (rules.HasCouncils) CloseOffices();
        AdvanceFire(tick);
        if (rules.HasEmbers) CoolEmbers();
        GrowFruit();
        if (rules.HasFarming) GrowFields();
        if (rules.HasTownCenters) AgeFarmland();
        if (rules.HasHusbandry) TendHerds();
        if (rules.HasAges && Residents.Living.Count == 0)
        {
            if (people.LastOrDefault(p => p.Goal.Since == tick) is { } last)
                Record(last, Act.AgeEnded, $"Age {newAges.Count + 1} ended with the death of {last.Name}.", null);
            return null;
        }
        if (frontier != null) RevealPatches(frontier);
        if (recentSightings.Length < patches.Length)
            recentSightings = new Sighting?[Math.Max(patches.Length, recentSightings.Length * 2)];
        if (rules.HasSharedCare) ArrangeCare();
        if (rules.HasFamilies) IndexCareForDecisions();
        indexedLocations = false;
        indexedHomes = 0;
        if (rules.HasStreetAccess) SurveyStreets();

        // Everyone sees the same pre-harvest stocks. Walking and gathering each cost an hour.
        var partners = rules.CanTeach ? PairForLessons() : null;
        if (rules.HasRouteTeaching) ArrangeRouteLessons(partners!);
        if (rules.HasCouncils) Convene(partners!);
        if (rules.HasTraditions) TeachCustoms(partners!);
        if (rules.HasInheritance) ClaimHomes(partners!);
        if (rules.HasModularHomes) ArrangeHomeWork(partners!);
        if (rules.HasPoleSharing) SharePoles(partners!);
        if (rules.HasAspirations) ArrangeMentoring(partners!);
        if (rules.HasTradeRoutes)
        {
            ShareRoads(partners!);
            BargainOnRoad(partners!);
        }
        if (rules.HasSeafaring) ArrangeCrossings(partners!);
        if (rules.HasPortWatch) ArrangePortWatch(partners!);
        if (rules.HasWaterProtection) ArrangePractices(partners!, health: true);
        if (rules.HasTowns) ArrangeCommons(partners!);
        if (rules.HasTownCenters)
        {
            ArrangeTownHalls(partners!);
            ArrangeMainRoads(partners!);
            if (rules.HasSettlementStreets) ArrangeStreetWork(partners!);
        }
        if (rules.HasGranaries) ArrangeGranaries(partners!);
        if (rules.HasCooling) ArrangePractices(partners!, health: false);
        if (rules.HasTownCenters)
        {
            ArrangeMilling(partners!);
            ArrangeFarmland(partners!);
        }
        if (rules.HasFreight) ArrangeFreight(partners!);
        if (rules.HasMigrationPressure) ArrangeTreks(partners!);
        if (rules.HasLivelihoods) ArrangeDrying(partners!);
        List<(int Id, int Patch)> packers = [];
        List<int> requests = [];
        List<int>? wages = null;
        var plans = new (Person Person, int? Claim)[people.Length];
        int workers = DecisionWorkers ?? CampGroupCount(people.Length, Environment.ProcessorCount);
        var notes = workers > 1 && rules.HasCoastalFounders ? PlanIndependent(partners!, plans, workers) : null;
        int summerThirst = SummerThirst;
        foreach (var p in people)
        {
            // Adults precede dependents in birth order. A child follows the
            // planned step but cannot eat a portion the adult hasn't won yet.
            if (plans[p.Id].Person == null)
            {
                var guardian = Dependent(p, tick) ? plans[CarerId(p)].Person : null;
                plans[p.Id] = Decide(p, partners?[p.Id], guardian, packers, requests, summerThirst, independentOnly: false)!.Value;
            }
            else if (notes?[p.Id] is { } incidents) events.AddRange(incidents);
            if (p.Wage != null && p.Goal.Since < tick) (wages ??= []).Add(p.Id);
        }
        if (rules.CanWatch) WatchDepartures(plans);
        if (shelters != null) WatchRoofing(plans);
        indexedLocations = false;
        foreach (var plan in plans)
        {
            int id = plan.Person.Id;
            if (plan.Person.Home != people[id].Home) indexedHomes = 0;
            // A paddled course never becomes a route that someone can walk.
            var next = frontier == null || people[id].Voyage != null || plan.Person.Voyage != null ||
                people[id].Crossing != null || plan.Person.Crossing != null
                ? plan.Person : Arrive(frontier, people[id], plan.Person);
            if (rules.HasStreetAccess) next = TracePassage(people[id], next);
            people[id] = rules.HasTownCenters ? TraceMainRoad(people[id], next) : next;
        }

        // A stop to pick fruit has already ended the walk during movement.
        foreach (var group in plans.Where(p => p.Claim.HasValue).GroupBy(p => p.Claim!.Value))
            Resolve(patches[group.Key], group.Select(p => rules.HasTownCenters ? people[p.Person.Id] : p.Person).ToArray());
        if (rules.HasCouncils) CloseOffices();
        // Both wage and reserve meals see the child's hunger after this hour's update.
        if (wages != null)
            foreach (int id in wages)
            {
                var worker = people[id];
                people[id] = EatPortion(worker with { Wage = null }, RequiredCamp(worker.At), worker.Wage!);
            }
        if (requests.Count > 0) ResolveRequests(requests);
        foreach (var (id, patch) in packers) PackSurplus(people[id], patch);
        if (rules.HasFreight) FinishFreight();
        if (rules.HasMigrationPressure) FinishTrekHour();
        if (rules.HasSeafaring) FinishCrossings();
        if (rules.HasCamps) VisitCamps();
        if (rules.HasTowns) CheckTownHealth();
        if (rules.HasHomelands) RememberHomelands();
        indexedCareNextHour = null;
        if (rules.HasFamilies) WelcomeChildren();
        // Nobody dies or changes caregiver after the index is built. Newborns are missing from it.
        indexedCareHour = null;
        if (rules.HasAspirations) ReflectOnExperience();
        return history?.Remember(this);
    }

    private Person SeekWater(Person person, int thirstCost, (Cell Step, int Distance)? route = null)
    {
        var known = route ?? WaterRoute(person);
        if (known == null && rules.HasWellLifecycle)
        {
            Cell step;
            if (rules.HasWaterSearch) step = Valley.Explore(terrain, person, frontier!) ?? person.At;
            else
            {
                var reverse = Valley.Route(terrain, person, person.Base?.Site ?? Residence(person), 0, Wraps);
                step = reverse is { Distance: > 0 } walk ? walk.Step : frontier!.Neighbors(person.At)
                    .Where(at => !Frontier.Water(frontier.Terrain(at)) && person.AllowsBridgeStep(person.At, at))
                    .OrderBy(at => Valley.OnTrail(person, at)).FirstOrDefault(person.At);
            }
            var seeking = SetGoal(person, Act.SeekWater, "No known drinking water. Checking the ground I can reach.");
            return seeking with { At = step };
        }
        var bank = known ?? throw new InvalidOperationException($"No familiar riverbank for {person.Name}.");
        if (bank.Distance > 0 && KeepsGoal(person, Act.SeekWater))
            return person with { At = bank.Step };
        string heat = CurrentSeason == Season.Summer
            ? $"Summer heat. Thirst rises by {thirstCost} an hour here. "
            : bank.Distance > 0 && thirstCost > 2 ? "Heat doubled the cost of an hour here. " : "";
        if (bank.Distance == 0)
        {
            string source = "river";
            if (rules.HasOutposts && WellAt(person.At))
                source = $"{WellName(person.At)} at ({person.At.X}, {person.At.Y})";
            else if (Wraps)
            {
                var water = frontier!.Shore(person.At) ?? throw new InvalidOperationException("Missing drinking water.");
                source = $"{Frontier.Name(water.Code)} at ({water.Site.X}, {water.Site.Y})";
            }
            return SetGoal(person with { Thirst = 0 }, Act.Drank,
                $"{heat}Drank at the {source}. Thirst fell from {person.Thirst} to 0.");
        }

        string target = Wraps ? "fresh water" : "riverbank";
        string reason = rules.HasStreetAccess
            ? $"{heat}Thirst reached {person.Thirst}. My route to {target} takes {Steps(bank.Distance)}."
            : $"{heat}Thirst reached {person.Thirst}. The nearest familiar {target} is {Steps(bank.Distance)} away.";
        person = SetGoal(person, Act.SeekWater, reason);
        return person with { At = bank.Step };
    }

    private static bool MayWorkOnShelter(Person person) =>
        person.Goal.Code != Act.Resting && person.Fatigue is >= Tired and < 2 * Tired;

    private Person SeekCover(Person person)
    {
        if (person.Base is { } camp) return ReturnToCamp(person, camp);
        if (rules.HasCamps && person.Goal.Code == Act.Ate &&
            person.Fatigue >= Tired && person.At != Residence(person) && !Frontier.InVale(person.At))
            return MakeCamp(person);

        var bed = shelters?[person.PlotId];
        bool covered = bed?.Covered == true;
        if (person.At != Residence(person))
        {
            var home = Valley.Route(terrain, person, Residence(person), 0, Wraps)
                ?? throw new InvalidOperationException($"No route back to {person.Name}'s cover.");
            if (KeepsGoal(person, Act.ReturningToCover))
                return person with { At = home.Step };
            string reason = person.Fatigue >= Tired
                ? $"Fatigue reached {person.Fatigue}. Heading home to sleep under the {(covered ? "roof" : "trees")}."
                : "Food and water can wait. Walking back to familiar shelter.";
            person = SetGoal(person, Act.ReturningToCover, reason);
            return person with { At = home.Step };
        }

        if (person.Fatigue < Tired && person.Goal.Code != Act.Resting)
            return SetGoal(person, Act.AtCover, covered
                ? "Awake under the roof. Food and water can wait."
                : "Awake under the trees. Food and water can wait.");

        if (bed != null && MayWorkOnShelter(person) && WorkOnShelter(person, bed) is { } working) return working;

        // Rest offsets this hour's effort before recovering fatigue.
        bool enclosed = rules.HasModularHomes && covered && bed?.Walled == true;
        bool closed = covered && bed?.Dwelling?.Door != null;
        int fatigue = Math.Max(0, person.Fatigue - 1 - (closed ? 16 : enclosed ? 14 : covered ? 12 : 8));
        var rested = person with { Fatigue = fatigue };
        if (covered)
            return SetGoal(rested, fatigue == 0 ? Act.Rested : Act.Resting,
                (closed ? "Out of the wind behind the closed door." :
                    enclosed ? "Out of the wind behind the wall." : "Under the supported roof at home.") +
                $" Recovered {person.Fatigue - 1 - fatigue} fatigue.");
        return fatigue == 0
            ? SetGoal(rested, Act.Rested, "Woke under the trees with no fatigue.")
            : SetGoal(rested, Act.Resting, $"Fatigue reached {person.Fatigue}. Sleeping at familiar cover.");
    }

    private (Person Person, int? Claim) SeekFood(Person person)
    {
        if (frontier != null && person.Memory.All(m => m.Portions == 0) &&
            (person.Goal.Code is Act.Scouting or Act.FollowingLead || person.Memory.All(m => tick - m.Tick < RevisitHours)))
            return (Scout(frontier, person), null);

        // An old empty sighting is a reason to check again, never evidence of new fruit.
        var routes = FoodRoutes(person)
            .OrderBy(c => c.Walk.Distance)
            .ThenBy(c => c.Sight.PatchId)
            .ToArray();
        // A sailor may still remember the far bank. A sighting with no
        // walking route cannot keep a hungry person waiting on this one.
        if (rules.HasBoats && (routes.Length == 0 ||
            person.Goal.Code is Act.Scouting or Act.FollowingLead && routes.All(c => c.Sight.Portions == 0)))
            return (Scout(frontier!, person, unreachable: true), null);
        if (routes.Length == 0)
            return (SetGoal(person, Act.WaitingForFruit, "The familiar patches were empty too recently to check again."), null);

        var nearest = routes[0];
        int shortest = nearest.Walk.Distance;
        var choice = person.Detour == 0 || person.Hunger == 100 ? nearest : routes
            .TakeWhile(c => c.Walk.Distance <= shortest + person.Detour)
            .MaxBy(c => c.Sight.Portions);
        var walk = choice.Walk;
        if (walk.Distance == 0)
            return (person, choice.Patch.Id);

        bool checking = choice.Sight.Portions == 0;
        var action = checking ? Act.CheckFood : Act.SeekFood;
        if (!KeepsGoal(person, action, choice.Patch.Id))
        {
            string need = person.Hunger < Hungry && ChildOf(person.Id, tick) is { } child
                ? $"{child.Name} needs food." : "Hungry.";
            string walkLabel = rules.HasStreetAccess ? "Known walk to food" : "Shortest known walk to food";
            string reason = checking
                ? $"{need} The patch was empty at hour {choice.Sight.Tick}. A day has passed; checking for new fruit."
                : choice.Patch.Id == nearest.Patch.Id
                    ? $"{need} {Evidence(choice.Patch, choice.Sight)} {walkLabel}: {Steps(walk.Distance)}."
                    : $"{need} {Evidence(choice.Patch, choice.Sight)} " +
                      $"Last saw {Portions(nearest.Sight.Portions)} at {nearest.Patch.Name}, {Steps(shortest)} away. " +
                      $"Walking {Steps(walk.Distance)} for the better prospect.";
            person = SetGoal(person, action, reason, choice.Patch.Id);
        }
        var walker = person with { At = walk.Step };
        return (rules.HasHusbandry ? Ride(walker, choice.Patch.Site) : walker, null);
    }

    private static bool CanSpareThird(Person p) => p.Hunger < Hungry + MealSize - ShareSize;

    private static int AfterMeal(Person p, bool shared) =>
        Math.Max(0, p.Hunger - MealSize + (shared ? ShareSize : 0));

    private void Resolve(Patch patch, Person[] claims)
    {
        // Rotate among the people here. A distant discovery must not move the first claim.
        int offset = rules.HasLocalIdentities ? frontier!.Sample(patch.Site.X, patch.Site.Y, 105) : patch.Id;
        int first = (int)(((long)seed + tick + offset) % claims.Length);
        int taken = Math.Min(claims.Length, patch.Portions);
        var after = patch with { Portions = patch.Portions - taken };
        patches[patch.Id] = after;
        Person? recipient = null;
        for (int i = 0; i < claims.Length; i++)
        {
            var person = claims[(first + i) % claims.Length];
            person = Remember(person, after);
            if (i < taken)
            {
                var child = ChildOf(person.Id, tick + 1);
                bool canShare = CanSpareThird(person);
                bool feedChild = canShare && child is { Hunger: >= ShareSize };
                if (rules.HasFoodSharing && i == taken - 1 && taken < claims.Length && canShare && !feedChild)
                    recipient = FindRecipient(person, claims, first, taken, patch.Id);
                int hunger = AfterMeal(person, feedChild || recipient != null);
                string competition = claims.Length > 1 ? $" Claim {i + 1} of {claims.Length}." : "";
                if (recipient != null)
                {
                    people[person.Id] = MealGoal(person with { Hunger = hunger }, Act.Offer, recipient, patch.Id,
                        $"{Offering(recipient, patch)} Hunger fell from {person.Hunger} to {hunger}.{competition}");
                    continue;
                }
                var meal = feedChild ? Act.SavedShare : person.Expedition != null ? Act.TrailMeal :
                    rules.HasTimberRules && person.Base == null && !Frontier.InVale(person.At) &&
                    person.Goal.Code is Act.SeekWood or Act.Discover ? Act.TrailMeal : Act.Ate;
                string reserved = feedChild ? $" Set aside a third for {child!.Name}." : "";
                people[person.Id] = SetGoal(person with { Hunger = hunger }, meal,
                    $"Took one portion at {patch.Name}.{reserved} Hunger fell from {person.Hunger} to {hunger}.{competition}", patch.Id);
            }
            else
            {
                var last = claims[(first + taken - 1) % claims.Length];
                people[person.Id] = person.Id == recipient?.Id
                    ? MealGoal(person, Act.WaitForShare, last, patch.Id, Waiting(last, patch))
                    : SetGoal(person, Act.MissedOut,
                        $"{last.Name} took the last portion at {patch.Name}. Time to reconsider.", patch.Id);
            }
        }
    }

    // Memories stay in discovery ID order, including when an older patch is first seen late.
    private static int SightIndex(Sighting[] memory, int id)
    {
        int low = 0, high = memory.Length;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (memory[mid].PatchId < id) low = mid + 1;
            else high = mid;
        }
        return low;
    }

    private static Sighting KnownFruit(Person person, int id)
    {
        int index = SightIndex(person.Memory, id);
        return index < person.Memory.Length && person.Memory[index].PatchId == id
            ? person.Memory[index] : throw new InvalidOperationException($"Missing sighting of patch {id} for {person.Name}.");
    }

    private Person Remember(Person person, Patch patch) =>
        person with { Memory = RememberSight(person, CurrentSighting(patch), out _) };

    private static Sighting[] RememberSight(Person person, Sighting sight, out Sighting? old)
    {
        // A long journey can leave hundreds of ordered sightings. Replace
        // just the one sighting, retaining the previous snapshot's array.
        var known = person.Memory;
        int index = SightIndex(known, sight.PatchId);
        bool replace = index < known.Length && known[index].PatchId == sight.PatchId;
        old = replace ? known[index] : null;
        var updated = new Sighting[known.Length + (replace ? 0 : 1)];
        known.AsSpan(0, index).CopyTo(updated);
        updated[index] = sight;
        known.AsSpan(replace ? index + 1 : index).CopyTo(updated.AsSpan(index + 1));
        return updated;
    }

    // Camping needs the actual hour of a meal. Likewise, a second road
    // lesson or invitation must still reserve this hour before rack study.
    private bool KeepsGoal(Person person, Act action, int? patchId = null, CropSource? crop = null,
        int? glazedAt = null) =>
        crop == null && person.Goal.Code == action && person.Goal.PatchId == patchId &&
        !(rules.HasCamps && action == Act.Ate) &&
        !(rules.HasConstruction && action == Act.SleepUnderRoof && person.Goal.GlazedAt != glazedAt) &&
        !(rules.HasRackStudy && action is Act.TaughtRoad or Act.SharedChart) &&
        action != Act.TaughtSmelting && (action < Act.BuiltGranary || action == Act.Marching) &&
        action is not (Act.Teach or Act.TakeIn or Act.Voted or Act.ToldRoute or Act.TimberStop or
            Act.StockedCamp or Act.CampMeal or Act.CampShare or Act.CaughtGoat) &&
        !(action == Act.InCare && person.Caregiver?.Since > person.Goal.Since);

    private Person SetGoal(Person person, Act action, string reason, int? patchId = null, Cell? campSite = null,
        CropSource? crop = null, int? glazedAt = null)
    {
        if (KeepsGoal(person, action, patchId, crop, glazedAt)) return person;
        string label = action is Act.SeekFood or Act.CheckFood
            ? $"{action.Label()} {patches[patchId!.Value].Name}" : action.Label();
        events.Add(new Incident(tick, person.Id, action, reason, patchId) { Kind = label, CampSite = campSite, Crop = crop });
        return person with { Goal = new(action, reason, tick, patchId) { Action = label, GlazedAt = glazedAt } };
    }

    private void Record(Person person, Act kind, string detail, int? patchId, Cell? campSite = null, CropSource? crop = null) =>
        events.Add(new Incident(tick, person.Id, kind, detail, patchId) { CampSite = campSite, Crop = crop });

    private static string Portions(int n) => n == 1 ? "1 portion" : $"{n} portions";
    private static string Steps(int n) => n == 1 ? "one step" : $"{n} steps";
    private static string Evidence(Patch patch, Sighting sight) =>
        $"Saw {Portions(sight.Portions)} at {patch.Name} at hour {sight.Tick}.";
}
