using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

// A report can be wrong by the time the party arrives. It carries the scout's
// actual course, not a copy of the destination's current food or inhabitants.
public sealed record LandReport(int ScoutId, int ReportedAt, int PatchId, int SeenAt, ImmutableList<Cell> Course);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LandReport? Proposal { get; init; }
}

// Only the guide carries the route and roll. Everybody carries their own food.
public sealed record FoundingMarch(int Step, int Drinks, LandReport? Guide, ImmutableList<int>? Adults,
    int? DugAtStep = null, FoundingCart? Cart = null);

public sealed partial class World
{
    private const int DistantBank = 36;

    private void ArrangeFoundingParties(Person?[] partners, ref HashSet<int>? staying)
    {
        List<int> nearby = [];
        for (int index = 0; index < camps.Count; index++)
        {
            var camp = camps[index];
            if (camp.Proposal is { } plan && (camp.Granary == null || camp.IsRuin(tick) ||
                tick - plan.ReportedAt >= Frontier.HoursPerYear))
                camps[index] = camp = camp with { Proposal = null };
            if (camp.Granary == null || camp.Shelter?.Covered != true || camp.IsRuin(tick) ||
                campWork.ContainsKey(index) || tick - camp.Founded < 7 * 24) continue;

            FindPeopleWithinStep(camp.Site, nearby);
            bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null && p.AllowsBridgeStep(p.At, camp.Site) &&
                p.TimberFrom == null && p.Ember == null && p.Provision == null && HasSpareHour(p) && Adult(p, tick) &&
                ChildOf(p.Id, tick) is not { Hunger: >= Hungry - 1 };
            if (camp.Proposal == null)
            {
                if (tick % 6 != 0) continue;
                foreach (int id in nearby)
                {
                    var scout = people[id];
                    if (!Free(scout) || ReportFromTrail(scout, camp.Site) is not { } report) continue;
                    var target = report.Course[^1];
                    camps[index] = camp.Use(tick) with { Proposal = report };
                    people[id] = SetGoal(scout, Act.ReportedLand,
                        $"I saw fruit near fresh water at ({target.X}, {target.Y}) at hour {report.SeenAt}. " +
                        $"I marked the {Steps(report.Course.Count)} from this granary. I don't know what remains.",
                        report.PatchId, camp.Site);
                    break;
                }
                continue;
            }

            // The camp keeps a portion. A builder leads, another adult stays
            // behind, and each volunteer needs an unclaimed travelling meal.
            if (camp.Granary.Stock.Count < 2 || nearby.Count < 4) continue;
            var reportAtCamp = camp.Proposal;
            var meals = TravellingMeals(index, reportAtCamp.Course.Count, nearby.Count - 1);
            if (meals.Count < 3) continue;
            var resident = nearby.Select(id => people[id]).FirstOrDefault(p => p.Base?.Site == camp.Site &&
                !p.Dead && p.Trek == null && p.Crossing == null && Adult(p, tick));
            if (resident == null) continue;
            bool WillMove(Person p) => p.Pressure != null || p.NoPlotAt is int denied && tick - denied <= 14 * 24 ||
                p.Pursuit!.WillTry(Ambition.Explore) || p.Pursuit.WillTry(Ambition.Build) || p.Id == reportAtCamp.ScoutId;
            // A provisioned group with a route can reconsider an unsuccessful
            // solo search after a day's rest instead of waiting a fortnight.
            var reserved = staying;
            var willing = nearby.Select(id => people[id]).Where(p => p.Id != resident.Id &&
                reserved?.Contains(p.Id) != true && Free(p) &&
                (p.LastTrekAt == null || tick - p.LastTrekAt >= 24) && WillMove(p) &&
                p.LocalWeather is not (WeatherKind.Storm or WeatherKind.Hurricane)).ToList();
            var leader = willing.FirstOrDefault(p => p.Lesson != null);
            if (leader == null) continue;
            var adults = willing.Where(p => p.Id != leader.Id && Recall(leader, p.Id)?.Refused != true &&
                Recall(p, leader.Id)?.Refused != true).Prepend(leader).Take(meals.Count).ToList();
            if (adults.Count < 3) continue;
            bool takeCart = true;
            if (rules.HasFoundingReserves)
            {
                if (!CanProvisionFounding(adults, meals, camp.Site, reportAtCamp, pullingCart: false)) continue;
                takeCart = camp.Freight?.BuiltAt != null &&
                    CanProvisionFounding(adults, meals, camp.Site, reportAtCamp, pullingCart: true);
            }
            (staying ??= []).Add(resident.Id);
            var roll = adults.Select(p => p.Id).ToImmutableList();
            int children = adults.Count(p => ChildOf(p.Id, tick) != null);
            var destination = reportAtCamp.Course[^1];
            int x = Frontier.Longitude(destination.X - camp.Site.X);
            int y = destination.Y - camp.Site.Y;
            int heading = Math.Abs(x) >= Math.Abs(y) ? x > 0 ? 0 : 2 : y > 0 ? 1 : 3;
            string dependents = children == 1 ? "one child" : $"{children} children";
            var cart = takeCart ? PackFoundingCart(leader, index) : null;
            for (int i = 0; i < adults.Count; i++)
            {
                var adult = adults[i];
                var (source, portion) = meals[i];
                var food = portion.Food with { StoredAt = null };
                var donor = camps[source];
                var bin = donor.Granary!;
                camps[source] = donor with { Granary = bin with { Stock = bin.Stock.Remove(portion) } };
                var march = new FoundingMarch(0, 0, i == 0 ? reportAtCamp : null, i == 0 ? roll : null,
                    Cart: i == 0 ? cart : null);
                var trek = new Trek(tick, camp.Site, leader.Id, null, food, heading) { FromCamp = true, March = march };
                var member = adult with { Trek = trek, Pressure = null, LastTrekAt = tick };
                string why = adult.Pressure is { } pressure ? $"I saw a shortage at hour {pressure.Since}. " :
                    adult.NoPlotAt is int denied && tick - denied <= 14 * 24 ? $"I lost a plot at hour {denied}. " : "";
                people[adult.Id] = SetGoal(member, i == 0 ? Act.LedParty : Act.JoinedFounders,
                    $"{why}{leader.Name} leads {roll.Count} adults and {dependents} to ({destination.X}, {destination.Y}). " +
                    $"{people[reportAtCamp.ScoutId].Name} reported the bank at hour {reportAtCamp.ReportedAt}. " +
                    $"I took {people[portion.GathererId].Name}'s portion packed at hour {food.PackedAt} from {BoatPoint(donor.Site)}.",
                    food.PatchId, camp.Site, food.Crop);
            }
            camps[index] = camps[index].Use(tick) with { Proposal = null };
        }
    }

