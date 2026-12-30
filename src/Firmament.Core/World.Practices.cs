using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

// A lesson is permission to try. Only doing the work earns a demonstration.
public sealed record CraftPractice(Act Method, Cell Site, int LearnedAt, int? FirstUse, SkillLesson? Lesson = null);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableList<CraftPractice>? Practices { get; init; }
}

public sealed partial class World
{
    private static bool IsPracticeEvent(Act code) => code is >= Act.CooledFruit and <= Act.LostPractice;

    private static CraftPractice? PracticeOf(Person p, Act method) =>
        p.Practices?.Find(c => c?.Method == method);

    private static bool KnowsPractice(Person p, Act code) => PracticeOf(p, code) != null;

    private bool FreeForPractice(Person p, Person?[] partners) =>
        p.Base?.Site == p.At && p.Goal.Since != tick && partners[p.Id] == null && p.Illness == null &&
        p.TimberFrom == null && p.Provision == null && p.Ember == null && p.Fatigue + 2 < Tired &&
        !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) &&
        Adult(p, tick) && HasSpareHour(p) && !MealDue(p);

    // Water must be protected before the square is cleared. Other work waits for
    // meal reserves and competes for the same hour at the roof as older trades.
    private void ArrangePractices(Person?[] partners, bool health)
    {
        foreach (int id in Residents.Living)
        {
            var worker = people[id];
            if (!FreeForPractice(worker, partners)) continue;
            int index = LocalWorkCamp(worker);
            if (index < 0) continue;
            var camp = camps[index];
            if (health)
            {
                if (!TryProtectWater(index, camp, worker) && rules.HasNursing)
                    TryNurseNeighbor(index, camp, worker);
                continue;
            }

            if (TryDemonstrate(index, camp, worker, partners)) continue;
            if (TryCoolFruit(index, camp, worker)) continue;
            if (rules.HasAxleCare && TryTendAxle(index, camp, worker)) continue;
            if (rules.HasBridgeBracing && TryBraceBridge(index, camp, worker)) continue;
            if (rules.HasHullCaulking && TryCaulkHull(index, camp, worker)) continue;
            if (rules.HasPassageLogs && TryMeasurePassage(index, camp, worker)) continue;
            if (rules.HasSteamTrials && TryLiftLid(index, camp, worker)) continue;
            if (rules.HasWagonways) TryLayWagonway(index, camp, worker);
        }
    }

    private void FinishPractice(int index, Person worker, Act code, string detail)
    {
        var known = PracticeOf(worker, code);
        string source;
        if (known == null)
        {
            var find = new CraftPractice(code, worker.At, tick, tick);
            worker = worker with { Practices = (worker.Practices ?? []).Add(find) };
            source = "I tried this for the first time.";
        }
        else
        {
            if (known.FirstUse == null)
                worker = worker with { Practices = worker.Practices!.Replace(known, known with { FirstUse = tick }) };
            source = known.Lesson is { } lesson
                ? $"{people[lesson.TeacherId].Name} taught me at hour {lesson.Tick}."
                : $"I first tried this at hour {known.LearnedAt}.";
        }
        // VisitCamps records the use. A timber withdrawal may already hold the work slot.
        campWork.TryAdd(index, camps[index].Shelter!);
        people[worker.Id] = SetGoal(worker with { Fatigue = worker.Fatigue + 1 }, code,
            $"{detail} {source}", campSite: worker.At);
    }

    private bool TryDemonstrate(int index, Camp camp, Person teacher, Person?[] partners)
    {
        var work = teacher.Goal;
        if (work.Since != tick - 1 || work.Code is < Act.CooledFruit or > Act.LaidWagonway ||
            PracticeOf(teacher, work.Code)?.FirstUse == null) return false;
        var pupil = PeopleAt(camp.Site).FirstOrDefault(p => p.Id != teacher.Id &&
            FreeForPractice(p, partners) && !KnowsPractice(p, work.Code));
        if (pupil == null) return false;

        var lesson = new SkillLesson(teacher.Id, tick, work.Since);
        var craft = new CraftPractice(work.Code, camp.Site, tick, null, lesson);
        campWork.Add(index, camp.Shelter!);
        people[teacher.Id] = SetGoal(teacher with { Fatigue = teacher.Fatigue + 1 }, Act.TaughtPractice,
            $"I spent an hour showing {pupil.Name} my work from hour {work.Since}: {work.Code.Label()}.",
            campSite: camp.Site);
        people[pupil.Id] = SetGoal(pupil with
        {
            Practices = (pupil.Practices ?? []).Add(craft),
            Fatigue = pupil.Fatigue + 1
        }, Act.LearnedPractice, $"{teacher.Name} showed me the work from hour {work.Since}: {work.Code.Label()}. " +
            "I'll have to try it myself before I can teach it.", campSite: camp.Site);
        return true;
    }

    private void NotePracticeLoss(Person p)
    {
        if (p.Base is not { } home || RequiredCamp(home.Site).IsRuin(tick)) return;
        foreach (var craft in p.Practices!)
        {
            if (people.Any(q => !q.Dead && q.Base?.Site == home.Site && KnowsPractice(q, craft.Method))) continue;
            Record(p, Act.LostPractice, $"{p.Name} died. No resident here remembers the method: {craft.Method.Label()}.",
                null, home.Site);
        }
    }

    private static bool EnabledPractice(RuleSet level, Act code) => code switch
    {
        Act.CooledFruit => level.HasCooling,
        Act.ProtectedWater => level.HasWaterProtection,
        Act.NursedNeighbor => level.HasNursing,
        Act.TendedAxle => level.HasAxleCare,
        Act.BracedBridge => level.HasBridgeBracing,
        Act.CaulkedHull => level.HasHullCaulking,
        Act.MeasuredPassage => level.HasPassageLogs,
        Act.TurnedWaterwheel => level.HasWaterwheels,
        Act.LiftedLid => level.HasSteamTrials,
        Act.LaidWagonway => level.HasWagonways,
        _ => false
    };

    private static void ValidatePractices(Snapshot state)
    {
        var level = state.Level;
        foreach (var p in state.People)
        {
            if (p.Practices is not { } skills) continue;
            InvalidDataException Error() => new($"Invalid craft evidence for {p.Name} at hour {state.Tick}.");
            if (skills.Count == 0) throw Error();
            HashSet<Act> seen = [];
            foreach (var craft in skills)
            {
                if (craft == null || !EnabledPractice(level, craft.Method) || !seen.Add(craft.Method) ||
                    !Frontier.Contains(craft.Site, level.Wraps) || craft.LearnedAt <= 0 || craft.LearnedAt > state.Tick ||
                    !Adult(p, craft.LearnedAt) || p.Dead && craft.LearnedAt >= p.Goal.Since ||
                    craft.FirstUse is int use && (use > state.Tick || p.Dead && use >= p.Goal.Since))
                    throw Error();
                if (craft.Lesson is not { } lesson)
                {
                    if (craft.FirstUse != craft.LearnedAt) throw Error();
                    continue;
                }
                if (lesson.Tick != craft.LearnedAt || lesson.PracticedAt != lesson.Tick - 1 ||
                    craft.FirstUse <= lesson.Tick || lesson.TeacherId == p.Id ||
                    (uint)lesson.TeacherId >= state.People.Length ||
                    state.People[lesson.TeacherId] is not { } teacher || teacher.Id != lesson.TeacherId ||
                    teacher.Dead && teacher.Goal.Since <= lesson.Tick ||
                    PracticeOf(teacher, craft.Method)?.FirstUse is not int proof || proof > lesson.PracticedAt)
                    throw Error();
            }
        }
    }
}
