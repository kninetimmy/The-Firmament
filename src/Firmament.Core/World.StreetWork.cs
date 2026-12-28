namespace Firmament.Core;

public sealed partial class World
{
    private void ArrangeStreetWork(Person?[] partners)
    {
        if (tick % 6 != 0 || footpaths.Count == 0) return;

        bool Free(Person p) => p.Goal.Since != tick && partners[p.Id] == null && Adult(p, tick) &&
            p.Illness == null && p.TimberFrom == null && p.Ember == null && p.Provision == null &&
            !(p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate) && p.Fatigue + 3 < Tired &&
            HasSpareHour(p) && ChildOf(p.Id, tick) is not { Hunger: >= ShareSize };

        // From the roof residents see the branches at the next junction. They
        // can extend one of them, not follow a trail out of sight into the hills.
        Span<Cell> adjacent = stackalloc Cell[4], beyond = stackalloc Cell[4];
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (streets.GetValueOrDefault(camp.Site).Roads == 0 || !GranaryWorkSpace(i) ||
                RoofDue(camp.Shelter!) || biosphere!.WeatherAt(camp.Site) != WeatherKind.Clear) continue;
            var residents = PeopleAt(camp.Site);
            var builder = residents.FirstOrDefault(p => p.Base?.Site == camp.Site && Free(p));
            if (builder == null) continue;

            (Footpath Path, Cell Junction, Cell End, Person Helper)? best = null;
            Valley.FillNeighbors(camp.Site, Wraps, adjacent);
            foreach (var junction in adjacent)
            {
                var sight = streets.GetValueOrDefault(junction);
                if (sight.Paths == 0 || !builder.AllowsBridgeStep(camp.Site, junction) ||
                    Passage.Between(streets, builder, camp.Site, junction) is not { Road: true, Wall: false } ||
                    !StreetWorkGround(junction)) continue;

                Valley.FillNeighbors(junction, Wraps, beyond);
                foreach (var end in beyond)
                {
                    if ((sight.Paths & StreetSight.Side(junction, end)) == 0 ||
                        !footpaths.TryGetValue(Footpath.Key(junction, end), out var path) ||
                        path.PavedAt != null || path.SharedAt is not int shared || shared >= tick ||
                        path.Trips < 6 || tick - path.LastWalkAt >= 24 || path.Trips <= best?.Path.Trips ||
                        !StreetWorkGround(end) || OnHallApproach(end) || LaneBetween(junction, end) != null ||
                        !builder.AllowsBridgeStep(junction, end) || !ClearApproach(builder, end, junction, camp.Site))
                        continue;

                    var helper = residents.Concat(PeopleAt(junction)).FirstOrDefault(p =>
                        p.Id != builder.Id && Free(p) && Recall(p, builder.Id)?.Refused != true &&
                        p.AllowsBridgeStep(camp.Site, junction) && p.AllowsBridgeStep(junction, end));
                    if (helper != null) best = (path, junction, end, helper);
                }
            }
            if (best is not { } job) continue;

            var worn = job.Path;
            campWork.Add(i, camp.Shelter!);
            footpaths[(worn.From, worn.To)] = worn with { PavedAt = tick, BuilderId = builder.Id, HelperId = job.Helper.Id };
            string reason = $"Beyond the paving at {BoatPoint(job.Junction)}, the path to {BoatPoint(job.End)} " +
                $"has been shared since hour {worn.SharedAt}. We saw the wear from {worn.Trips} walks, " +
                $"the last at hour {worn.LastWalkAt}. ";
            people[builder.Id] = SetGoal(builder with { Fatigue = builder.Fatigue + 2 }, Act.ExtendedStreet,
                reason + $"I spent an hour and two extra fatigue extending the street with {job.Helper.Name}.",
                campSite: camp.Site);
            people[job.Helper.Id] = SetGoal(job.Helper with { Fatigue = job.Helper.Fatigue + 2 }, Act.HelpedStreet,
                reason + $"I spent an hour and two extra fatigue fitting stones with {builder.Name}.",
                campSite: camp.Site);
        }
    }

    private bool StreetWorkGround(Cell site)
    {
        int index = CampIndex(site);
        return (index < 0 || !campWork.ContainsKey(index) && camps[index].Field == null) &&
            !IsFarmland(site) && biosphere!.WeatherAt(site) == WeatherKind.Clear;
    }
}
