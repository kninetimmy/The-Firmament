using System.Text.Json.Serialization;

namespace Firmament.Core;

// A mark describes the bin at one hour. Neither the mark nor a memory of it reserves a meal.
public sealed record FoodTally(int MarkerId, int MarkedAt, int Portions, long Until);

public partial record CampSight
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FoodTally? FoodTally { get; init; }
}

public sealed partial class World
{
    private const int TallyHours = 24;

    private static void ValidateFoodTallies(Snapshot state)
    {
        bool Valid(FoodTally tally, int hour) =>
            state.Level.HasFoodTallies && (uint)tally.MarkerId < state.People.Length &&
            tally.MarkedAt > 0 && tally.MarkedAt <= hour && hour <= state.Tick &&
            tally.Portions is > 0 and <= GranaryCapacity &&
            tally.Until > tally.MarkedAt && tally.Until <= (long)tally.MarkedAt + TallyHours;

        foreach (var camp in state.CampRows ?? [])
            if (camp?.Commons?.FoodTally is { } tally &&
                (!Valid(tally, state.Tick) || tally.MarkedAt <= camp.Commons.OpenedAt))
                throw new InvalidDataException($"Invalid food tally at {BoatPoint(camp.Site)} at hour {state.Tick}.");

        foreach (var p in state.People)
            foreach (var sight in p.Sites ?? [])
                if (sight?.FoodTally is { } tally && (!Valid(tally, sight.Tick) || sight.Tick >= tally.Until ||
                    sight.Ruins || !sight.Roofed || !Frontier.Contains(sight.Site, state.Level.Wraps)))
                    throw new InvalidDataException($"Invalid food tally remembered by {p.Name} at hour {state.Tick}.");
    }

    private Camp MarkFoodTally(int index, Camp camp, Granary bin, Person clerk)
    {
        long until = Math.Min(bin.Stock[0].Food.SpoilsAt, (long)tick + TallyHours);
        var tally = new FoodTally(clerk.Id, tick, bin.Stock.Count, until);
        campWork.Add(index, camp.Shelter!);
        people[clerk.Id] = SetGoal(clerk, Act.MarkedFoodTally,
            $"I spent an hour cutting a notch for each portion in the granary at {BoatPoint(camp.Site)}. " +
            $"I counted {Portions(tally.Portions)}. Check again by hour {until}.", campSite: camp.Site);
        return camps[index] = camp with { Commons = camp.Commons! with { FoodTally = tally } };
    }

    // Count people under this roof, including visitors and children. A distant
    // report can justify a walk, but never a new bed or a birth on its own.
    private (int Meals, int People) TownFood(Camp camp)
    {
        int meals = (camp.Reserve?.Length ?? 0) + (camp.Granary?.Stock.Count ?? 0) + (camp.Field?.Portions ?? 0);
        if (camp.Farmland != null) meals += camp.Farmland.Sum(f => f.Portions);
        if (camp.Pot?.Portion != null) meals++;
        foreach (int id in VisiblePatches(camp.Site, stackalloc int[5])) meals += patches[id].Portions;
        return (meals, PeopleAt(camp.Site).Count(q => !q.Dead));
    }

    // Only the last step is within reach of the bin. Further out all we
    // have is the dated report and the walk on the reader's own map.
    private (Cell Site, FoodTally Report, Cell Step, int Distance)? KnownGranary(Person p, int needed)
    {
        (Cell Site, FoodTally Report, Cell Step, int Distance)? best = null;
        foreach (var sight in p.Sites ?? [])
        {
            if (sight.FoodTally is not { } report || report.Portions < needed || tick >= report.Until ||
                sight.Site == p.At) continue;
            if (Valley.Route(terrain, p, sight.Site, 1, Wraps) is not { } walk ||
                walk.Distance >= best?.Distance || (long)tick + walk.Distance >= report.Until ||
                p.Fatigue + walk.Distance * FatigueCost(p) >= Tired ||
                p.Thirst + walk.Distance * HourlyThirst(frontier!.Terrain(p.At)) >= Thirsty ||
                p.Hunger + walk.Distance >= 100) continue;
            if (walk.Distance == 0 && (FindCamp(sight.Site)?.Granary?.Stock.Count ?? 0) < needed) continue;
            best = (sight.Site, report, walk.Step, walk.Distance);
        }
        return best;
    }

    private Decision? SeekGranary(Person p)
    {
        if (p.Sites == null || !FreeForGranary(p) || FruitInReach(p) != null ||
            KnownGranary(p, 1) is not { Distance: > 0 } route) return null;
        return () => (SetGoal(p with { At = route.Step }, Act.SoughtGranary,
            $"At hour {route.Report.MarkedAt} the tally at {BoatPoint(route.Site)} showed {Portions(route.Report.Portions)}. " +
            $"I'll walk {Steps(route.Distance)} to see what's left.", campSite: route.Site), null);
    }

    private bool ReliedOnTally(Person p, int portions, int nearby)
    {
        if (KnownGranary(p, nearby + 1 - portions) is not { } route) return false;
        Record(p, Act.StayedForStores, $"I see {Portions(portions)} for me and {NeighborsSeen(nearby)}. " +
            $"The tally at {BoatPoint(route.Site)} showed {Portions(route.Report.Portions)} at hour {route.Report.MarkedAt}. " +
            "I'll stay while I can reach that granary.", null, route.Site);
        return true;
    }
}
