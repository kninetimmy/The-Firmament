using System.Collections.Immutable;

namespace Firmament.Core;

public sealed partial class World
{
    // A meeting place can risk its repair stock while the roof is still
    // sound. The pole has to be replaced before the next renewal.
    private CampPole? TakeTownPole(Person p, int index)
    {
        if (TakeSpare(index) is { } spare) return spare;
        var camp = camps[index];
        if (!rules.HasDaughterTowns || camp.Commons == null ||
            campWork.ContainsKey(index) || camp.IsRuin(tick) || RoofDue(camp.Shelter!)) return null;
        var bed = camp.Shelter!;
        if (bed.Branches > 0)
        {
            campWork.Add(index, bed with { Branches = bed.Branches - 1 });
            return new(p.Id, camp.Site, tick);
        }
        if (camp.Woodpile is not [var pole]) return null;
        campWork.Add(index, bed);
        camps[index] = camp with { Woodpile = null };
        return pole;
    }

    // The rack saves work, not knowledge. With a route proposed, someone
    // who already knows how to dry fruit can put up one portion by hand.
    private bool DryRation(int index, Camp camp, IEnumerable<Person> residents, Func<Person, bool> free)
    {
        var bin = camp.Granary!;
        int next = bin.Stock.FindIndex(s => s.Food.DriedAt == null);
        if (next < 0 || residents.FirstOrDefault(p => p.Drying != null && free(p)) is not { } worker)
            return false;

        var portion = bin.Stock[next];
        var food = portion.Food with { DriedAt = tick };
        var stock = bin.Stock.SetItem(next, portion with { Food = food });
        campWork.Add(index, camp.Shelter!);
        camps[index] = camp with { Granary = bin with { Stock = stock.OrderBy(s => s.Food.SpoilsAt).ToImmutableList() } };
        var skill = worker.Drying!;
        people[worker.Id] = SetGoal(worker with
        {
            Drying = new(skill.Practice + 1, tick, skill.Lesson),
            Fatigue = worker.Fatigue + 1
        }, Act.DriedRation, $"After the report at hour {camp.Proposal!.ReportedAt}, I spent an hour drying " +
            $"{people[portion.GathererId].Name}'s portion from hour {food.PackedAt} by hand. " +
            $"It stays in the granary until someone takes it or it spoils at hour {food.SpoilsAt}.",
            food.PatchId, camp.Site, food.Crop);
        return true;
    }

    private bool KeepingHousehold(Person p) =>
        p.Base?.Site == p.At && p.Pressure == null && p.Road == null &&
        !(p.NoPlotAt is int denied && tick - denied < ReconsiderDays * 24) &&
        !p.Pursuit!.WillTry(Ambition.Explore) && RequiredCamp(p.At) is { Commons: not null } camp &&
        HasTownStock(camp);
}
