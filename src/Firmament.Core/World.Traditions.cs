namespace Firmament.Core;

// A learner keeps the source vote as well as the person who explained it.
public record CampCustom(int TeacherId, int LearnedAt, Cell Site, int KeeperId, int VoteAt, Cell Origin, bool ShareLast);

public sealed partial class World
{
    private const string TaughtCustom = "Taught a custom";
    private const string LearnedCustom = "Learned a custom";

    private void TeachCustoms(Person?[] partners)
    {
        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null &&
            p.TimberFrom == null && p.Ember == null && HasSpareHour(p);

        foreach (var child in people)
        {
            if (child.Custom != null || !Dependent(child, tick) || !CanLearn(child, tick) || !Free(child)) continue;
            var teacher = people[CarerId(child)];
            if (teacher.Base?.Site != child.At || teacher.At != child.At || !Free(teacher)) continue;
            var camp = camps.Single(c => c.Site == child.At);
            if (!camp.Shelter!.Covered || camp.IsRuin(tick)) continue;

            // A keeper knows the local vote. Other caregivers can only pass
            // on what they were taught, even if they have since moved away.
            var custom = camp.Mandate is { } vote && vote.KeeperId == teacher.Id
                ? new CampCustom(teacher.Id, tick, camp.Site, teacher.Id, vote.Since, camp.Site, vote.Open)
                : teacher.Custom is { } inherited
                    ? inherited with { TeacherId = teacher.Id, LearnedAt = tick, Site = camp.Site }
                    : null;
            if (custom == null) continue;
            string rule = custom.ShareLast ? "share the last portion" : "let the contributor claim the last portion first";
            string origin = $"At ({custom.Origin.X}, {custom.Origin.Y}) the vote at hour {custom.VoteAt} was to {rule}.";
            people[teacher.Id] = SetGoal(teacher, TaughtCustom,
                $"Spent an hour explaining our custom to {child.Name}. {origin}", campSite: camp.Site);
            people[child.Id] = SetGoal(child with { Custom = custom }, LearnedCustom,
                $"Spent an hour with {teacher.Name}. {origin}", campSite: camp.Site);
        }
    }
}
