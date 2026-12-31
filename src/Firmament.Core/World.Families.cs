namespace Firmament.Core;

public sealed partial class World
{
    private const int ShareSize = MealSize / 3;
    private const int LearningAge = 4 * Frontier.HoursPerYear;
    internal const int IndependentAge = 12 * Frontier.HoursPerYear;
    private static readonly string[] Names = ["Fen", "Iris", "Kit", "Mina", "Roan", "Sol", "Tess", "Uma",
        "Alba", "Brin", "Clove", "Dev", "Eira", "Fennel", "Gale", "Hazel", "Indra", "Jem", "Keir", "Linden"];

    // Only people born during observation start out dependent. The founding
    // parent links describe two generations who were already adults.
    private static bool Dependent(Person p, int hour) =>
        p.BornAt is > 0 && hour >= p.BornAt && hour - p.BornAt < IndependentAge;

    private static bool CanLearn(Person p, int hour) =>
        p.BornAt is not > 0 || hour - p.BornAt >= LearningAge;

    private static int CarerId(Person child) => child.Caregiver?.PersonId ?? child.ParentId!.Value;

    private int?[] childByCarer = [];
    private int? indexedCareHour;
    private int?[] childByCarerNextHour = [];
    private int? indexedCareNextHour;

    private static bool NeedsCare(Person child, int hour) =>
        Dependent(child, hour) && (!child.Dead || child.Goal.Since > hour);

    private void IndexCareForDecisions()
    {
        if (childByCarer.Length != people.Length)
        {
            childByCarer = new int?[people.Length];
            childByCarerNextHour = new int?[people.Length];
        }
        else
        {
            Array.Clear(childByCarer);
            Array.Clear(childByCarerNextHour);
        }

        // Meals may set aside a share for a child who still needs care next
        // hour. Age at that hour separately; return the current person by ID.
        int nextHour = tick + 1;
        foreach (var child in people)
        {
            if (child.BornAt is not > 0) continue;
            if (NeedsCare(child, tick)) childByCarer[CarerId(child)] ??= child.Id;
            if (NeedsCare(child, nextHour)) childByCarerNextHour[CarerId(child)] ??= child.Id;
        }
        indexedCareHour = tick;
        indexedCareNextHour = nextHour;
    }

    private Person? ChildOf(int adult, int hour)
    {
        if (!rules.HasFamilies) return null;
        if (hour == indexedCareHour) return childByCarer[adult] is int id ? people[id] : null;
        if (hour == indexedCareNextHour) return childByCarerNextHour[adult] is int nextId ? people[nextId] : null;

        // Restore checks past relationships, outside the tick's indexes.
        foreach (var child in people)
            if (NeedsCare(child, hour) && CarerId(child) == adult) return child;
        return null;
    }

    private bool FamilyDay(Person p, int hour)
    {
        int age = (hour - p.BornAt!.Value) / Frontier.HoursPerYear;
        if (age < 20 || age > (rules.HasGenerations ? 43 : 39)) return false;
        var birthplace = p.BirthHome ?? p.Home;
        int day = 7 + frontier!.Sample(birthplace.X, birthplace.Y, 33) % 21;
        int today = hour % Frontier.HoursPerYear / 24;
        return today == day || rules.HasGenerations && today == (day + 14) % 28;
    }

    // Plots are reserved immediately. Only a birth under a shared roof prompts
    // another headcount. A private birth joins the next count when it is taken.
    private sealed class Births
    {
        internal readonly List<Person> Children = [];
        internal readonly List<ShelterPlot> Beds = [];
        internal readonly HashSet<Cell> Plots = [];
        private readonly Dictionary<Cell, int> atSite = [];
        private int counted;

        internal int CountAt(Cell site, bool refresh)
        {
            while (refresh && counted < Children.Count)
            {
                var at = Children[counted++].At;
                atSite[at] = atSite.GetValueOrDefault(at) + 1;
            }
            return atSite.GetValueOrDefault(site);
        }
    }

