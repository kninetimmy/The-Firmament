using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record MainRoad(ImmutableList<Cell> Course, int Trips, int LastTripAt,
    int? OpenedAt = null, int? BuilderId = null)
{
    // A busy crossing no longer erases wear on every other approach.
    // Keep the first track until it goes a day without another visit.
    internal static MainRoad? Visit(MainRoad? old, Cell start, Cell via, Cell end, int tick, bool keepTrack)
    {
        if (old != null && (!keepTrack || tick - old.LastTripAt < 24))
        {
            if (old.Course[0] == start && old.Course[1] == via)
                return old with { Trips = old.Trips + 1, LastTripAt = tick };
            if (keepTrack) return null;
        }
        return new([start, via, end], 1, tick);
    }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MainRoad? MainRoad { get; init; }
}

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cell? MainRoadFrom { get; init; }
}

public sealed partial class World
{
    private static void ValidateMainRoads(Snapshot state)
    {
        var level = state.Level;
        Frontier? land = null;
        bool Dry(Cell site) => state.Seed >= 0 && Frontier.Contains(site, level.Wraps) &&
            !Frontier.Water((land ??= new(state.Seed, level.Wraps, level.HasWaterways)).Terrain(site));

        foreach (var p in state.People)
            if (p.MainRoadFrom is { } from && (!level.HasTownCenters || state.Tick < 1 ||
                !Dry(from) || !Dry(p.At) || from.Distance(p.At, level.Wraps) != 1 || !p.AllowsBridgeStep(from, p.At)))
                throw new InvalidDataException($"Invalid road approach for {p.Name} at hour {state.Tick}.");

        foreach (var camp in state.CampRows ?? [])
        {
            if (camp?.MainRoad is not { } road) continue;
            InvalidDataException Error() => new($"Invalid main road at {BoatPoint(camp.Site)} at hour {state.Tick}.");
            if (!level.HasTownCenters || camp.Founded < 0 || camp.IsRuin(state.Tick) || camp.Shelter == null ||
                camp.Commons is not { } square || square.OpenedAt < camp.Founded ||
                road.LastTripAt < 2 || road.LastTripAt <= square.OpenedAt || road.LastTripAt > state.Tick ||
                road.Trips is < 1 or > 3 || road.Course is not [var start, var via, var end] ||
                end != camp.Site || start == end || !Dry(start) || !Dry(via) || !Dry(end) ||
                start.Distance(via, level.Wraps) != 1 || via.Distance(end, level.Wraps) != 1) throw Error();
            if (road.OpenedAt is not int opened)
            {
                if (road.BuilderId != null) throw Error();
                continue;
            }
            if (road.Trips < 3 || camp.Hall?.RoadApprovedAt is not int vote || vote >= opened ||
                opened > state.Tick || opened > camp.LastUsed ||
                road.BuilderId is not int id || (uint)id >= state.People.Length ||
                state.People[id] is not { } builder || !Adult(builder, opened) ||
                builder.Dead && builder.Goal.Since <= opened) throw Error();
        }
    }

    // Keep just the first of two consecutive steps. A ride, voyage, pause or
    // bridge deck cannot supply a missing piece of a walk on dry ground.
    private Person TraceMainRoad(Person previous, Person next)
    {
        if (previous.At == next.At || camps.Count == 0 && !rules.HasSettlementStreets ||
            previous.At.Distance(next.At, Wraps) != 1 ||
            previous.Voyage != null || next.Voyage != null || previous.Crossing != null || next.Crossing != null ||
            Frontier.Water(frontier!.Terrain(previous.At)) || Frontier.Water(frontier.Terrain(next.At)) ||
            !previous.AllowsBridgeStep(previous.At, next.At))
            return next.MainRoadFrom == null ? next : next with { MainRoadFrom = null };

        if (previous.MainRoadFrom is { } from && from != next.At) WearPath(next, from, previous.At);
        var used = RoadAtStep(next.At, previous.At, out bool approaching) ?? RoadAtStep(previous.At, next.At, out _);
        Cell? origin = approaching && !Dependent(next, tick) ? previous.At : null;
        if (rules.HasSettlementStreets && used == null && !Dependent(next, tick)) next = WalkStreet(previous, next);
        if (used == null || next.Fatigue == 0 || Dependent(next, tick) ||
            rules.HasStreetAccess && Passage.Between(streets, previous, previous.At, next.At).Wall)
            return next.MainRoadFrom == origin ? next : next with { MainRoadFrom = origin };

        Record(next, Act.UsedMainRoad,
            $"Walked from {BoatPoint(previous.At)} to {BoatPoint(next.At)} on the main road opened at hour " +
            $"{used.MainRoad!.OpenedAt}. Saved one fatigue.", null, used.Site);
        return next with { MainRoadFrom = origin, Fatigue = next.Fatigue - 1 };
    }

    // Every edge touches the middle cell, one step from its commons. Check
    // both orientations, but overlapping roads can save only one hour's effort.
    private Camp? RoadAtStep(Cell middle, Cell other, out bool approaching)
    {
        approaching = false;
        Camp? used = null;
        Span<Cell> adjacent = stackalloc Cell[4];
        Valley.FillNeighbors(middle, Wraps, adjacent);
        foreach (var site in adjacent)
        {
            if (FindCamp(site) is not { Commons: not null } camp || camp.IsRuin(tick)) continue;
            if (camp.MainRoad is { OpenedAt: int opened } road && opened < tick &&
                road.Course[1] == middle && (road.Course[0] == other || site == other))
                used ??= camp;
            if (site != other && camp.Shelter?.Covered == true && camp.MainRoad is not { Trips: >= 3 })
                approaching = true;
        }
        return used;
    }

