using System.Text.Json.Serialization;

namespace Firmament.Core;

[JsonConverter(typeof(JsonStringEnumConverter<TownTrade>))]
public enum TownTrade { None, Drying, Pottery }

public partial record CampSight
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public TownTrade Work { get; init; }
}

public sealed partial class World
{
    private static void ValidateWorkSightings(Snapshot state)
    {
        foreach (var p in state.People)
            foreach (var sight in p.Sites ?? [])
                if (sight is { Work: not TownTrade.None } &&
                    (!state.Level.HasTownWork || !Enum.IsDefined(sight.Work) || sight.Ruins || !sight.Roofed ||
                    sight.Tick <= 0 || sight.Tick > state.Tick))
                    throw new InvalidDataException($"Invalid report of work for {p.Name} at hour {state.Tick}.");
    }

    // A resident can call for help within earshot. A passer-by learns the
    // trade and the hour, never the contents of a distant shelf.
    private Dictionary<Cell, TownTrade>? WorkOffers()
    {
        Dictionary<Cell, TownTrade>? offers = null;
        foreach (var host in people)
        {
            if (host.Dead || host.Base?.Site != host.At || !Adult(host, tick)) continue;
            var camp = RequiredCamp(host.At);
            var trade = WorkAt(camp);
            if (trade == TownTrade.None) continue;
            offers ??= [];
            // An idle specialist can take the next shift. A town has
            // nothing to gain by drawing another household to the shelf.
            if (Practiced(host, trade) || MealDue(host)) offers[host.At] = TownTrade.None;
            else offers.TryAdd(host.At, trade);
        }
        return offers;
    }

    private TownTrade WorkAt(Camp camp)
    {
        if (camp.Reserve is not { Length: >= 2 } shelf || camp.IsRuin(tick) ||
            camp.Shelter?.Covered != true || RoofDue(camp.Shelter)) return TownTrade.None;
        if (camp.Commons?.CrowdedAt is int waste && tick - waste < 24) return TownTrade.None;
        if (camp.Workshop?.Load != null && camp.Pot == null && camp.Woodpile is { Length: > 1 } &&
            shelf.Any(s => s.Food.DriedAt == null)) return TownTrade.Pottery;
        if ((camp.Rack != null || camp.Granary != null || camp.Commons != null ||
            camp.Field != null || camp.Origin?.Founders != null || camp.LastClearance?.Party != null ||
            camp.Origin?.ReturnHeading != null) &&
            shelf.Skip(1).Any(s => s.Food.DriedAt == null)) return TownTrade.Drying;
        return TownTrade.None;
    }

    private static bool Practiced(Person p, TownTrade trade) => trade switch
    {
        TownTrade.Drying => p.Drying is { Practice: > 0 },
        TownTrade.Pottery => p.LastPotFiredAt != null,
        _ => false
    };

    private static string TaskAt(TownTrade trade) => trade == TownTrade.Pottery ? "shape a pot" : "dry fruit";

    private bool CanSeekWork(Person p) =>
        p.Sites != null && p.Hunger >= Hungry / 2 && p.Hunger < Hungry - 1 &&
        (p.Drying is { Practice: > 0 } || p.LastPotFiredAt != null) &&
        p.Provision == null && p.TimberFrom == null && p.Ember == null && Adult(p, tick) &&
        p.Boat is not { WorkLeft: > 0 } && p.Fatigue + 2 < Tired && HasSpareHour(p) &&
        ChildOf(p.Id, tick) is not { Hunger: >= Hungry - 1 };

    private Decision? SeekTownWork(Person p, int thirstCost)
    {
        if (!CanSeekWork(p)) return null;
        var home = p.Base?.Site ?? Residence(p);
        if (p.At == home && FindCamp(home) is { } here && Practiced(p, WorkAt(here))) return null;
        CampSight? best = null;
        Cell step = default;
        int distance = Hungry - p.Hunger - 1;
        foreach (var sight in p.Sites!)
        {
            if (!Practiced(p, sight.Work) || tick - sight.Tick >= RememberCampHours) continue;
            // Stay for equivalent work at home. A newer sighting cannot
            // tell us whether an older call has already been answered.
            if (sight.Site == home || sight.Site == p.At) return null;
            int gap = p.At.Distance(sight.Site, Wraps);
            if (gap >= distance) continue;
            var walk = gap == 1 && p.AllowsBridgeStep(p.At, sight.Site)
                ? (Step: sight.Site, Distance: 1)
                : Valley.Route(terrain, p, sight.Site, 0, Wraps);
            if (walk == null || walk.Value.Distance >= distance ||
                p.Fatigue + walk.Value.Distance + 1 >= Tired ||
                p.Thirst + walk.Value.Distance * thirstCost >= Thirsty) continue;
            (step, distance) = walk.Value;
            best = sight;
        }
        if (best == null) return null;
        return () => (SetGoal(p with { At = step }, Act.SoughtWork,
            $"At hour {best.Tick} I heard a call to {TaskAt(best.Work)} at {BoatPoint(best.Site)}. " +
            $"I'll walk {Steps(distance)} to see if they still pay a meal.", campSite: best.Site), null);
    }

