using System.Text.Json.Serialization;

namespace Firmament.Core;

// A remembered shortage belongs to the witness, not to everybody in the valley.
public sealed record Crowding(Cell Site, int Since, int Witnesses, int Portions);
public sealed record Trek(int Since, Cell From, int LeaderId, int? PartnerId, Provision? Food,
    int Heading, Cell? Previous = null, int? LastWater = null, Cell? Bank = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FromCamp { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool BringingFood { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? WaterFrom { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Exploration? Exploration { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Caravan? Caravan { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FoundingMarch? March { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Crowding? Pressure { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Trek? Trek { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LastTrekAt { get; init; }
}

public sealed partial class World
{
    private const int ReconsiderDays = 14;
    private readonly Dictionary<Cell, int> occupancy = [];

    public static bool IsExpansionEvent(Act code) =>
        code is Act.PassedTown or Act.SoughtGranary or Act.FoundEmptyBin ||
        code is Act.SoughtWork or Act.MovedForWork or
            >= Act.TaughtSkill and <= Act.LostRation or Act.SurveyedSite or Act.WonderedAboutRiver or
            Act.FilledSkin or Act.CheckSupplies or Act.MovedPlot or Act.JoinedHarbour or
            >= Act.WentExploring and <= Act.CrewRest or >= Act.FittedCasks and <= Act.WaitedForTrade or
            >= Act.ReportedLand and <= Act.FoundedTown or >= Act.LoadedFoundingCart and <= Act.VisitedRuin or
            >= Act.PackedForHome and <= Act.LeftDirtyWater;

    private static string NeighborsSeen(int count) => count == 1 ? "one other person" : $"{count} other people";

    private void NoticeCrowding(Person p)
    {
        if (!Adult(p, tick) || p.Dead || p.Voyage != null || p.Crossing != null ||
            p.Expedition != null || p.Trip is { EndedAt: null }) return;
        if (p.Pressure != null)
        {
            if (tick - p.Pressure.Since >= ReconsiderDays * 24 || p.Goal.Code == Act.Adopt)
                people[p.Id] = p with { Pressure = null };
            return;
        }
        if (tick - p.LastTrekAt < ReconsiderDays * 24 || p.Goal.Code == Act.Adopt) return;
        bool lost = p.Goal.Since == tick && p.Goal.Code is Act.MissedOut or Act.Refused;
        // Once a day at the bed, or immediately after losing a claim. Nobody
        // sees through a distant roof or counts people beyond one step.
        if (!lost)
        {
            long hour = rules.HasLocalIdentities ? (long)tick + DecisionKey(p) : tick + p.Id;
            if (hour % 24 != 0 || p.At != (p.Base?.Site ?? Residence(p))) return;
        }
        // Everyone has moved. Count independent people once, on the first
        // observation this hour, and leave the observer out of their own count.
        if (occupancy.Count == 0)
            foreach (int resident in Residents.Living)
            {
                var other = people[resident];
                if (!Dependent(other, tick))
                    occupancy[other.At] = occupancy.GetValueOrDefault(other.At) + 1;
            }
        int nearby = occupancy[p.At] - 1;
        Span<Cell> neighbors = stackalloc Cell[4];
        Valley.FillNeighbors(p.At, Wraps, neighbors);
        foreach (var site in neighbors) nearby += occupancy.GetValueOrDefault(site);
        if (nearby < (lost ? 1 : 2)) return;
        int portions = 0;
        foreach (int id in VisiblePatches(p.At, stackalloc int[5])) portions += patches[id].Portions;
        if (p.Base?.Site == p.At) portions += RequiredCamp(p.At).Reserve?.Length ?? 0;
        if (!lost && portions > nearby) return;
        if (rules.HasDaughterTowns && p.Base?.Site == p.At && RequiredCamp(p.At).Granary is { Stock.Count: > 0 } bin)
        {
            if (!lost && portions + bin.Stock.Count > nearby)
            {
                Record(p, Act.StayedForStores, $"I counted {Portions(portions)} outside the bin and " +
                    $"{Portions(bin.Stock.Count)} in the granary. There's enough for me and {NeighborsSeen(nearby)}.",
                    null, p.At);
                return;
            }
            portions += bin.Stock.Count;
        }

        if (rules.HasFoodTallies && !lost && ReliedOnTally(p, portions, nearby)) return;
        people[p.Id] = p with { Pressure = new(p.At, tick, nearby, portions) };
        string reason = lost ? "I came away empty-handed." : "There isn't a portion apiece.";
        Record(p, Act.FeltCrowded, $"At ({p.At.X}, {p.At.Y}) I see {NeighborsSeen(nearby)} and {Portions(portions)}. " +
            $"{reason} I'll look for room once I can pack food.", null, p.Base?.Site == p.At ? p.At : null);
    }

    // Set aside the hour, never the fruit. Ordinary claims and previously
    // promised stores are settled before the party knows whether it can go.
    private void ArrangeTreks(Person?[] partners)
    {
        HashSet<int>? staying = null;
        if (rules.HasFoundingParties) ArrangeFoundingParties(partners, ref staying);
        bool Ready(Person p) => p.Goal.Since != tick && partners[p.Id] == null && p.Trek == null && staying?.Contains(p.Id) != true &&
            p.Provision == null && p.TimberFrom == null && p.Ember == null && p.Goal.Code != Act.TrailMeal &&
            !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) &&
            (p.LastTrekAt == null || tick - p.LastTrekAt >= ReconsiderDays * 24) &&
            Adult(p, tick) && p.Hunger < 30 && p.Fatigue < 16 && p.Thirst < 32 && HasSpareHour(p) &&
            p.LocalWeather is not (WeatherKind.Storm or WeatherKind.Hurricane) &&
            ChildOf(p.Id, tick) is not { Hunger: >= ShareSize } &&
            !(rules.HasDaughterTowns && KeepingHousehold(p) && LocalPressure(p) == null);

        if (rules.HasCaravans) ArrangeCaravans(Ready, ref staying);
        if (rules.HasBranches) ArrangeBranches(Ready, ref staying);
        Span<int> visible = stackalloc int[5];
        List<int> nearby = [];
        Person? Companion(Person p)
        {
            FindNearby(p.At, nearby);
            foreach (int id in nearby)
            {
                var q = people[id];
                if (q.Id != p.Id && Ready(q) && ChildOf(q.Id, tick) == null &&
                    Recall(q, p.Id)?.Refused != true && Recall(p, q.Id)?.Refused != true &&
                    (q.Pressure != null || q.Detour > 0 || q.Pursuit!.WillTry(Ambition.Explore) ||
                        q.Pursuit.WillTry(Ambition.Build) || q.Base == null && q.Lesson != null)) return q;
            }
            return null;
        }

        foreach (int resident in Residents.Living)
        {
            var p = people[resident];
            bool curious = rules.HasExpeditionParties && (p.Detour > 0 || p.Pursuit!.WillTry(Ambition.Explore));
            bool needsRoom = p.Pressure != null || LocalPressure(p) != null;
            if (!needsRoom && !curious || !Ready(p)) continue;
            Patch? patch = null;
            foreach (int id in VisiblePatches(p.At, visible))
                if (patches[id].Portions > (patch?.Portions ?? 1)) patch = patches[id];
            if (patch == null) continue;
            int heading = frontier!.Sample(p.Home.X, p.Home.Y, 80 + tick / 24) % 4;
            if (!needsRoom && rules.HasCuriosity && WantsToExplore(p))
            {
                var trip = new Trek(tick, p.At, p.Id, null, new(patch.Id, tick), heading)
                {
                    FromCamp = p.Base != null,
                    Exploration = new(p.Base?.Site ?? Residence(p), p.Trail?.Length ?? 0)
                };
                people[p.Id] = p with { Trek = trip };
                continue;
            }
            var companion = rules.HasExpeditionParties && patch.Portions >= 3 && ChildOf(p.Id, tick) == null
                ? Companion(p) : null;
            if (!needsRoom && companion == null) continue;
            var trek = new Trek(tick, p.At, p.Id, companion?.Id, new(patch.Id, tick), heading);
            people[p.Id] = p with { Trek = trek };
            if (companion != null) people[companion.Id] = companion with { Trek = trek with { PartnerId = p.Id } };
        }
    }

    private void PackForTrek(Person leader, Trek trek)
    {
        var companion = trek.PartnerId is int id ? people[id] : null;
        int size = companion == null ? 1 : 2;
        var patch = patches[trek.Food!.PatchId];
        // A pair can take one from a two-portion patch if the camp can
        // supply the second. A solo traveller can rely on the store alone.
        bool useStore = trek.FromCamp && (trek.Food.StoredAt != null || size == 2 && patch.Portions == 2 ||
            rules.HasTravelRations && trek.Food.DriedAt != null);
        var spare = useStore ? TakeSpareRation(trek.From) : null;
        int pick = useStore ? size - 1 : size;
        bool family = trek.Caravan != null && ChildOf(leader.Id, tick) != null;
        bool enough = useStore ? spare != null : patch.Portions > (family ? 2 : size);
        if (enough && pick > 0) patches[patch.Id] = patch = patch with { Portions = patch.Portions - pick };
        string why;
        if (trek.Caravan is { } caravan)
            why = caravan.Reason;
        else if (trek.Exploration != null)
            why = leader.Pursuit!.Curiosity is { } bank
                ? $"I've wondered what lies along the water since I saw the bank at hour {bank.SeenAt}."
                : $"I've wanted to explore since hour {leader.Pursuit.Since}.";
        else if (trek.FromCamp)
        {
            why = $"A resident is staying at the camp at ({trek.From.X}, {trek.From.Y}).";
            if (ChildOf(leader.Id, tick) is { } child) why += $" I'm taking {child.Name} with me.";
        }
        else if (leader.Pressure is { } pressure)
            why = $"At hour {pressure.Since} I saw {NeighborsSeen(pressure.Witnesses)} at ({pressure.Site.X}, {pressure.Site.Y}).";
        else if (LocalPressure(leader) is { } reason)
        {
            why = reason == Act.SoughtPlot
                ? $"I couldn't find a plot for a child at hour {leader.NoPlotAt}."
                : $"I can see waste by the water at {BoatPoint(leader.At)}.";
            if (enough) Record(leader, reason, why, patch.Id, leader.At);
        }
        else why = leader.Pursuit!.WillTry(Ambition.Explore) ? Motivation(leader.Pursuit, Ambition.Explore)
            : "I'm willing to go farther for a better food supply.";

        void Pack(Person p, Act code, string reason)
        {
            // The organizer picks the fruit. A companion can wrap the two
            // portions without having seen the tree on the other side.
            bool inSight = pick > 0 && p.At.Distance(patch.Site, Wraps) <= 1;
            var ready = (inSight ? Remember(p, patch) : p) with { LastTrekAt = tick };
            if (useStore && spare == null)
            {
                people[p.Id] = SetGoal(ready with { Trek = null }, Act.NoSurplus,
                    "After the meal claims there isn't enough to pack and leave food here. I'll stay.", campSite: trek.From);
                return;
            }
            if (spare != null && p.Id == leader.Id)
            {
                var food = spare.Food with { StoredAt = null };
                people[p.Id] = SetGoal(ready with { Pressure = null, Trek = trek with { Food = food } }, code,
                    $"{reason} Took the portion {people[spare.GathererId].Name} packed at hour {food.PackedAt}. " +
                    $"Left food under the roof. Eat before hour {food.SpoilsAt}.", food.PatchId, trek.From);
                return;
            }
            string remains = inSight ? $" {Portions(patch.Portions)} left." : "";
            people[p.Id] = enough
                ? SetGoal(ready with { Pressure = null }, code,
                    $"{reason} Packed a portion from {patch.Name}.{remains} " +
                    $"Eat before hour {trek.Food.SpoilsAt}.", patch.Id, trek.FromCamp ? trek.From : p.Base?.Site == p.At ? p.At : null)
                : SetGoal(ready with { Trek = null }, Act.NoSurplus,
                    $"Only {Portions(patch.Portions)} left at {patch.Name}. We couldn't take {(family ? 2 : size)} and leave one. " +
                    "I'll stay here.", patch.Id);
        }

        if (trek.Caravan != null)
            Pack(leader, Act.PackedCaravan, why);
        else if (trek.Exploration != null)
            Pack(leader, Act.WentExploring, $"{why} I'll go beyond my trail from ({trek.From.X}, {trek.From.Y}).");
        else if (companion == null) Pack(leader, Act.SoughtRoom, $"{why} I'll seek a new place to live.");
        else
        {
            Pack(leader, Act.FormedParty, $"{why} {companion.Name} and I will look for a new home together.");
            Pack(companion, Act.JoinedParty, spare == null ? $"While {leader.Name} gathered fruit, I wrapped our rations." :
                $"I'm travelling with {leader.Name}, who took a stored portion.");
        }
    }

    private void FinishTrekHour()
    {
        occupancy.Clear();
        foreach (int resident in Residents.Living)
        {
            var p = people[resident];
            if (p.Trek is not { } trek)
            {
                NoticeCrowding(p);
                continue;
            }
            if (trek.BringingFood)
            {
                if (p.At == trek.From) DeliverMeal(p, trek.Food!);
                continue;
            }
            if (trek.March != null)
            {
                if (p.Goal.Code == Act.Adopt && p.Goal.Since == tick) FinishFounding(p, trek);
                // Sink the well after every member decided from the same dry ground.
                if (p.Id == trek.LeaderId && p.Goal.Code == Act.SurveyedSite && p.Goal.Since == tick)
                    people[p.Id] = DigWell(p);
                continue;
            }
            if (trek.Since == tick)
            {
                if (trek.LeaderId == p.Id) PackForTrek(p, trek);
                continue;
            }
            if (trek.Exploration != null && p.Goal.Code == Act.Ate)
                Record(p, Act.Resupplied, $"Won a meal at ({p.At.X}, {p.At.Y}), " +
                    $"{Steps(p.At.Distance(trek.From, Wraps))} from where I packed at hour {trek.Since}.", p.Goal.PatchId);
            if (p.Goal.Since == tick && p.Goal.Code is Act.Adopt or Act.Camped)
            {
                if (trek.Caravan != null && p.Goal.Code == Act.Adopt)
                {
                    if (rules.HasTradeRoutes) people[p.Id] = RememberRoad(p, trek);
                    if (ChildOf(p.Id, tick) is { } child) MoveFamilyPlot(p, child);
                }
                if (trek.FromCamp && trek.PartnerId == null && p.Goal.Code == Act.Adopt)
                    origins.TryAdd(p.At, new(trek.From, trek.Since, tick, p.Id, null));
                if (p.Goal.Code == Act.Adopt && trek.LeaderId == p.Id && trek.PartnerId is int id &&
                    people[id].Base is { } home && home.Since == tick && home.Site == p.At)
                {
                    if (trek.FromCamp)
                        origins.TryAdd(p.At, new(trek.From, trek.Since, tick, p.Id, id));
                    string from = trek.FromCamp ? $" from the camp at ({trek.From.X}, {trek.From.Y})" : "";
                    Record(p, Act.SettledTogether,
                        $"{people[id].Name} and I settled at ({p.At.X}, {p.At.Y}). We left together{from} at hour {trek.Since}.",
                        p.Goal.PatchId, p.At);
                }
                people[p.Id] = people[p.Id] with { Trek = null };
                continue;
            }
            // An ordinary claim can lose, or result in an offer to a hungry
            // stranger. Honor the meal exchange even though the search failed.
            if (p.Goal.Since == tick && p.Goal.Code is Act.MissedOut or Act.Offer or Act.WaitForShare)
            {
                if (trek.Caravan != null)
                    Record(p, Act.AbandonedRoad, "I'll stop travelling to sort out this meal.", p.Goal.PatchId);
                else if (trek.Exploration != null)
                    Record(p, Act.StoppedExploring, "The claim was contested. I'll stop to sort out the meal.", p.Goal.PatchId);
                else Record(p, Act.AbandonedTrek, "There wasn't enough fruit left to settle here.", p.Goal.PatchId);
                people[p.Id] = p with { Trek = null };
            }
        }
    }
}
