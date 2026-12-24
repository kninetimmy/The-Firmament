using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record RackLesson(int TeacherId, int Tick);
public sealed record RackStudy(int MakerId, int BuiltAt, int Tick);
public sealed record RackMaking(int? SplitAt = null, int? BuiltAt = null, RackLesson? Lesson = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RackStudy? Study { get; init; }
}
public sealed record DryingRack(int MakerId, int BuiltAt, CampPole Pole, int Batches = 0);
public sealed record RackBatch(DryingRack Rack, CampPortion Extra);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RackMaking? RackMaking { get; init; }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DryingRack? Rack { get; init; }
}

public sealed partial class World
{
    private const int RackBatches = 2;

    private static bool IsRackEvent(Act code) =>
        code is Act.SplitRackPole or Act.BuiltRack or Act.LearnedRack or Act.StudiedRack or Act.LostRack;

    // Paid work has first claim on the space. Only someone at the shelf can see
    // the surplus. A pupil can carry the method away, never the camp's rack.
    private void ArrangeRacks(Func<Person, bool> free)
    {
        List<int> nearby = [];
        Person? FindPupil(Person maker, Cell site)
        {
            FindPeopleWithinStep(site, nearby);
            return nearby.Select(id => people[id]).FirstOrDefault(q => q.Id != maker.Id &&
                q.At == site && q.RackMaking == null && Adult(q, tick) && free(q));
        }

        foreach (var maker in people)
        {
            if (maker.Hunger >= Hungry / 2 || !Adult(maker, tick) ||
                maker.RackMaking == null && (maker.Lesson == null || maker.Drying is not { Practice: > 0 }) ||
                !free(maker)) continue;
            int index = CampIndex(maker.At);
            var camp = camps[index];
            if (camp.Rack != null || !HasSpare(index) || camp.Reserve is not { Length: >= 2 } shelf ||
                shelf.Count(s => s.Food.DriedAt == null) < 2) continue;

            var pole = RemoveSpare(index);
            var craft = maker.RackMaking;
            if (craft == null && maker.Pursuit?.Building is not { Proven: true })
            {
                people[maker.Id] = PoleWork(maker with { RackMaking = new(SplitAt: tick) }, Act.SplitRackPole,
                    "Two portions need drying. The spare pole split when I bent it. Next time I'll brace it against the beam. " +
                    Origin(pole), camp.Site, pole);
                continue;
            }

            var pupil = FindPupil(maker, camp.Site);
            string method = craft?.Lesson is { } lesson
                ? $"{people[lesson.TeacherId].Name} showed me at hour {lesson.Tick}."
                : craft?.Study is { } study ? $"I copied the brace I studied at hour {study.Tick}."
                : craft?.SplitAt is int split ? $"I split the first pole at hour {split}." : "I used what I know about framing.";
            string helper = pupil == null ? "" : $" {pupil.Name} helped me brace it.";
            camps[index] = camps[index] with { Rack = new(maker.Id, tick, pole) };
            people[maker.Id] = PoleWork(maker with { RackMaking = (craft ?? new()) with { BuiltAt = tick } },
                Act.BuiltRack, $"Braced the spare pole against the beam to dry two portions together. {method}{helper} " +
                Origin(pole), camp.Site, pole);
            if (pupil != null)
                people[pupil.Id] = SetGoal(pupil with
                {
                    RackMaking = new(Lesson: new(maker.Id, tick)),
                    Fatigue = pupil.Fatigue + 1
                }, Act.LearnedRack, $"{maker.Name} showed me how to brace a drying rack. I can build one myself.",
                    campSite: camp.Site);
        }
    }

    // A resident who understands the beam can follow the brace without a teacher.
    // Drying or building on this frame has already claimed the hour.
    private void StudyRacks(Func<Person, bool> free)
    {
        foreach (var student in people)
        {
            if (student.RackMaking != null || student.Lesson == null ||
                student.Hunger >= Hungry / 2 || !free(student)) continue;
            int index = LocalWorkCamp(student);
            if (index < 0 || camps[index].Rack is not { } rack) continue;

            campWork.Add(index, camps[index].Shelter!);
            people[student.Id] = SetGoal(student with
            {
                RackMaking = new() { Study = new(rack.MakerId, rack.BuiltAt, tick) },
                Fatigue = student.Fatigue + 1
            }, Act.StudiedRack, "Spent an hour tracing the rack pole to the beam. I can copy the brace.",
                campSite: student.At);
        }
    }
}
