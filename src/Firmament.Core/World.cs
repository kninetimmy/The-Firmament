using System.Collections.Immutable;

namespace Firmament.Core;

public sealed partial class World
{
    public const int DemoSeed = 1407;
    public const int Hungry = 40;
    private const int MealSize = 60;
    private const int Thirsty = 48;
    private const int Tired = 24;
    private const int RevisitHours = 24;
    private readonly string rules;
    private readonly int seed;
    private readonly string[] terrain;
    private Patch[] patches;
    private readonly Frontier? frontier;
    private Person[] people;
    private ImmutableList<Incident>.Builder events = ImmutableList.CreateBuilder<Incident>();
    private int tick;

    private bool HasCamps => rules is Frontier.Rules or Frontier.Seasonal or Frontier.Shelters || Wraps;
    private bool Wraps => Frontier.IsPlanet(rules);
    private bool CanTeach => rules == Frontier.Teaching || Frontier.HasLifetimes(rules);
    private bool HasSharedCamps => rules == Frontier.SharedCamps || CanTeach;
    private bool HasRiverbanks => rules == Frontier.Riverbanks || HasSharedCamps;
    private bool CanMigrate => rules == Frontier.Migration || HasRiverbanks;
    private bool CanWatch => rules == Frontier.Watching || HasCamps;
    private Season? CurrentSeason => Frontier.SeasonAt(rules, tick);

    public World(int seed = DemoSeed, bool regrowth = true, bool firstWeek = false, bool explore = false,
        bool seasons = false, bool shelters = false, bool planet = false, bool migration = false,
        bool riverbanks = false, bool sharedCamps = false, bool teaching = false, bool lifetimes = false,
        bool timber = false, bool families = false, bool sharedCare = false, bool foodSharing = false,
        bool foodStorage = false, bool firstFire = false, bool riverJourneys = false, bool routeTeaching = false,
        bool embers = false, bool campStores = false, bool ages = false, bool reserves = false, bool councils = false,
        bool campFamilies = false, bool inheritance = false, bool expeditions = false, bool settlements = false,
        bool timberRegrowth = false, bool poleSharing = false, bool foodAndWater = false, bool trust = false,
        bool trade = false, bool traditions = false)
        : this(seed, regrowth, traditions ? Frontier.Traditions : trade ? Frontier.Trade :
            trust ? Frontier.Trust : foodAndWater ? Frontier.FoodAndWater :
            poleSharing ? Frontier.PoleSharing : timberRegrowth ? Frontier.TimberRegrowth :
            settlements ? Frontier.Settlements : expeditions ? Frontier.Expeditions :
            inheritance ? Frontier.Inheritance : campFamilies ? Frontier.CampFamilies :
            councils ? Frontier.Councils : reserves ? Frontier.Reserves : ages ? Frontier.Ages :
            campStores ? Frontier.CampStores : embers ? Frontier.Embers :
            routeTeaching ? Frontier.RouteTeaching : riverJourneys ? Frontier.RiverJourneys :
            firstFire ? Frontier.FirstFire : foodStorage ? Frontier.FoodStorage :
            foodSharing ? Frontier.FoodSharing : sharedCare ? Frontier.SharedCare :
            families ? Frontier.Families : timber ? Frontier.Timber :
            lifetimes ? Frontier.Lifetimes : teaching ? Frontier.Teaching :
            sharedCamps ? Frontier.SharedCamps : riverbanks ? Frontier.Riverbanks :
            migration ? Frontier.Migration : planet ? Frontier.Planet :
            shelters ? Frontier.Shelters : seasons ? Frontier.Seasonal :
            explore ? Frontier.Rules : firstWeek ? "valley-2" : "valley-3")
    {
        if (frontier != null && firstWeek) throw new ArgumentException("The first week has no frontier.");
        history = new ReplayIndex();
    }

