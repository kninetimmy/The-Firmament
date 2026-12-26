using System.Text.Json.Serialization;

namespace Firmament.Core;

[JsonConverter(typeof(JsonStringEnumConverter<Ambition>))]
public enum Ambition { Explore, Build, Provide, Teach }

public sealed record SkillLesson(int TeacherId, int Tick, int PracticedAt);
public sealed record BankInterest(Cell Water, int SeenAt);

// A lesson can change a decision. Passing it on requires doing the work oneself.
public sealed record Skill(int Practice, int? PracticedAt, SkillLesson? Lesson = null)
{
    internal bool Proven => Practice >= 2 || Practice > 0 && Lesson != null;
}

public sealed record Pursuit(Ambition Aim, int Since, Skill? Navigation = null, Skill? Building = null,
    Skill? Provisioning = null, Skill? Teaching = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BankInterest? Curiosity { get; init; }

    internal bool WillTry(Ambition craft) =>
        Aim == craft || craft == Ambition.Explore && Curiosity != null ||
        Experience(craft) is { Proven: true } or { Lesson: not null };

    internal Skill? Experience(Ambition skill) => skill switch
    {
        Ambition.Explore => Navigation,
        Ambition.Build => Building,
        Ambition.Provide => Provisioning,
        Ambition.Teach => Teaching,
        _ => throw new ArgumentOutOfRangeException(nameof(skill))
    };

    internal Pursuit WithSkill(Ambition skill, Skill progress) => skill switch
    {
        Ambition.Explore => this with { Navigation = progress },
        Ambition.Build => this with { Building = progress },
        Ambition.Provide => this with { Provisioning = progress },
        Ambition.Teach => this with { Teaching = progress },
        _ => throw new ArgumentOutOfRangeException(nameof(skill))
    };
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Pursuit? Pursuit { get; init; }
}

public sealed partial class World
{
    private static string Purpose(Ambition aim) => aim switch
    {
        Ambition.Explore => "follow fresh water beyond familiar ground",
        Ambition.Build => "get a roof up before it's time to sleep",
        Ambition.Provide => "put food by and use it before it spoils",
        Ambition.Teach => "pass on what I've learned by doing",
        _ => throw new ArgumentOutOfRangeException(nameof(aim))
    };

    private Person GiveAspiration(Person p)
    {
        var aim = (Ambition)(frontier!.Sample(DecisionKey(p), p.BornAt!.Value, 83) % 4);
        Record(p, Act.ChoseAim, $"{aim}: {Purpose(aim)}.", null);
        return p with { Pursuit = new(aim, tick) };
    }

    // A question can outlast a change of ambition. Remember the actual
    // source and hour, without inventing a route or a food sighting.
    private void NoticeBank(Person p)
    {
        if (p.BornAt is not > 0 || Adult(p, tick) || !CanLearn(p, tick) ||
            p.Pursuit is not { Navigation: null, Curiosity: null } pursuit ||
            pursuit.Aim != Ambition.Explore && frontier!.Sample(DecisionKey(p), p.BornAt.Value, 92) >= 64 ||
            frontier!.Shore(p.At) is not { } bank || !Frontier.Fresh(bank.Code)) return;
        people[p.Id] = p with { Pursuit = pursuit with { Curiosity = new(bank.Site, tick) } };
        Record(p, Act.WonderedAboutRiver,
            $"I saw fresh water at ({bank.Site.X}, {bank.Site.Y}). Where else could I find food along a bank?", null);
    }