    private (Person Child, int? FormerPlot, string? Reservation)? NewChild(Person parent, int hour,
        Cell? campSite = null, Births? births = null)
    {
        // Reserve a separate plot for independence without duplicating a
        // parent's roof or its remaining wood. The child travels with the parent.
        var birthplace = campSite ?? Residence(parent);
        bool local = Frontier.InVale(birthplace);
        bool Land(Cell cell) => local
            ? Valley.Familiar(birthplace, cell) && (birthplace.X < 13) == (cell.X < 13) && terrain[cell.Y][cell.X] == '.'
            : !Frontier.Water(frontier!.Terrain(cell));

        // Reuse nearby cleared ground before extending the settlement. Older
        // rules only try a former plot after exhausting both rings.
        (int Id, Cell? Via)? fallback = null;
        HouseholdPlot? best = null;
        bool TakeNow(Cell site, Cell? via = null)
        {
            // The short reservations below don't run the town's route search.
            if (rules.HasDryLandCamps && (!parent.AllowsBridgeStep(birthplace, via ?? site) ||
                via is { } step && !parent.AllowsBridgeStep(step, site) ||
                !local && !Land(birthplace) && BridgeExit(via ?? site, birthplace) == null)) return false;
            if (births?.Plots.Contains(site) == true) return false;
            if (rules.HasTownCenters && (IsFarmland(site) || OnMainRoad(site))) return false;
            int former = LastHomeAt(site);
            if (former < 0)
            {
                if (FruitAt(site)) return false;
            }
            else if (!rules.HasVacantPlots || fallback != null || !people[former].Dead || !AbandonedPlot(site))
                return false;
            if (rules.HasSettlementStreets)
            {
                var plot = WeighPlot(parent, site, via, former < 0 ? null : former);
                if (best == null || plot.Rank.CompareTo(best.Rank) > 0) best = plot;
                return false;
            }
            if (former < 0) return true;
            fallback = (former, via);
            return false;
        }

        Cell? fresh = null;
        foreach (var site in frontier!.Neighbors(birthplace))
        {
            if (!Land(site)) continue;
            if ((rules.HasReclamation || campSite != null || parent.Claim != null) &&
                (!local && Frontier.InVale(site) || CampIndex(site) >= 0)) continue;
            if (TakeNow(site))
            {
                if (!rules.HasReclamation) return ChildAt(site);
                fresh ??= site;
            }
            if (rules.HasReclamation && fallback is { } oldSite) return ChildAt(site, former: oldSite.Id);
        }
        if (fresh is { } newSite) return ChildAt(newSite);

        if (!rules.HasHouseholds) return null;
        // A neighbour's plot can be walked across, but only on the parent's own map.
        bool KnownLand(Cell cell) => (Valley.Familiar(parent.Home, cell) || parent.Trail?.Contains(cell) == true) &&
            (local || !Frontier.InVale(cell)) && Land(cell);
        foreach (var via in frontier.Neighbors(birthplace))
        {
            if (!KnownLand(via)) continue;
            foreach (var site in frontier.Neighbors(via))
                if (site != birthplace && KnownLand(site) && CampIndex(site) < 0 && TakeNow(site, via))
                    return ChildAt(site, via);
        }
        if (fallback is { } old) return ChildAt(people[old.Id].Home, old.Via, old.Id);
        if (best is { Rank.Room: PlotRoom.Clear } || !rules.HasTowns || local ||
            campSite == null || RequiredCamp(birthplace).Commons == null)
            return best == null ? null : ChildAt(best.Site, best.Via, best.Former);

        // A parent can show the way to a further plot while returning to the
        // same meeting place. Never give the child the parent's whole map.
        List<Cell> walk = [];
        bool TownPlot(Cell site) => site.Distance(birthplace, Wraps) is > 2 and <= 8 &&
            !Frontier.InVale(site) && Land(site) && births?.Plots.Contains(site) != true &&
            LastHomeAt(site) < 0 && !FruitAt(site) && CampIndex(site) < 0 &&
            !(rules.HasTownCenters && (IsFarmland(site) || OnMainRoad(site)));
        // Keep the ordinary walk on a tie rather than preferring an older trail entry.
        if (best == null)
        {
            if (Valley.Walk(terrain, parent, Wraps, TownPlot, walk) is not { Distance: <= 8 })
            {
                if (!rules.HasSettlementStreets) return null;
                walk.Clear();
            }
            else if (rules.HasSettlementStreets) best = WeighPlot(parent, walk[^1]);
        }
        if (rules.HasSettlementStreets)
        {
            // A sighting suggests a destination, never a journey. Keep only a
            // better plot with an actual walk on the parent's map.
            foreach (var site in parent.Trail ?? [])
            {
                if (!TownPlot(site)) continue;
                var plot = WeighPlot(parent, site);
                if (best != null && plot.Rank.CompareTo(best.Rank) <= 0) continue;
                List<Cell> course = [];
                if (Valley.Walk(terrain, parent, Wraps, at => at == site, course) is not { Distance: <= 8 }) continue;
                best = plot;
                walk = course;
            }
            if (walk.Count == 0) return best == null ? null : ChildAt(best.Site, best.Via, best.Former);
        }
        var (resident, _, reservation) = ChildAt(walk[^1]);
        string claim = reservation == null ? $" I reserved a plot {Steps(walk.Count)} along the path from the meeting place." :
            $" It's {Steps(walk.Count)} from the meeting place.";
        return (resident with
        {
            Trail = [birthplace, .. walk],
            KnownBridges = parent.KnownBridges.IsDefault ? default :
                [.. parent.KnownBridges.Where(span => walk.Contains(span.Deck))],
            Goal = resident.Goal with { Reason = resident.Goal.Reason + claim }
        }, null, reservation);

        (Person, int?, string?) ChildAt(Cell site, Cell? via = null, int? former = null)
        {
            int earlier = births?.Children.Count ?? 0;
            int id = people.Length + earlier;
            string name = ChildName(parent, site, hour, earlier);
            string roof = campSite != null ? $"the shared roof with {parent.Name}" : $"{parent.Name}'s roof";
            string detail = $"Born under {roof} at ({birthplace.X}, {birthplace.Y}).";
            string? choice = null;
            if (former != null || via != null || best != null)
            {
                string plot = former != null ? "an abandoned plot" : "a plot";
                string route = via is { } step ? $" via ({step.X}, {step.Y})" : "";
                string address = $"{plot} at ({site.X}, {site.Y}){route}.";
                if (best == null) detail += $" Reserved {address}";
                else
                {
                    choice = $"I reserved {address} {best.Reason}";
                    detail += $" {parent.Name}: \"{choice}\"";
                }
            }
            return (new Person(id, name, site, birthplace, 0, 0, 0, [], new(Act.Born, detail, hour), 0)
            {
                ParentId = parent.Id,
                BornAt = hour,
                Trail = local ? null : via is { } next ? [birthplace, next, site] : [birthplace, site]
            }, former, choice);
        }
    }