    private World(int seed, bool regrowth, string rules)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        bool explore = Frontier.IsFrontier(rules);
        bool firstWeek = rules == "valley-2";
        this.seed = seed;
        this.rules = rules;
        frontier = explore ? new Frontier(seed, Wraps) : null;
        terrain = Valley.Landscape(seed);
        patches = Valley.Food(seed, regrowth, firstWeek, explore);
        people = Valley.Founders(patches, firstWeek);
        if (HasCamps) Valley.LinkFamilies(people);
        if (Frontier.HasLifetimes(rules)) SetBirthHours();
        if (rules == Frontier.Shelters || Wraps) shelters = people.Select(p => frontier!.Bed(p.Home)).ToArray();
        if (Frontier.HasFire(rules)) lightning = Strike(frontier!, people.Length);
        foreach (var p in people)
            foreach (var sight in p.Memory)
                Record(p, "Saw", Evidence(patches[sight.PatchId], sight), sight.PatchId);
    }

    public Snapshot Observe() => Capture(history);

    private Snapshot Capture(ReplayIndex? index = null) => new(rules, seed, tick, [.. terrain],
        [.. patches], people.Select(CopyPerson).ToArray(), events.ToImmutable())
    {
        History = index,
        NewAges = Frontier.HasAges(rules) ? [.. newAges] : null,
        Camps = HasCamps ? camps.Select(c => c.Copy()).ToArray() : null,
        Shelters = shelters?.Select(s => s.Copy()).ToArray(),
        Fire = fires.FirstOrDefault(),
        Kindled = fires.Count > 1 ? [.. fires.Skip(1)] : null,
        Fellings = Frontier.HasTimberRules(rules) ? [.. fellings] : null
    };

    private static Person CopyPerson(Person p) =>
        p with
        {
            Memory = [.. p.Memory],
            Encounters = p.Encounters?.ToArray(),
            Trail = p.Trail?.ToArray(),
            Sites = p.Sites?.ToArray(),
            Trip = p.Trip?.Copy(),
            Directions = p.Directions?.Copy()
        };

    public void Advance()
    {
        tick++;
        if (Frontier.HasLifetimes(rules)) EndLives();
        if (HasSharedCamps) DecayShelters(tick);
        if (Frontier.HasTimberRules(rules)) WeatherRoofs(tick);
        if (Frontier.HasFoodStorage(rules)) SpoilFood();
        if (Frontier.HasCampStores(rules)) SpoilCampStores();
        if (Frontier.HasCouncils(rules)) CloseOffices();
        AdvanceFire(tick);
        if (Frontier.HasEmbers(rules)) CoolEmbers();
        bool winter = CurrentSeason == Season.Winter;
        for (int i = 0; i < patches.Length; i++)
            patches[i] = patches[i].Grow(tick, winter);
        if (Frontier.HasAges(rules) && people.All(p => p.Dead))
        {
            if (people.LastOrDefault(p => p.Goal.Since == tick) is { } last)
                Record(last, "Age ended", $"Age {newAges.Count + 1} ended with the death of {last.Name}.", null);
            return;
        }
        if (frontier != null) RevealPatches(frontier);
        if (Frontier.HasSharedCare(rules)) ArrangeCare();

        // Everyone sees the same pre-harvest stocks. Walking and gathering each cost an hour.
        var partners = CanTeach ? PairForLessons() : null;
        if (Frontier.HasRouteTeaching(rules)) ArrangeRouteLessons(partners!);
        if (Frontier.HasCouncils(rules)) Convene(partners!);
        if (rules == Frontier.Traditions) TeachCustoms(partners!);
        if (Frontier.HasInheritance(rules)) ClaimHomes(partners!);
        if (Frontier.HasPoleSharing(rules)) SharePoles(partners!);
        List<(int Id, int Patch)> packers = [];
        List<int> requests = [];
        var plans = new (Person Person, int? Claim)[people.Length];
        foreach (var p in people)
        {
            // Adults precede dependents in birth order. A child follows the
            // planned step but cannot eat a portion the adult hasn't won yet.
            var guardian = Dependent(p, tick) ? plans[CarerId(p)].Person : null;
            plans[p.Id] = Decide(p, partners?[p.Id], guardian, packers, requests);
        }
        if (CanWatch) WatchDepartures(plans);
        if (shelters != null) WatchRoofing(plans);
        foreach (var plan in plans)
        {
            int id = plan.Person.Id;
            people[id] = frontier == null ? plan.Person : Arrive(frontier, people[id], plan.Person);
        }

        foreach (var group in plans.Where(p => p.Claim.HasValue).GroupBy(p => p.Claim!.Value))
            Resolve(patches[group.Key], group.Select(p => p.Person).ToArray());
        if (Frontier.HasCouncils(rules)) CloseOffices();
        if (requests.Count > 0) ResolveRequests(requests);
        foreach (var (id, patch) in packers) PackSurplus(people[id], patch);
        if (HasCamps) VisitCamps();
        if (Frontier.HasFamilies(rules)) WelcomeChildren();
        history?.Remember(this);
    }

    private int HourlyThirst(char terrainHere) =>
        Frontier.ThirstCost(terrainHere) + (CurrentSeason == Season.Summer ? 1 : 0);

    private (Person Person, int? Claim) Decide(Person previous, Person? partner, Person? guardian,
        List<(int Id, int Patch)> packers, List<int> requests)
    {
        if (previous.Dead) return (previous, null);
        int thirstCost = HourlyThirst(frontier?.Terrain(previous.At) ?? '.');
        var person = previous with
        {
            Lead = previous.Lead is { } lead && tick - lead.Tick < RevisitHours ? lead : null,
            Hunger = Math.Min(100, previous.Hunger + (guardian == null || (tick - previous.BornAt) % 3 == 0 ? 1 : 0)),
            Thirst = Math.Min(100, previous.Thirst + thirstCost),
            Fatigue = Math.Min(100, previous.Fatigue + 1)
        };
        foreach (var patch in patches)
        {
            if (person.At.Distance(patch.Site, Wraps) > 1)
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

        if (fires.Count > 0) person = NoticeFire(person);
        if (person.Base is { } camp) person = ReconsiderCamp(person, camp);
        if (previous.Goal.Action is TaughtCustom or LearnedCustom && previous.Goal.Since == tick)
            return (person, null);
        if (guardian != null) return (Accompany(person, guardian, partner), null);
        if (previous.Goal.Action == Reclaimed && previous.Goal.Since == tick)
            return (person with { At = Residence(person) }, null);
        if (previous.Goal.Action is TakeIn or Voted or GavePole or GotPole or Bought or Sold or NoDeal &&
            previous.Goal.Since == tick)
            return (person, null);
        if (previous.Goal.Action is ToldRoute or HeardRoute && previous.Goal.Since == tick)
            return (person with { Fatigue = person.Fatigue + 1 }, null);
        if (previous.Goal.Action is SavedShare or StoredShare or CampShare && ChildOf(person.Id, tick) is { } child)
            return (SetGoal(person, Feed, Feeding(child), previous.Goal.PatchId), null);
        if (previous.Goal.Action is Offer or WaitForShare && previous.Goal.MealPartnerId is int id &&
            !people[id].Dead)
            return (HandOver(person, people[id]), null);

        if (person.Trip is { EndedAt: null } trip) return TravelRiver(person, trip, thirstCost);
        if (person.Trip?.EndedAt == tick - 1 && previous.Goal.Action == "Ate")
            return (MakeCamp(person, river: true), null);
        if (person.Expedition is { } expedition) return ContinueExpedition(person, expedition, thirstCost);

        if (person.Thirst >= Thirsty && person.Hunger < 100)
        {
            if (Frontier.HasFoodAndWater(rules) && person.Hunger >= Hungry && FruitInReach(person) is { } fruit)
                return ChooseFoodOrWater(person, fruit, thirstCost);
            return (SeekWater(person, thirstCost), null);
        }
        if (person.Hunger >= Hungry || ChildOf(person.Id, tick) is { Hunger: >= Hungry })
        {
            // A starving forager can eat within reach, but cannot start another trip.
            if (Frontier.HasReserves(rules) && CanRequest(person))
            {
                requests.Add(person.Id);
                return (person, null);
            }
            if (Frontier.HasCampStores(rules) && EatAtCamp(person) is { } fed) return (fed, null);
            if (person.Provision is { StoredAt: not null } meal && (person.At == Residence(person) || person.Hunger < 100))
                return (RetrieveFood(person, meal), null);
            if (person.Hunger == 100 && !person.Memory.Any(m => m.Tick == tick && m.Portions > 0))
                return (SetGoal(person, "Out of leads", "Too hungry to walk. No food is within arm's reach."), null);
            return SeekFood(person);
        }
        if (partner != null) return (TakeLesson(person, partner), null);
        if (person.Provision is { StoredAt: null } load) return (BringFood(person, load), null);
        if (person.Ember != null) return (BringEmber(person, person.Ember), null);
        if (fires.Count > 0 && TendFire(person) is { } tending) return (tending, null);
        if (Frontier.HasJourneys(rules) && Depart(person) is { } traveler) return (traveler, null);
        if (Frontier.HasFoodStorage(rules) && CanPack(person) ||
            Frontier.HasCampStores(rules) && CanStockCamp(person, packers))
        {
            packers.Add((person.Id, person.Base?.PatchId ?? person.Goal.PatchId!.Value));
            return (person, null);
        }
        if (Frontier.HasTimberRules(rules) && TimberDecision(person, packers) is { } timber) return timber;
        return (SeekCover(person), null);
    }

    private Person SeekWater(Person person, int thirstCost, (Cell Step, int Distance)? route = null)
    {
        var bank = route ?? Valley.ToWater(terrain, person, frontier)
            ?? throw new InvalidOperationException($"No familiar riverbank for {person.Name}.");
        string heat = CurrentSeason == Season.Summer
            ? $"Summer heat. Thirst rises by {thirstCost} an hour here. "
            : bank.Distance > 0 && thirstCost > 2 ? "Heat doubled the cost of an hour here. " : "";
        if (bank.Distance == 0)
        {
            string source = "river";
            if (Wraps)
            {
                var water = frontier!.Shore(person.At) ?? throw new InvalidOperationException("Missing drinking water.");
                source = $"{Frontier.Name(water.Code)} at ({water.Site.X}, {water.Site.Y})";
            }
            return SetGoal(person with { Thirst = 0 }, "Drank",
                $"{heat}Drank at the {source}. Thirst fell from {person.Thirst} to 0.");
        }

        string target = Wraps ? "fresh water" : "riverbank";
        string reason = $"{heat}Thirst reached {person.Thirst}. The nearest familiar {target} is {Steps(bank.Distance)} away.";
        person = SetGoal(person, "Seeking water", reason);
        return person with { At = bank.Step };
    }

    private Person SeekCover(Person person)
    {
        if (person.Base is { } camp) return ReturnToCamp(person, camp);
        if (HasCamps && person.Goal.Action == "Ate" &&
            person.Fatigue >= Tired && person.At != Residence(person) && !Frontier.InVale(person.At))
            return MakeCamp(person);

        var bed = shelters?[person.PlotId];
        bool covered = bed?.Covered == true;
        if (person.At != Residence(person))
        {
            var home = Valley.Route(terrain, person, Residence(person), 0, Wraps)
                ?? throw new InvalidOperationException($"No route back to {person.Name}'s cover.");
            string reason = person.Fatigue >= Tired
                ? $"Fatigue reached {person.Fatigue}. Heading home to sleep under the {(covered ? "roof" : "trees")}."
                : "Food and water can wait. Walking back to familiar shelter.";
            person = SetGoal(person, "Returning to cover", reason);
            return person with { At = home.Step };
        }

        if (person.Fatigue < Tired && person.Goal.Action != "Resting")
            return SetGoal(person, "At cover", covered
                ? "Awake under the roof. Food and water can wait."
                : "Awake under the trees. Food and water can wait.");

        if (bed != null && person.Goal.Action != "Resting" && person.Fatigue < 2 * Tired &&
            WorkOnShelter(person, bed) is { } working) return working;

        // Rest offsets this hour's effort before recovering fatigue.
        int fatigue = Math.Max(0, person.Fatigue - 1 - (covered ? 12 : 8));
        var rested = person with { Fatigue = fatigue };
        if (covered)
            return SetGoal(rested, fatigue == 0 ? "Rested" : "Resting",
                $"Under the supported roof at home. Recovered {person.Fatigue - 1 - fatigue} fatigue.");
        return fatigue == 0
            ? SetGoal(rested, "Rested", "Woke under the trees with no fatigue.")
            : SetGoal(rested, "Resting", $"Fatigue reached {person.Fatigue}. Sleeping at familiar cover.");
    }

    private (Person Person, int? Claim) SeekFood(Person person)
    {
        if (frontier != null && person.Memory.All(m => m.Portions == 0) &&
            (person.Goal.Action is "Scouting" or "Following a lead" || person.Memory.All(m => tick - m.Tick < RevisitHours)))
            return (Scout(frontier, person), null);

        // An old empty sighting is a reason to check again, never evidence of new fruit.
        var routes = person.Memory.Where(m => m.Portions > 0 || tick - m.Tick >= RevisitHours)
            .Select(m => (Sight: m, Patch: patches[m.PatchId],
                Walk: Valley.Route(terrain, person, patches[m.PatchId].Site, 1, Wraps)))
            .Where(c => c.Walk.HasValue)
            .Select(c => (c.Sight, c.Patch, Walk: c.Walk!.Value))
            .OrderBy(c => c.Walk.Distance)
            .ThenBy(c => c.Sight.PatchId)
            .ToArray();
        if (routes.Length == 0)
            return (SetGoal(person, "Waiting for fruit", "The familiar patches were empty too recently to check again."), null);

        var nearest = routes[0];
        int shortest = nearest.Walk.Distance;
        var choice = person.Detour == 0 || person.Hunger == 100 ? nearest : routes
            .TakeWhile(c => c.Walk.Distance <= shortest + person.Detour)
            .MaxBy(c => c.Sight.Portions);
        var walk = choice.Walk;
        if (walk.Distance == 0)
            return (person, choice.Patch.Id);

        bool checking = choice.Sight.Portions == 0;
        string need = person.Hunger < Hungry && ChildOf(person.Id, tick) is { } child
            ? $"{child.Name} needs food." : "Hungry.";
        string reason = checking
            ? $"{need} The patch was empty at hour {choice.Sight.Tick}. A day has passed; checking for new fruit."
            : choice.Patch.Id == nearest.Patch.Id
                ? $"{need} {Evidence(choice.Patch, choice.Sight)} Shortest known walk to food: {Steps(walk.Distance)}."
                : $"{need} {Evidence(choice.Patch, choice.Sight)} " +
                  $"Last saw {Portions(nearest.Sight.Portions)} at {nearest.Patch.Name}, {Steps(shortest)} away. " +
                  $"Walking {Steps(walk.Distance)} for the better prospect.";
        string action = checking ? "Checking" : "Seeking";
        person = SetGoal(person, $"{action} {choice.Patch.Name}", reason, choice.Patch.Id);
        return (person with { At = walk.Step }, null);
    }

    private static bool CanSpareThird(Person p) => p.Hunger < Hungry + MealSize - ShareSize;

    private static int AfterMeal(Person p, bool shared) =>
        Math.Max(0, p.Hunger - MealSize + (shared ? ShareSize : 0));

    private void Resolve(Patch patch, Person[] claims)
    {
        // Rotate priority in stable ID order; record the result even for an unsuccessful claim.
        int first = (int)(((long)seed + tick + patch.Id) % claims.Length);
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
                if (Frontier.HasFoodSharing(rules) && i == taken - 1 && taken < claims.Length && canShare && !feedChild)
                    recipient = FindRecipient(person, claims, first, taken, patch.Id);
                int hunger = AfterMeal(person, feedChild || recipient != null);
                string competition = claims.Length > 1 ? $" Claim {i + 1} of {claims.Length}." : "";
                if (recipient != null)
                {
                    people[person.Id] = MealGoal(person with { Hunger = hunger }, Offer, recipient, patch.Id,
                        $"{Offering(recipient, patch)} Hunger fell from {person.Hunger} to {hunger}.{competition}");
                    continue;
                }
                string meal = feedChild ? SavedShare : person.Expedition != null ? TrailMeal :
                    Frontier.HasTimberRules(rules) && person.Base == null && !Frontier.InVale(person.At) &&
                    person.Goal.Action is SeekWood or Discover ? TrailMeal : "Ate";
                string reserved = feedChild ? $" Set aside a third for {child!.Name}." : "";
                people[person.Id] = SetGoal(person with { Hunger = hunger }, meal,
                    $"Took one portion at {patch.Name}.{reserved} Hunger fell from {person.Hunger} to {hunger}.{competition}", patch.Id);
            }
            else
            {
                var last = claims[(first + taken - 1) % claims.Length];
                people[person.Id] = person.Id == recipient?.Id
                    ? MealGoal(person, WaitForShare, last, patch.Id, Waiting(last, patch))
                    : SetGoal(person, "Missed out",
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

    private Person SetGoal(Person person, string action, string reason, int? patchId = null, Cell? campSite = null)
    {
        // A second meal at the same tree is a new outcome. Camping needs
        // the actual hour of that meal, even when the goal didn't change.
        if (person.Goal.Action == action && person.Goal.PatchId == patchId &&
            !(HasCamps && action == "Ate") && action is not (Teach or TakeIn or Voted or ToldRoute or StockedCamp or CampMeal or CampShare) &&
            !(action is Sleep or TimberStop or "In care" && person.Goal.Reason != reason))
            return person;
        Record(person, action, reason, patchId, campSite);
        return person with { Goal = new(action, reason, tick, patchId) };
    }

    private void Record(Person person, string kind, string detail, int? patchId, Cell? campSite = null) =>
        events.Add(new Incident(tick, person.Id, kind, detail, patchId) { CampSite = campSite });

    private static string Portions(int n) => n == 1 ? "1 portion" : $"{n} portions";
    private static string Steps(int n) => n == 1 ? "one step" : $"{n} steps";
    private static string Evidence(Patch patch, Sighting sight) =>
        $"Saw {Portions(sight.Portions)} at {patch.Name} at hour {sight.Tick}.";
}
