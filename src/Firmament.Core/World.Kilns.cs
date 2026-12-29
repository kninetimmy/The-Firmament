using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record FiringLesson(int TeacherId, int Tick, int PracticeAt);
public sealed record Charcoal(int SavedAt, CampPole Pole);
public sealed record PitKiln(BankClayLoad Lining, MasonryWork? Flue = null, Charcoal? Fuel = null);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FiringLesson? FiringLesson { get; init; }
}

public sealed partial class World
{
    private static void ValidateKilns(Snapshot state)
    {
        var level = state.Level;
        bool Worker(int id, int hour) => (uint)id < state.People.Length && state.People[id] is { } p &&
            Adult(p, hour) && (!p.Dead || p.Goal.Since > hour);
        foreach (var p in state.People)
            if (p.FiringLesson is { } lesson && (!level.HasKilns || lesson.TeacherId == p.Id ||
                lesson.PracticeAt < 1 || lesson.PracticeAt >= lesson.Tick || lesson.Tick > state.Tick ||
                !Worker(lesson.TeacherId, lesson.Tick)))
                throw new InvalidDataException($"Invalid firing lesson for {p.Name}.");

        foreach (var camp in state.CampRows ?? [])
        {
            if (camp?.Workshop is not { Kiln: { } kiln } pit) continue;
            var lining = kiln.Lining;
            if (!level.HasKilns || lining == null || lining.DugAt <= pit.BuiltAt || lining.DugAt > state.Tick ||
                !Worker(lining.DiggerId, lining.DugAt) || !Frontier.Contains(lining.Bank, level.Wraps) ||
                camp.Site.Distance(lining.Bank, level.Wraps) > 1 ||
                kiln.Flue is { } flue && (flue.Tick - lining.DugAt < 2 || flue.Tick > state.Tick || !Worker(flue.PersonId, flue.Tick)) ||
                kiln.Fuel is { } fuel && (fuel.Pole == null || fuel.SavedAt <= lining.DugAt || fuel.SavedAt > state.Tick ||
                    fuel.Pole.StoredAt >= fuel.SavedAt || (uint)fuel.Pole.SupplierId >= state.People.Length))
                throw new InvalidDataException($"Invalid kiln at {BoatPoint(camp.Site)}.");
        }
    }

    // A fired vessel, a second batch or a load of untested rock gives a
    // potter a reason to bank heat. Nobody knows the grade yet.
    private void ImprovePits(IEnumerable<Person> available, Func<Person, bool> free, List<int> nearby)
    {
        foreach (var maker in available)
        {
            if (maker.LastPotFiredAt is not int practice) continue;
            int index = LocalWorkCamp(maker);
            if (index < 0 || camps[index] is not { Workshop: { } pit } camp ||
                RoofDue(camp.Shelter!) || pit.Kiln?.Flue != null) continue;
            bool ore = !camp.Ore.IsDefaultOrEmpty;
            if (!ore && (pit.Kiln != null || camp.Pot?.FiredAt == null && practice <= pit.BuiltAt)) continue;
            var residents = ResidentsAtShelf(camp.Site, nearby);
            if (residents.Any(MealDue) || BankClay(camp.Site) is not { } bank) continue;

            var kiln = pit.Kiln;
            Act action;
            string reason;
            if (kiln == null)
            {
                kiln = new(new(maker.Id, bank, tick));
                action = Act.LinedKiln;
                reason = $"After firing a pot at hour {practice}, I lined the pit from hour {pit.BuiltAt} " +
                    $"with clay from {BoatPoint(bank)}. I can bank charcoal between firings.";
            }
            else
            {
                if (tick - kiln.Lining.DugAt < 2) continue;
                kiln = kiln with { Flue = new(maker.Id, tick) };
                action = Act.BuiltSmelter;
                reason = $"To test the rock delivered at hour {camp.Ore[0].DeliveredAt}, I shaped a draft channel " +
                    $"from clay at {BoatPoint(bank)} in the kiln lined at hour {kiln.Lining.DugAt}.";
            }

            var helper = residents.FirstOrDefault(q => q.Id != maker.Id && q.LastPotFiredAt == null &&
                q.FiringLesson == null && free(q));
            if (helper != null)
            {
                reason += $" {helper.Name} helped and practiced lighting the shavings.";
                people[helper.Id] = SetGoal(helper with
                {
                    FiringLesson = new(maker.Id, tick, practice),
                    Fatigue = helper.Fatigue + 1
                }, Act.LearnedFiring, $"While helping {maker.Name} at the pit, I practiced lighting shavings by friction. " +
                    $"They fired a pot that way at hour {practice}.", campSite: camp.Site);
            }
            campWork.Add(index, camp.Shelter!);
            camps[index] = camp with { Workshop = pit with { Kiln = kiln } };
            people[maker.Id] = SetGoal(maker with { Fatigue = maker.Fatigue + 1 }, action, reason, campSite: camp.Site);
        }
    }

    // A lined kiln keeps one charge from a fresh pole. Spending that charge
    // cannot produce another one. The original pole follows both batches.
    private CampPole KilnFuel(int index, out int? savedAt)
    {
        var camp = camps[index];
        var pit = camp.Workshop;
        savedAt = null;
        if (pit?.Kiln is not { } kiln) return RemoveSpare(index);
        CampPole pole;
        if (kiln.Fuel is { } saved)
        {
            campWork.Add(index, camp.Shelter!);
            pole = saved.Pole;
            savedAt = saved.SavedAt;
            kiln = kiln with { Fuel = null };
        }
        else
        {
            pole = RemoveSpare(index);
            kiln = kiln with { Fuel = new(tick, pole) };
        }
        camps[index] = camps[index] with { Workshop = pit with { Kiln = kiln } };
        return pole;
    }
}