    // Only successful work counts. A reported route, a failed claim or watching
    // a beam go up gives no practice. A meal claim can replace the travel goal.
    private void ReflectOnExperience()
    {
        for (int i = events.Count - 1; i >= 0 && events[i].Tick == tick; i--)
        {
            var e = events[i];
            if (e.Code is Act.SawWater or Act.Drank) NoticeBank(people[e.PersonId]);
            Ambition? skill = e.Code switch
            {
                Act.TurnBack or Act.CheckedRoute or Act.RiverFruit => Ambition.Explore,
                Act.SetPost or Act.RaisedBeam or Act.LaidRoof or Act.Renewed or Act.Repaired => Ambition.Build,
                Act.Stored or Act.StockedCamp or Act.AteStored or Act.StoredShare => Ambition.Provide,
                Act.TaughtSkill or Act.TaughtCustom or Act.ToldRoute or Act.Teach => Ambition.Teach,
                _ => null
            };
            if (skill == null) continue;
            var p = people[e.PersonId];
            if (skill == Ambition.Explore && p.Trip?.EndedAt != tick) continue;
            var pursuit = p.Pursuit!;
            var prior = pursuit.Experience(skill.Value);
            if (prior is { Proven: true }) continue;

            var progress = new Skill((prior?.Practice ?? 0) + 1, tick, prior?.Lesson);
            pursuit = pursuit.WithSkill(skill.Value, progress);
            string source = prior?.Lesson is { } lesson
                ? $" {people[lesson.TeacherId].Name} taught me at hour {lesson.Tick}."
                : "";
            Record(p, Act.GainedExperience,
                $"{skill}: {e.Kind} at hour {tick}.{source} " +
                (progress.Proven ? "I've had enough practice to pass this on." : "That was my first try."), e.PatchId);

            // Give young people a chance to try adult work before an early
            // success with a frame displaces a hope of exploring the river.
            if (progress.Proven && skill != pursuit.Aim && Adult(p, tick) && tick - pursuit.Since >= 7 * 24 &&
                (pursuit.Experience(pursuit.Aim)?.Practice is null or 0 || skill == Ambition.Teach))
            {
                Record(p, Act.RevisedAim,
                    $"{pursuit.Aim} since hour {pursuit.Since}. Today's work ({e.Kind}) changed my mind. " +
                    $"{skill}: I'll {Purpose(skill.Value)}.", e.PatchId);
                pursuit = pursuit with { Aim = skill.Value, Since = tick };
            }
            people[p.Id] = p with { Pursuit = pursuit };
        }
    }

    private string Motivation(Pursuit pursuit, Ambition skill)
    {
        if (pursuit.Experience(skill)?.Lesson is { } lesson)
            return $"{people[lesson.TeacherId].Name} taught me at hour {lesson.Tick}.";
        if (pursuit.Experience(skill) is { Proven: true } practice)
            return $"I practiced this at hour {practice.PracticedAt}.";
        if (skill == Ambition.Explore && pursuit.Curiosity is { } question)
            return $"I've wondered where water might lead since I saw the bank at hour {question.SeenAt}.";
        return $"I want to {Purpose(pursuit.Aim)}.";
    }

    private Decision? PursueAim(Person p)
    {
        if (p.Pursuit is not { } pursuit || p.Goal.Since == tick || p.Fatigue >= Tired ||
            p.Goal.Code is Act.Resting or Act.Sleep or Act.SleepUnderRoof || p.TimberFrom != null ||
            p.Base != null || p.At != Residence(p)) return null;

        // Eat an actual stored portion before it would be lost, leaving time
        // for the ordinary handoff if a child needs a share.
        if (pursuit.WillTry(Ambition.Provide) &&
            p.Provision is { StoredAt: not null } food && p.Hunger >= Hungry / 2 &&
            food.SpoilsAt <= (long)tick + Hungry - p.Hunger)
            return () =>
            {
                Record(p, Act.TriedSkill, $"{Motivation(pursuit, Ambition.Provide)} " +
                    $"The portion will spoil at hour {food.SpoilsAt}, before I usually eat.", food.PatchId);
                return (RetrieveFood(p, food), null);
            };

        if (p.Lesson == null || !pursuit.WillTry(Ambition.Build)) return null;
        var bed = shelters![p.PlotId];
        if (bed.Covered || !bed.Gathered && bed.Branches == 0) return null;
        return () =>
        {
            if (!IsWork(p.Goal.Code))
                Record(p, Act.TriedSkill, $"{Motivation(pursuit, Ambition.Build)} " +
                    "The bed is open. I'll work while I still have the strength.", null);
            if (bed.Gathered) return (WorkOnShelter(p, bed)!, null);

            // The ordinary gathering account assumes work began out of fatigue.
            var work = bed.Work(p.Id, tick)!.Value;
            shelters[p.PlotId] = work.After;
            return (SetGoal(p with { Fatigue = p.Fatigue + 1 }, work.Action,
                $"Gathered a bough before I needed rest. {work.After.Branches} left here. " +
                "One hour of work raised fatigue by 2."), null);
        };
    }
}