    private bool OnMainRoad(Cell plot)
    {
        if (rules.HasSettlementStreets)
        {
            if (streets.GetValueOrDefault(plot).Roads != 0) return true;
            // A crew may just have finished here. The morning survey remains
            // unchanged for walkers, but a farmer cannot sow over fresh paving.
            Span<Cell> neighbors = stackalloc Cell[4];
            Valley.FillNeighbors(plot, Wraps, neighbors);
            foreach (var next in neighbors)
                if (footpaths.GetValueOrDefault(Footpath.Key(plot, next))?.PavedAt == tick) return true;
        }
        return OnHallApproach(plot);
    }

    // The two steps beside a nominated meeting place need to stay clear
    // while residents consider the work. The hall itself is already a camp.
    private bool OnHallApproach(Cell plot)
    {
        Span<Cell> adjacent = stackalloc Cell[4], beyond = stackalloc Cell[4];
        Valley.FillNeighbors(plot, Wraps, adjacent);
        foreach (var step in adjacent)
        {
            if (FindCamp(step)?.MainRoad is { Trips: >= 3 } near && near.Course[1] == plot) return true;
            Valley.FillNeighbors(step, Wraps, beyond);
            foreach (var site in beyond)
                if (site != plot && FindCamp(site)?.MainRoad is { Trips: >= 3 } far && far.Course[0] == plot)
                    return true;
        }
        return false;
    }

    private bool ClearApproach(Person walker, Cell start, Cell via, Cell end) =>
        streets.GetValueOrDefault(start).Ground < Footing.Frame &&
        streets.GetValueOrDefault(via).Ground < Footing.Frame &&
        !Passage.Between(streets, walker, start, via).Wall &&
        !Passage.Between(streets, walker, via, end).Wall;

    // Once three visits nominate a course, the hall and builder see the same path.
    private void WearPath(Person walker, Cell start, Cell via)
    {
        int index = CampIndex(walker.At);
        if (index < 0) return;
        var camp = camps[index];
        if (camp.Commons is not { } square || square.OpenedAt >= tick || camp.Shelter?.Covered != true ||
            camp.IsRuin(tick) || camp.MainRoad is { Trips: >= 3 } || IsFarmland(start) || IsFarmland(via)) return;

        if (rules.HasStreetAccess && !ClearApproach(walker, start, via, walker.At)) return;

        var road = MainRoad.Visit(camp.MainRoad, start, via, camp.Site, tick, rules.HasStreetAccess);
        if (road == null) return;
        camps[index] = camp with { MainRoad = road };
        Record(walker, Act.WorePath,
            $"{walker.Goal.Action}. I reached the meeting place at {BoatPoint(camp.Site)} from {BoatPoint(start)} " +
            $"through {BoatPoint(via)}. Visit {road.Trips} along this path.", null, camp.Site);
    }

    private void ArrangeMainRoads(Person?[] partners)
    {
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.MainRoad is not { Trips: >= 3, OpenedAt: null } road ||
                camp.Hall?.RoadApprovedAt is not int vote || vote >= tick || campWork.ContainsKey(i)) continue;
            foreach (var p in PeopleAt(camp.Site))
            {
                if (rules.HasStreetAccess && !ClearApproach(p, road.Course[0], road.Course[1], camp.Site)) break;
                if (partners[p.Id] != null || p.Goal.Since == tick || p.TimberFrom != null || p.Illness != null ||
                    p.Provision != null || p.Ember != null || p.Fatigue + 2 >= Tired ||
                    p.Trip?.EndedAt == tick - 1 && p.Goal.Code == Act.Ate ||
                    !HasSpareHour(p) || LocalWorkCamp(p) != i || ChildOf(p.Id, tick) is { Hunger: >= ShareSize }) continue;

                campWork.Add(i, camp.Shelter!);
                camps[i] = camp with { MainRoad = road with { OpenedAt = tick, BuilderId = p.Id } };
                people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 2 }, Act.BuiltMainRoad,
                    $"After {road.Trips} visits, the last at hour {road.LastTripAt}, the hall voted at hour {vote}. " +
                    $"I spent an hour and two extra fatigue leveling the path from {BoatPoint(road.Course[0])} " +
                    $"through {BoatPoint(road.Course[1])} to the meeting place at {BoatPoint(camp.Site)}.", campSite: camp.Site);
                break;
            }
        }
    }

    private void AgeMainRoads()
    {
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.MainRoad is not { } road || !camp.IsRuin(tick)) continue;
            if (road.BuilderId is int builder)
                Record(people[builder], Act.LostMainRoad,
                    $"The camp fell to ruin. Lost the main road opened at hour {road.OpenedAt} from " +
                    $"{BoatPoint(road.Course[0])} to {BoatPoint(camp.Site)}.", null, camp.Site);
            camps[i] = camp with { MainRoad = null };
        }
    }
}