    // Residents have already taken their shifts. The visitor keeps the
    // old bed until a real job pays and the new site can support a home.
    private void HireVisitors(Person?[] partners, List<int> nearby)
    {
        Span<int> visible = stackalloc int[5];
        foreach (var p in people)
        {
            if (p.Goal.Since == tick || partners[p.Id] != null || p.Base?.Site == p.At ||
                !CanSeekWork(p) || PriorSighting(p, p.At) is not { Work: not TownTrade.None } sight ||
                sight.Tick != tick - 1 || !Practiced(p, sight.Work)) continue;
            var home = p.Base?.Site ?? Residence(p);
            if (home == p.At || PriorSighting(p, home) is { } local &&
                tick - local.Tick < RememberCampHours && Practiced(p, local.Work)) continue;
            int index = CampIndex(p.At);
            if (index < 0 || campWork.ContainsKey(index)) continue;
            var camp = camps[index];
            if (WorkAt(camp) != sight.Work || WaterRoute(p) is not { Distance: <= MaxWaterWalk }) continue;
            int patch = -1;
            int meals = camp.Reserve!.Length + (camp.Granary?.Stock.Count ?? 0);
            foreach (int id in VisiblePatches(p.At, visible))
            {
                meals += patches[id].Portions;
                if (patches[id].Portions > 0 && patch < 0) patch = id;
            }
            if (patch < 0) continue;
            var residents = ResidentsAtShelf(p.At, nearby);
            if (!residents.Any(q => Adult(q, tick)) ||
                residents.Any(q => MealDue(q) || Practiced(q, sight.Work))) continue;
            int mouths = residents.Sum(q => ChildOf(q.Id, tick) == null ? 1 : 2);
            if (meals < mouths + (ChildOf(p.Id, tick) == null ? 1 : 2)) continue;
            if (rules.HasFoodTallies && camp.Commons != null &&
                TownFood(camp) is var (available, present) && available < present) continue;

            var shelf = camp.Reserve!;
            if (sight.Work == TownTrade.Pottery)
            {
                int payment = FindPayment(p, shelf);
                if (payment < 0) continue;
                campWork.Add(index, camp.Shelter!);
                ShapeForPay(index, p with { Fatigue = p.Fatigue + 1 }, payment);
            }
            else
            {
                if (shelf[0].GathererId == p.Id || shelf[0].Food.SpoilsAt <= tick + 1L) continue;
                DryForPay(index, p, null, shelf.Skip(1).First(s => s.Food.DriedAt == null));
            }

            var paid = people[p.Id];
            // Drying takes one shift. A potter needs the bench again to
            // fire the vessel, but a neighbor can dry fruit and go home.
            if (sight.Work == TownTrade.Drying && p.Base != null && p.At.Distance(home, Wraps) == 1 &&
                PriorSighting(p, home) is { Roofed: true, Ruins: false } && p.Pressure == null &&
                !(p.NoPlotAt is int denied && denied >= p.Base.Since && tick - denied < ReconsiderDays * 24))
            {
                Record(paid, Act.WorkedNextDoor, $"I earned a meal drying fruit at {BoatPoint(p.At)}. " +
                    $"My roof at {BoatPoint(home)} is one step away. I'll keep my bed.", patch, p.At);
                continue;
            }
            people[p.Id] = AdoptBase(paid, patch, $"I've found paid work at {BoatPoint(p.At)}. " +
                $"There are {Portions(meals)} in sight, a roof and fresh water nearby.");
            Record(paid, Act.MovedForWork, $"I earned a meal to {TaskAt(sight.Work)} at {BoatPoint(p.At)}. " +
                $"I'll sleep here instead of going back to {BoatPoint(home)}.", patch, p.At);
        }
    }
}