    private ShelterPlot ChildBed(Person child, int? former)
    {
        // Transfer what remains at the site. Generating a new bed would replenish
        // boughs already burned or used before the previous resident died.
        if (former is not int id) return frontier!.Bed(child.Home);
        var bed = shelters![id];
        shelters[id] = bed with { Branches = 0 };
        // An unstarted design belongs to the former resident, even on bare ground.
        return bed.Plan == null ? bed : bed with { Plan = null };
    }

    private static string WelcomeDetail(Person child, bool reclaimed = false, string? reservation = null)
    {
        string plot = reservation != null ? $" {reservation}" :
            reclaimed ? $" I reserved an abandoned plot at ({child.Home.X}, {child.Home.Y})." : "";
        return $"{child.Name} was born here.{plot} I'll bring them along and share my meals.";
    }

    private bool AtFamilyRoof(Person p, out int camp)
    {
        camp = -1;
        if (rules.HasCampFamilies && p.Base?.Site == p.At && p.Goal.Code is Act.AtCamp or Act.UnderRoof or Act.FamilyHour)
        {
            camp = CampIndex(p.At);
            return camp >= 0 && !camps[camp].IsRuin(tick) && camps[camp].Shelter?.Covered == true;
        }
        return p.Goal.Code is Act.AtCover or Act.FamilyHour && p.At == Residence(p) && shelters![p.PlotId].Covered;
    }

