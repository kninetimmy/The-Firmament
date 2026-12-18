using System.Text.Json.Serialization;

namespace Firmament.Core;

// Directions are a report, not a sighting. The student has to walk each
// step before it joins their own trail or reveals any fruit or water.
public record RouteLesson(int TeacherId, int Tick, int Since, int PatchId, Cell[] Course)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CheckedAt { get; init; }

    internal RouteLesson Copy() => this with { Course = [.. Course] };

    internal bool Matches(RouteLesson? saved) => saved?.Course != null &&
        this == saved with { Course = Course } && Course.SequenceEqual(saved.Course);
}

public sealed partial class World
{
    private RouteLesson? DescribeRoute(Person teacher, int patchId, int hour)
    {
        if (teacher.Trip is not { EndedAt: int end } trip || end >= hour ||
            !teacher.Memory.Any(m => m.PatchId == patchId && m.Tick >= trip.Since)) return null;
        var tree = patches[patchId].Site;
        if (Frontier.InVale(tree)) return null;
        int i = Array.FindIndex(trip.Course, step => !Frontier.InVale(step) && step.Distance(tree, Wraps) <= 1 &&
            frontier!.Shore(step) is { } shore && Frontier.Fresh(shore.Code));
        return i < 0 ? null : new(teacher.Id, hour, trip.Since, patchId, trip.Course[..(i + 1)]);
    }

    private string Tell(Person student, RouteLesson route) =>
        $"Spent an hour showing {student.Name} the bank I walked to {patches[route.PatchId].Name}. " +
        $"I left home at hour {route.Since}.";

    private string Listen(RouteLesson route)
    {
        var start = route.Course[0];
        return $"{people[route.TeacherId].Name} traced a route from ({start.X}, {start.Y}) to fresh water " +
            $"near {patches[route.PatchId].Name}. I don't know how much fruit is there now.";
    }

    private bool KnowsStart(Person student, Cell start) =>
        (Valley.Familiar(student.Home, start) ||
            !Frontier.InVale(student.Home) && student.Trail?.Contains(start) == true) &&
        Valley.ToWater(terrain, student with { At = start }, frontier) is { Distance: 0 };

    private void ArrangeRouteLessons(Person?[] partners)
    {
        bool Free(Person p) => partners[p.Id] == null && Adult(p, tick) && HasSpareHour(p) &&
            p.Goal.Since != tick && p.TimberFrom == null && p.Provision is not { StoredAt: null } &&
            (!rules.HasAspirations || p.Ember == null && p.Goal.Code is not (Act.Ate or Act.TrailMeal or Act.Stalk)) &&
            ChildOf(p.Id, tick) == null;

        foreach (var teacher in people)
        {
            if (teacher.Trip?.EndedAt == null || teacher.Base != null || teacher.At != Residence(teacher) ||
                !Free(teacher)) continue;
            foreach (var sight in teacher.Memory)
            {
                if (DescribeRoute(teacher, sight.PatchId, tick) is not { } route) continue;
                var student = people.FirstOrDefault(p => p.Id != teacher.Id && p.Directions == null &&
                    p.Trip == null && p.Base == null && teacher.At.Distance(p.At, Wraps) <= 1 &&
                    !p.Memory.Any(m => m.PatchId == sight.PatchId) && Free(p) && KnowsStart(p, route.Course[0]));
                if (student == null) continue;
                people[teacher.Id] = SetGoal(teacher, Act.ToldRoute, Tell(student, route), route.PatchId);
                people[student.Id] = SetGoal(student with { Directions = route }, Act.HeardRoute, Listen(route));
                break;
            }
        }
    }

    private void RestoreRoute(Incident? lesson, Incident reply, int hour)
    {
        if (!rules.HasRouteTeaching || lesson?.PatchId is not int patch || lesson.Tick != reply.Tick ||
            reply.Code != Act.HeardRoute || lesson.PersonId == reply.PersonId)
            throw new InvalidDataException($"Unpaired route lesson at hour {reply.Tick}.");
        var teacher = people[lesson.PersonId];
        var student = people[reply.PersonId];
        if (!Adult(teacher, reply.Tick) || !Adult(student, reply.Tick) || student.Directions != null ||
            student.Trip != null || DescribeRoute(teacher, patch, reply.Tick) is not { } route ||
            !KnowsStart(student, route.Course[0]) ||
            lesson != new Incident(reply.Tick, teacher.Id, Act.ToldRoute, Tell(student, route), patch) ||
            reply != new Incident(reply.Tick, student.Id, Act.HeardRoute, Listen(route)) ||
            reply.Tick == hour && (teacher.At != Residence(teacher) || teacher.At.Distance(student.At, Wraps) > 1))
            throw new InvalidDataException($"Invalid route lesson at hour {reply.Tick}.");
        people[student.Id] = student with { Directions = route };
    }

    private (Person Person, int? Claim) CheckDirections(Person p, RiverTrip trip, RouteLesson route)
    {
        var sight = p.Memory.Single(m => m.PatchId == route.PatchId && m.Tick == tick);
        var supply = sight.Portions == 0 ? "The tree is empty." : $"I see {Portions(sight.Portions)}.";
        var reason = $"Reached the bank {people[route.TeacherId].Name} described. {supply}";
        if (rules.HasAspirations) p = p with { Directions = route with { CheckedAt = tick } };
        var arrived = SetGoal(p with { Trip = trip with { EndedAt = tick } }, Act.CheckedRoute, reason, route.PatchId);
        return (arrived, sight.Portions > 1 && p.Hunger >= Hungry / 3 ? route.PatchId : null);
    }
}