    private LandReport? ReportFromTrail(Person scout, Cell origin)
    {
        if (scout.TrailLength < DistantBank) return null;
        var prospects = scout.Memory.Where(m => m.Portions >= 2 && tick - m.Tick <= Frontier.HoursPerYear &&
            patches[m.PatchId].Site.Distance(origin, Wraps) >= DistantBank - 1)
            .OrderByDescending(m => patches[m.PatchId].Site.Distance(origin, Wraps));
        foreach (var sight in prospects)
        {
            Cell bush = patches[sight.PatchId].Site;
            bool Bank(Cell cell) => cell.Distance(bush, Wraps) <= 1 && cell.Distance(origin, Wraps) >= DistantBank &&
                !Frontier.InVale(cell) && !Frontier.Water(frontier!.Terrain(cell)) &&
                (frontier.Shore(cell) is { } shore && Frontier.Fresh(shore.Code) || RemembersWell(scout, cell));
            // A bank outside the vale must be on the scout's trail or underfoot.
            // The walk still decides reachability and breaks ties between banks.
            bool KnownBank(Cell cell) => (cell == scout.At || Valley.OnTrail(scout, cell)) && Bank(cell);
            if (!KnownBank(bush) && !frontier!.Neighbors(bush).Any(KnownBank)) continue;
            List<Cell> course = [];
            if (Valley.Walk(terrain, scout, Wraps, Bank, course) == null) continue;
            if (scout.At != origin) course.Insert(0, scout.At);
            if (course.Count > 100) continue;
            return new(scout.Id, tick, sight.PatchId, sight.Tick, course.ToImmutableList());
        }
        return null;
    }
}
