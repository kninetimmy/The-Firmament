using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record ClayWrap(int WorkerId, int Tick, Cell Site);

public partial record Provision
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClayWrap? Cooling { get; init; }
}

public sealed partial class World
{
    // Optional census hooks. A shelf withdrawal can precede another use of the same food.
    partial void ObserveWrap(ClayWrap wrap);
    partial void ObserveShelfExit(Provision food, bool eaten, bool early = false);

    // The damp clay buys the same second day as a cool-season roof. Wrapping
    // never resets the clock and cannot rescue fruit after it has gone bad.
    private bool TryCoolFruit(int index, Camp camp, Person worker)
    {
        if (CurrentSeason != Season.Summer || camp.Reserve is not [{ Food: var food }, ..] ||
            food.DriedAt != null || food.Cooling != null || food.SpoilsAt != food.FreshFrom + 24L ||
            food.SpoilsAt - tick is not (>= 1 and <= 6)) return false;
        bool known = KnowsPractice(worker, Act.CooledFruit);
        if (!known && camp.SeedHeap == null && worker.Farming?.SawSpoilageAt == null) return false;
        if (FreshAtLaunch(camp.Site) is not { } water ||
            PeopleAt(camp.Site).Any(p => !p.Dead && p.Base?.Site == camp.Site && MealDue(p))) return false;

        var cooled = food with { Cooling = new(worker.Id, tick, camp.Site) };
        ObserveWrap(cooled.Cooling);
        var shelf = camp.Reserve.ToArray();
        shelf[0] = shelf[0] with { Food = cooled };
        camps[index] = camp with { Reserve = [.. shelf.OrderBy(s => s.Food.SpoilsAt)] };
        string cue = known ? "" : camp.SeedHeap is { } heap
            ? $"I found seeds from the loss at hour {heap.RottedAt}. "
            : $"I saw fruit spoil at hour {worker.Farming!.SawSpoilageAt}. ";
        FinishPractice(index, worker, Act.CooledFruit,
            $"{cue}I spent an hour wrapping the fruit from hour {food.FreshFrom} in damp bank clay " +
            $"by the water at {BoatPoint(water)}. Evaporation keeps it cool until hour {cooled.SpoilsAt} " +
            $"instead of {food.SpoilsAt}.");
        return true;
    }

    // The next spoilage pass comes before the next meal. Use the usual
    // queue, and leave the choice to anyone already due to eat at this roof.
    private bool LastHourOfWrap(Provision food) =>
        food.Cooling != null && food.DriedAt == null && food.SpoilsAt == tick + 1L;

    private bool CanEatWrapEarly(Person p)
    {
        if (p.Hunger < Hungry - 4 || p.Base?.Site != p.At) return false;
        var camp = RequiredCamp(p.At);
        if (camp.Reserve is not [var first, ..] shelf || !LastHourOfWrap(first.Food) || !CanRequest(p, out _))
            return false;
        var owner = people[first.GathererId];
        if (shelf.Length == 1 && owner.Id != p.Id && owner.Base?.Site == p.At && owner.At == p.At &&
            (camp.Mandate is not { Open: true } vote || AvailableKeeper(camp, vote) == null)) return false;
        return !PeopleAt(p.At).Any(q => !q.Dead && q.Id != p.Id && q.Base?.Site == p.At && MealDue(q));
    }

    private static void ValidateCooling(Snapshot state, Provision? food)
    {
        if (food?.Cooling is not { } wrap) return;
        var level = state.Level;
        if (!level.HasCooling || wrap.Tick > state.Tick || wrap.Tick < food.PackedAt ||
            (long)wrap.Tick - food.FreshFrom is < 18 or >= 24 ||
            Frontier.SeasonAt(level, wrap.Tick) != Season.Summer ||
            Frontier.SeasonAt(level, food.PackedAt) != Season.Summer ||
            !Frontier.Contains(wrap.Site, level.Wraps) || (uint)wrap.WorkerId >= state.People.Length ||
            state.People[wrap.WorkerId] is not { } worker || worker.Dead && worker.Goal.Since <= wrap.Tick ||
            PracticeOf(worker, Act.CooledFruit)?.FirstUse is not int first || first > wrap.Tick)
            throw new InvalidDataException($"Invalid fruit cooling at hour {wrap.Tick}.");
    }
}
