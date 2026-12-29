namespace Firmament.Core;

public sealed partial class World
{
    private bool HasSpareHour(Person p) =>
        !p.Dead && p.Wage == null && p.Rock == null && p.Trip is not { EndedAt: null } && p.Expedition == null && p.Trek == null &&
        p.Voyage == null && p.Crossing == null && !HasAnimalShare(p) &&
        p.Goal.Code is not (Act.Resting or Act.Sleep or Act.SleepUnderRoof or Act.SavedShare or
            Act.StoredShare or Act.CampShare or Act.Offer or Act.WaitForShare) &&
        p.Goal.Code != Act.SavedForNeighbor &&
        !(p.Goal.Code is Act.TakeIn or Act.FedNeighbor && p.Goal.Since == tick) &&
        p.Fatigue + FatigueCost(p) < Tired && p.Hunger + 1 < Hungry &&
        // Only residents who could go thirsty on the driest ground need a terrain lookup.
        (p.Thirst + HourlyThirst('d') < Thirsty || p.Thirst + HourlyThirst(frontier!.Terrain(p.At)) < Thirsty);

    // Match before anyone moves. A lesson takes the whole hour from both
    // people, so neither can also walk, eat, sleep or work on another roof.
    private Person?[] PairForLessons()
    {
        var partners = new Person?[people.Length];
        List<int> nearby = [];
        bool Free(Person p) => partners[p.Id] == null && HasSpareHour(p) &&
            ChildOf(p.Id, tick) is not { Hunger: >= Hungry };

        foreach (int teacherId in Residents.Living)
        {
            var teacher = people[teacherId];
            if (teacher.Lesson == null || !Free(teacher) || !BuiltRoof(teacher, teacher.At, tick)) continue;
            FindNearby(teacher.At, nearby);
            foreach (int id in nearby)
            {
                var learner = people[id];
                if (learner.Lesson != null || !CanLearn(learner, tick) ||
                    Dependent(learner, tick) && CarerId(learner) != teacher.Id || !Free(learner)) continue;
                partners[teacher.Id] = learner;
                partners[learner.Id] = teacher;
                break;
            }
        }
        return partners;
    }

    private bool BuiltRoof(Person teacher, Cell site, int hour)
    {
        var plot = site == Residence(teacher) ? shelters![teacher.PlotId] : FindCamp(site)?.Shelter;
        if (plot == null) return false;
        foreach (var part in plot.Parts)
            if (part.Kind == PartKind.Roof && part.BuilderId == teacher.Id && part.Tick < hour) return true;
        return false;
    }

    private static string ShowRoof(Person student, Cell site) =>
        $"Spent an hour showing {student.Name} how the two supports carry the beam at ({site.X}, {site.Y}).";

    private static string TryRoof(Person teacher, Cell site) =>
        $"Spent an hour with {teacher.Name} at ({site.X}, {site.Y}). I traced the beam to both supports. I can try this myself.";

    private Person TakeLesson(Person person, Person partner)
    {
        person = person with { Fatigue = person.Fatigue + 1 };
        if (person.Lesson != null)
            return SetGoal(person, Act.Teach, ShowRoof(partner, person.At));
        var lesson = new ShelterLesson(tick, partner.Id) { Practiced = true };
        return SetGoal(person with { Lesson = lesson }, Act.Practice, TryRoof(partner, partner.At));
    }

    // The student may appear before the teacher in decision order. Reconcile
    // both accounts after the journal has been read, including the exact site.
    private Incident RestorePractice(Incident e, int last)
    {
        var student = people[e.PersonId];
        if (!rules.CanTeach || last != 0 || e.PatchId != null || e.CampSite != null ||
            student.Lesson is not { Practiced: true, TeacherId: int id } lesson || lesson.Tick != e.Tick ||
            id < 0 || id >= people.Length || people[id].Lesson is not { } prior || prior.Tick >= e.Tick)
            throw new InvalidDataException($"Invalid shelter practice at hour {e.Tick}.");

        var teacher = people[id];
        foreach (var site in camps.Select(c => c.Site).Prepend(teacher.Home))
        {
            if (BuiltRoof(teacher, site, e.Tick) && e.Detail == TryRoof(teacher, site))
                return new(e.Tick, id, Act.Teach, ShowRoof(student, site));
        }
        throw new InvalidDataException($"No demonstration roof for {student.Name} at hour {e.Tick}.");
    }
}
