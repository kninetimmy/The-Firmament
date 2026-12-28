using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record TownHall(int BuilderId, int BuiltAt, int HelperId, CampPole Pole,
    int? RoadBackerId = null, int? RoadBackedAt = null, int? RoadApproverId = null, int? RoadApprovedAt = null);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TownHall? Hall { get; init; }
}

public sealed partial class World
{
    private static void ValidateTownHalls(Snapshot state)
    {
        bool Worker(int id, int hour) => (uint)id < state.People.Length && state.People[id] is { } p &&
            Adult(p, hour) && (!p.Dead || p.Goal.Since > hour);

        foreach (var camp in state.CampRows ?? [])
        {
            if (camp?.Hall is not { } hall) continue;
            InvalidDataException Error() => new($"Invalid town hall at {BoatPoint(camp.Site)} at hour {state.Tick}.");
            if (!state.Level.HasTownCenters || !Frontier.Contains(camp.Site, state.Level.Wraps) ||
                camp.Shelter == null || camp.IsRuin(state.Tick) || camp.Founded < 0 ||
                camp.Commons is not { } square || square.OpenedAt < camp.Founded || hall.BuiltAt <= square.OpenedAt ||
                hall.BuiltAt > state.Tick || hall.BuiltAt > camp.LastUsed || hall.BuilderId == hall.HelperId ||
                !Worker(hall.BuilderId, hall.BuiltAt) || !Worker(hall.HelperId, hall.BuiltAt) ||
                hall.Pole is not { } pole || (uint)pole.SupplierId >= state.People.Length ||
                !Frontier.Contains(pole.Tree, state.Level.Wraps) || pole.StoredAt <= 0 || pole.StoredAt > hall.BuiltAt)
                throw Error();

            if (hall.RoadBackedAt is not int backed)
            {
                if (hall.RoadBackerId != null || hall.RoadApproverId != null || hall.RoadApprovedAt != null) throw Error();
                continue;
            }
            if (camp.MainRoad is not { Trips: >= 3 } road || backed <= road.LastTripAt ||
                backed <= hall.BuiltAt || backed > state.Tick || backed > camp.LastUsed ||
                hall.RoadBackerId is not int backer || !Worker(backer, backed)) throw Error();
            if (hall.RoadApprovedAt is int approved)
            {
                if (approved <= backed || approved > state.Tick || approved > camp.LastUsed ||
                    hall.RoadApproverId is not int approver || approver == backer || !Worker(approver, approved))
                    throw Error();
            }
            else if (hall.RoadApproverId != null) throw Error();
        }
    }

    // A lost covering suspends meetings. Ruin takes the frame and its marks.
    private void AgeTownHalls()
    {
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Hall is not { } hall || !camp.IsRuin(tick)) continue;
            Record(people[hall.BuilderId], Act.LostTownHall,
                $"The meeting place fell to ruin. Lost the town hall built at hour {hall.BuiltAt} and its marks.",
                null, camp.Site);
            camps[i] = camp with { Hall = null };
        }
    }

    private void ArrangeTownHalls(Person?[] partners)
    {
        List<int> nearby = [];
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Commons is not { } square || square.OpenedAt >= tick ||
                square.SickAt != null && (square.CleanedAt == null || square.CleanedAt < square.SickAt)) continue;
            if (camp.Hall != null && (camp.Hall.RoadApprovedAt != null ||
                camp.MainRoad is not { Trips: >= 3, OpenedAt: null })) continue;
            if (!GranaryWorkSpace(i) || RoofDue(camp.Shelter!)) continue;

            var (meals, mouths) = TownFood(camp);
            if (mouths == 0 || meals < mouths || PeopleAt(camp.Site).Any(p => !p.Dead && MealDue(p))) continue;
            int Effort(Person p) => (camp.Hall == null ? 1 : 0) + (p.At == camp.Site ? 0 : 1);
            bool Free(Person p) => p.Base?.Site == p.At && p.Goal.Since != tick && partners[p.Id] == null &&
                Adult(p, tick) && p.Illness == null && p.TimberFrom == null && p.Ember == null && p.Provision == null &&
                !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) &&
                p.Fatigue + 1 + Effort(p) < Tired && HasSpareHour(p) && ChildOf(p.Id, tick) is not { Hunger: >= ShareSize };
            var residents = PeopleAt(camp.Site).Where(Free);

            // Try this roof first. Like a landing visit, a neighbor's round trip
            // costs an extra fatigue and cannot take them across a blocked edge.
            Person? Second(int first)
            {
                bool Willing(Person p) => p.Id != first && Recall(p, first)?.Refused != true;
                if (residents.FirstOrDefault(Willing) is { } local) return local;
                FindPeopleWithinStep(camp.Site, nearby);
                return nearby.Select(id => people[id]).FirstOrDefault(p => p.At != camp.Site && Free(p) &&
                    Willing(p) && p.AllowsBridgeStep(p.At, camp.Site) && LocalWorkCamp(p) >= 0);
            }

            if (camp.Hall is not { } hall)
            {
                if (residents.FirstOrDefault(p => p.Lesson != null) is not { } builder ||
                    Second(builder.Id) is not { } helper || TakeTownPole(builder, i) is not { } pole) continue;
                camps[i] = camps[i] with { Hall = new(builder.Id, tick, helper.Id, pole) };
                string timber = pole.StoredAt == tick ? "I cut the post from a fallen bough here." :
                    camps[i].Woodpile == null ? $"We used the last repair pole. {Origin(pole)}" :
                    $"We used a spare pole. {Origin(pole)}";
                people[builder.Id] = PoleWork(builder, Act.BuiltTownHall,
                    $"At the meeting place opened at hour {square.OpenedAt}, {helper.Name} and I spent an hour each " +
                    $"fitting a post under the roof to mark decisions about shared work. {timber}", camp.Site, pole);
                people[helper.Id] = SetGoal(helper with { Fatigue = helper.Fatigue + Effort(helper) }, Act.BuiltTownHall,
                    $"I spent an hour holding the town hall post for {builder.Name} at {BoatPoint(camp.Site)}.",
                    campSite: camp.Site);
                continue;
            }

            // The post holds one proposal until a different resident signs it.
            var voter = hall.RoadBackerId is int proposer ? Second(proposer) : residents.FirstOrDefault();
            if (voter == null) continue;
            var road = camp.MainRoad!;
            campWork.Add(i, camp.Shelter!);
            string reason = $"I counted {road.Trips} trips on the path at {BoatPoint(camp.Site)}, " +
                $"the last at hour {road.LastTripAt}. ";
            if (hall.RoadBackerId is int backer)
            {
                hall = hall with { RoadApproverId = voter.Id, RoadApprovedAt = tick };
                people[voter.Id] = SetGoal(voter with { Fatigue = voter.Fatigue + Effort(voter) },
                    Act.ApprovedMainRoad, reason + $"I spent an hour adding my mark beside {people[backer].Name}'s " +
                    $"from hour {hall.RoadBackedAt}. Two in favor. We can build the main road.", campSite: camp.Site);
            }
            else
            {
                hall = hall with { RoadBackerId = voter.Id, RoadBackedAt = tick };
                people[voter.Id] = SetGoal(voter, Act.BackedMainRoad, reason +
                    $"I spent an hour marking a proposal at the hall built at hour {hall.BuiltAt}. " +
                    "The main road must wait for a second mark.", campSite: camp.Site);
            }
            camps[i] = camp with { Hall = hall };
        }
    }
}