    private const int FamilyHunger = 30;
    private const int FamilyThirst = 36;
    private static bool FamilyNeedsMet(Person p) => p.Hunger < FamilyHunger && p.Thirst < FamilyThirst;

    private void WelcomeChildren()
    {
        Births? births = null;
        var roster = Residents;
        // Deaths have already left the roster. Newborns join it together after this pass.
        int places = (populationLimit ?? int.MaxValue) - roster.Living.Count;
        foreach (int id in roster.Living)
        {
            if (places <= 0) break;
            var p = people[id];
            if (!AtFamilyRoof(p, out int camp) || !FamilyNeedsMet(p) || !FamilyDay(p, tick)) continue;
            Cell? site = camp < 0 ? null : p.At;
            if (ChildOf(p.Id, tick) != null) continue;
            if (rules.HasSettlementPressure && DelayFamily(p, site, births?.CountAt(p.At, !indexedLocations) ?? 0)) continue;
            if (NewChild(p, tick, site, births) is not { } birth)
            {
                if (p.Goal.Code == Act.FamilyHour)
                {
                    people[p.Id] = p with { NoPlotAt = tick };
                    Record(p, Act.NoFamilyPlot, $"No free plot for a child near ({p.At.X}, {p.At.Y}).", null, site);
                }
                continue;
            }
            var (child, former, reservation) = birth;
            if (camp >= 0) camps[camp] = camps[camp].Use(tick);
            var parent = rules.HasSettlementPressure && p.NoPlotAt != null ? p with { NoPlotAt = null } : p;
            people[p.Id] = SetGoal(parent, Act.Welcome, WelcomeDetail(child, former != null, reservation), campSite: site);
            births ??= new();
            births.Children.Add(rules.HasAspirations ? GiveAspiration(child) : child);
            places--;
            births.Beds.Add(ChildBed(child, former));
            births.Plots.Add(child.Home);
            if (rules.HasFoodTallies && camp >= 0) indexedLocations = false;
            Record(child, Act.Born, child.Goal.Reason, null, site);
        }
        if (births == null) return;
        people = [.. people, .. births.Children];
        shelters = [.. shelters!, .. births.Beds];
        roster.Source = people;
        foreach (var child in births.Children) roster.Living.Add(child.Id);
        indexedLocations = false;
    }

    private static string Feeding(Person child) =>
        $"Spent this hour feeding {child.Name} the third of a portion I saved.";

    private Person Accompany(Person child, Person adult, Person? partner)
    {
        // A new caregiver can arrive while hunger is already at 100. Keep the
        // original hour of collapse without naming someone who may be gone.
        Person Stranded() => SetGoal(child, Act.OutOfLeads, rules.HasSharedCare
            ? "Too hungry to walk. I need someone to share a meal."
            : adult.Dead ? $"Too hungry to walk. {adult.Name} is gone."
            : $"Too hungry to walk. Waiting for {adult.Name} to find food.");

        if (adult.Dead)
        {
            if (rules.HasNeighborMeals && ReceiveNeighborMeal(child) is { } fed) return fed;
            return child.Hunger == 100
                ? Stranded()
                : SetGoal(child, Act.WithoutCare, $"{adult.Name} is gone. I have nobody to bring me food.");
        }

        int fatigue = adult.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof or Act.Rested or Act.RestedOnTrail or Act.MadeWaystation
            ? Math.Min(child.Fatigue, adult.Fatigue) : child.Fatigue;
        int thirst = adult.Goal.Code is Act.Drank or Act.UsedSkin && adult.Goal.Since == tick ? 0 : child.Thirst;
        if (child.At != adult.At || fatigue != child.Fatigue || thirst != child.Thirst)
            child = child with { At = adult.At, Fatigue = fatigue, Thirst = thirst };
        if (adult.Goal.Code == Act.Feed && adult.Goal.Since == tick)
        {
            int hunger = Math.Max(0, child.Hunger - ShareSize);
            return SetGoal(child with { Hunger = hunger }, Act.Fed,
                $"{Receiving(adult)} Hunger fell from {child.Hunger} to {hunger}.");
        }
        if (child.Hunger == 100) return Stranded();
        if (partner != null) return TakeLesson(child, partner);
        if (KeepsGoal(child, Act.InCare)) return child;
        return SetGoal(child, Act.InCare, $"Travelling and resting with {adult.Name}.");
    }

