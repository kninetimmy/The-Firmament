using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record Road(int MapperId, int MappedAt, ImmutableList<Cell> Course,
    int? TeacherId = null, int? LearnedAt = null);

public sealed record TradeJourney(int Index, bool Returning = false);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Road? Road { get; init; }
}

public sealed partial class World
{
    private Person RememberRoad(Person p, Trek trek)
    {
        var course = trek.Caravan!.Course;
        Record(p, Act.MappedRoad, $"Traced {Steps(course.Count - 1)} from ({trek.From.X}, {trek.From.Y}) " +
            $"to my bed at ({p.At.X}, {p.At.Y}). I left at hour {trek.Since}.", p.Base!.PatchId, p.At);
        return p with { Road = new(p.Id, tick, course) };
    }

    // A map is a report. Only walking the indicated steps changes a pupil's
    // trail and reveals terrain, water and the current stock along it.
    private void ShareRoads(Person?[] partners)
    {
        bool Free(Person p) => partners[p.Id] == null && p.Goal.Since != tick && HasSpareHour(p) &&
            p.TimberFrom == null && p.Provision == null && p.Ember == null;

        foreach (var teacher in people)
        {
            if (teacher.Road is not { } road || teacher.At != road.Course[^1] || !Free(teacher) ||
                !Adult(teacher, tick) || teacher.Base?.Site != teacher.At) continue;
            var pupil = people.FirstOrDefault(q => q.Road == null && q.At == teacher.At && Free(q) &&
                CanLearn(q, tick) && (q.ParentId == teacher.Id || q.Base?.Site == teacher.At ||
                    q.Pursuit!.Aim == Ambition.Explore));
            if (pupil == null) continue;
            string path = $"{Steps(road.Course.Count - 1)} to ({road.Course[0].X}, {road.Course[0].Y}), " +
                $"mapped by {people[road.MapperId].Name} at hour {road.MappedAt}.";
            people[teacher.Id] = SetGoal(teacher, Act.TaughtRoad, $"Showed {pupil.Name} the route: {path}",
                campSite: teacher.At);
            var lesson = road with { TeacherId = teacher.Id, LearnedAt = tick };
            people[pupil.Id] = SetGoal(pupil with { Road = lesson }, Act.LearnedRoad,
                $"{teacher.Name} showed me the route: {path} I don't know who still lives there.", campSite: teacher.At);
        }
    }

    private TradeJourney? TradeOpportunity(Person p)
    {
        if (p.Road is not { } road || p.At != road.Course[^1] || p.Pressure != null ||
            p.Lesson == null || p.Hunger >= Hungry / 2 || p.Fatigue >= Tired / 2 ||
            tick - p.Base!.Since < 7 * 24 || Frontier.InVale(road.Course[0])) return null;
        var home = RequiredCamp(p.At);
        // The traveller must have a reason to expect a seller. An abandoned
        // stop on an unstaffed road is still useful for directions.
        if (home.Origin?.From != road.Course[0] || home.Woodpile is { Length: >= WoodpileCapacity }) return null;
        return new(road.Course.Count - 1);
    }

    // Reserve both people's hour before they make competing plans. Reuse the
    // ordinary barter decision, including the seller's last-pole refusal.
    private void BargainOnRoad(Person?[] partners)
    {
        foreach (var buyer in people)
        {
            if (buyer.Trek is not { Caravan: { Trade: { Returning: false, Index: 0 } trade } trip } trek ||
                trek.Food != null || buyer.Hunger + 1 >= Hungry || buyer.Fatigue >= Tired ||
                buyer.Thirst >= Thirsty - 5) continue;
            var seller = people.FirstOrDefault(q => q.At == buyer.At && q.Base?.Site == buyer.At &&
                q.Goal.Since != tick && partners[q.Id] == null && HasSpareHour(q) && Adult(q, tick) &&
                q.Provision == null && q.TimberFrom == null && ChildOf(q.Id, tick) == null);
            var homeward = trip with { Trade = trade with { Returning = true } };
            if (seller != null && !trip.Stores.IsEmpty && trip.Stores[0].SpoilsAt > tick + 1 &&
                TryTrade(buyer, seller, CampIndex(buyer.At),
                    new TimberExpedition(trek.Since, trek.From), trip.Stores[0]))
            {
                var after = people[buyer.Id];
                if (after.Goal.Code == Act.Bought)
                {
                    homeward = homeward with { Stores = trip.Stores.RemoveAt(0) };
                    Record(after, Act.ExchangedGoods, $"Walked the route mapped at hour {buyer.Road!.MappedAt}. " +
                        $"{seller.Name} took my dried fruit in exchange for a pole.", trip.Stores[0].PatchId, buyer.At);
                }
                people[buyer.Id] = after with { Expedition = null, Trek = trek with { Caravan = homeward } };
            }
            else
                people[buyer.Id] = SetGoal(buyer with { Trek = trek with { Caravan = homeward } },
                    Act.MissedTrade, "No bargain here today. I'll take my stores home.");
        }
    }

    private Person FollowTradeRoute(Person p, Trek trek, Caravan trip)
    {
        var road = p.Road!;
        var trade = trip.Trade!;
        if (trade.Returning && trade.Index == road.Course.Count - 1)
            return SetGoal(p with { Trek = null }, Act.ReturnedFromTrade,
                $"Back at ({p.At.X}, {p.At.Y}) after visiting the other end of the road. " +
                (p.TimberFrom != null ? "I brought back a pole." : "I came back without a pole."), campSite: p.At);
        if (!trade.Returning && trade.Index == 0)
            return SetGoal(p, Act.SetOutToTrade, "I'll look for a resident willing to trade.");
        int index = trade.Index + (trade.Returning ? 1 : -1);
        var at = road.Course[index];
        if (p.At.Distance(at, Wraps) != 1 || Frontier.Water(frontier!.Terrain(at)))
            throw new InvalidOperationException($"Broken road for {p.Name} at hour {tick}.");
        var load = trip with { Trade = trade with { Index = index } };
        var mover = p with { At = at, Trek = trek with { Caravan = load } };
        return SetGoal(mover, Act.SetOutToTrade, trade.Returning
            ? "Retracing the road back to my roof."
            : $"Following {people[road.MapperId].Name}'s map from hour {road.MappedAt} to look for a spare pole.");
    }
}
