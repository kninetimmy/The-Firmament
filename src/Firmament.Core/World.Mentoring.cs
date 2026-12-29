namespace Firmament.Core;

public sealed partial class World
{
    private static readonly Ambition[] Crafts = [Ambition.Explore, Ambition.Build, Ambition.Provide];

    private void ArrangeMentoring(Person?[] partners)
    {
        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null &&
            p.Goal.Code is not (Act.TaughtSkill or Act.LearnedSkill or Act.Ate or Act.TrailMeal or Act.Stalk) &&
            p.TimberFrom == null && p.Ember == null && p.Provision is not { StoredAt: null } &&
            HasSpareHour(p) && ChildOf(p.Id, tick) is not { Hunger: >= Hungry - 1 };

        List<int> nearby = [];
        foreach (int teacherId in Residents.Living)
        {
            var teacher = people[teacherId];
            if (teacher.Pursuit is not { } instructor || Dependent(teacher, tick) || !Free(teacher))
                continue;
            bool searched = false;
            foreach (var craft in Crafts)
            {
                if (instructor.Experience(craft) is not { PracticedAt: int when } experience ||
                    when >= tick || !experience.Proven && instructor.Aim != Ambition.Teach) continue;

                // An interested pupil can ask any practiced neighbor. Someone
                // who wants to teach also offers an unsolicited demonstration.
                if (!searched)
                {
                    FindNearby(teacher.At, nearby);
                    searched = true;
                }
                foreach (int id in nearby)
                {
                    var pupil = people[id];
                    if (pupil.Id == teacher.Id || pupil.Pursuit is not { } learner ||
                        learner.Experience(craft) != null ||
                        !CanLearn(pupil, tick) || Dependent(pupil, tick) && CarerId(pupil) != teacher.Id ||
                        instructor.Aim != Ambition.Teach && learner.Aim != craft && learner.Aim != Ambition.Teach ||
                        !Free(pupil)) continue;

                    var lesson = new SkillLesson(teacher.Id, tick, when);
                    string technique = craft switch
                    {
                        Ambition.Explore => "set out for the river while the travel food is still fresh",
                        Ambition.Build => "gather a bough and start the frame before fatigue sets in",
                        Ambition.Provide => "check whether the stored meal will last until hunger sets in",
                        _ => throw new ArgumentOutOfRangeException(nameof(craft))
                    };
                    people[teacher.Id] = SetGoal(teacher, Act.TaughtSkill,
                        $"{craft}: spent an hour showing {pupil.Name} how to {technique}. I practiced at hour {when}.");
                    var taught = learner.WithSkill(craft, new Skill(0, null, lesson));
                    people[pupil.Id] = SetGoal(pupil with { Pursuit = taught }, Act.LearnedSkill,
                        $"{craft}: spent an hour with {teacher.Name} learning to {technique}. I'll have to try it myself.");
                    break;
                }
                if (people[teacher.Id].Goal.Since == tick) break;
            }
        }
    }
}