    // Recreate identities in birth order before checking array indices. No
    // saved name, plot, relationship or founder memory is taken on trust.
    private void RestoreBirths(Snapshot saved)
    {
        foreach (var e in saved.Events)
        {
            if (e?.Code != Act.Born) continue;
            if (e.PersonId != people.Length || e.PersonId >= saved.People.Length || e.Tick <= 0 ||
                saved.People[e.PersonId]?.ParentId is not int id || id < 0 || id >= e.PersonId ||
                !FamilyDay(people[id], e.Tick) || NewChild(people[id], e.Tick) is not { Child: var child } ||
                e != new Incident(e.Tick, child.Id, Act.Born, child.Goal.Reason))
                throw new InvalidDataException($"Invalid birth at hour {e.Tick}.");
            people = [.. people, child];
            shelters = [.. shelters!, frontier!.Bed(child.Home)];
        }
    }

    private void CheckFamilyEvent(Incident e, Goal[] goals, HashSet<(int Child, int Hour)> meals)
    {
        var p = people[e.PersonId];
        var previous = goals[p.Id];
        bool Valid()
        {
            if (e.Tick < p.BornAt || (e.Tick == p.BornAt && e.Code != Act.Born)) return false;
            if (Dependent(p, e.Tick) && (IsWork(e.Code) || UsesCamp(e.Code) ||
                e.Code is Act.Discover or Act.Fell or Act.Supply or Act.Teach or Act.Study or Act.Ate or Act.TrailMeal)) return false;
            switch (e.Code)
            {
                case Act.Welcome:
                    return previous.Code == Act.AtCover && shelters![p.Id].Covered &&
                        ChildOf(p.Id, e.Tick) is { } newborn && newborn.BornAt == e.Tick &&
                        e.Detail == WelcomeDetail(newborn);
                case Act.Born:
                    return p.ParentId is int parent && goals[parent].Code == Act.Welcome &&
                        goals[parent].Since == e.Tick && goals[parent].Reason == WelcomeDetail(p);
                case Act.SavedShare:
                case Act.StoredShare:
                case Act.CampShare:
                    return e.PatchId != null && ChildOf(p.Id, e.Tick) is { } child &&
                        e.Detail.Contains($"Set aside a third for {child.Name}.");
                case Act.Feed:
                    return previous.Code is Act.SavedShare or Act.StoredShare or Act.CampShare && previous.Since == e.Tick - 1 &&
                        e.PatchId == previous.PatchId && ChildOf(p.Id, e.Tick) is { } recipient &&
                        e.Detail == Feeding(recipient) && meals.Add((recipient.Id, e.Tick));
                case Act.Fed:
                    return meals.Remove((p.Id, e.Tick));
                case Act.Practice:
                    return !Dependent(p, e.Tick) || p.Lesson?.TeacherId == CarerId(p);
                default:
                    return true;
            }
        }
        if (!Valid()) throw new InvalidDataException($"Invalid family history for {p.Name} at hour {e.Tick}.");
    }

    private void CheckDependents(int hour)
    {
        foreach (var p in people)
        {
            if (p.Lesson != null && !CanLearn(p, p.Lesson.Tick))
                throw new InvalidDataException($"Premature shelter lesson for {p.Name}.");
            if (!Dependent(p, hour)) continue;
            var adult = people[CarerId(p)];
            if ((!p.Dead && p.At != adult.At) || p.Base != null || p.WedgeAt != null)
                throw new InvalidDataException($"Invalid care record for {p.Name}.");
        }
    }
}
