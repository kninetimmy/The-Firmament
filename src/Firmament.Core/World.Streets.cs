using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record Street(Cell Approach, int Trips, int LastTripAt, int? PavedAt = null,
    int? RunoffAt = null, int? SiltAt = null, int? DrainedAt = null, int? ClearedAt = null,
    int? DetourAt = null, int? GateAt = null);

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Street? Street { get; init; }
}

public sealed partial class World
{
    internal static void ValidateStreet(Camp camp, RuleSet level, int hour)
    {
        if (camp.Street is not { } lane) return;
        InvalidDataException Error() => new($"Invalid street at {BoatPoint(camp.Site)} at hour {hour}.");
        if (!level.HasStreets || camp.Founded < 0 || !Frontier.Contains(camp.Site, level.Wraps) ||
            !Frontier.Contains(lane.Approach, level.Wraps) || lane.Approach.Distance(camp.Site, level.Wraps) != 1 ||
            camp.Freight is not { Trips: > 0 } yard || lane.Trips < 1 ||
            lane.LastTripAt < camp.Founded || lane.LastTripAt > hour)
            throw Error();
        if (lane.PavedAt is not int paved)
        {
            if (lane != new Street(lane.Approach, lane.Trips, lane.LastTripAt)) throw Error();
            return;
        }

        bool Later(int? date, int? earlier) => date == null || date > earlier && date <= hour;
        int? service = lane.ClearedAt ?? lane.DrainedAt;
        if (yard.Trips < 3 || camp.Roadworks is not { } road || road.GradedAt < camp.Founded || !Later(paved, road.GradedAt) ||
            lane.Trips < 2 || !Later(lane.DrainedAt, paved) || !Later(lane.ClearedAt, lane.DrainedAt) ||
            !Later(lane.SiltAt, service) || !Later(lane.RunoffAt, service == null ? paved : lane.SiltAt) ||
            lane.SiltAt % 24 > 0 || lane.RunoffAt % 24 > 0 ||
            !Later(lane.DetourAt, paved) || lane.DetourAt > lane.LastTripAt ||
            !Later(lane.GateAt, paved) || lane.GateAt != null && lane.DetourAt == null)
            throw Error();
    }

    // Count trips, not portions. Until someone lays stone, a different path
    // breaks the run. Once paved, only traffic on that edge uses the lane.
    private Camp StreetDelivery(Person p, Camp camp, Patch tree)
    {
        if (tree.Site.Distance(camp.Site, Wraps) != 1) return camp;
        var lane = camp.Street;
        if (lane == null || lane.Approach != tree.Site)
            return lane?.PavedAt != null ? camp : camp with { Street = new(tree.Site, 1, tick) };

        lane = lane with { Trips = lane.Trips + 1, LastTripAt = tick };
        if (lane.PavedAt is int paved && paved < tick && ImprovedRoad(camp.Site))
        {
            var wall = BlockingWall(camp.Site, lane);
            bool cart = p.Goal.Code == Act.HauledFreight;
            if (wall == null && lane.RunoffAt == null)
            {
                people[p.Id] = p with { Fatigue = p.Fatigue - 1 };
                string route = lane.GateAt is int gate ? $" through the gate from hour {gate}" : "";
                Record(p, Act.UsedLane, $"Brought the {(cart ? "cart" : "load")} from {tree.Name}{route} " +
                    $"along the lane paved at hour {paved}. Saved one fatigue.", tree.Id, camp.Site);
            }
            else if (cart)
            {
                string obstacle = wall != null ? $"the wall raised at hour {wall.Tick}" :
                    $"mud left by runoff at hour {lane.RunoffAt}";
                people[p.Id] = p with { Fatigue = p.Fatigue + 1 };
                Record(p, Act.CartDetour, $"Coming from {tree.Name}, I pulled around {obstacle} " +
                    $"on the lane paved at hour {paved}. The detour cost one extra fatigue.", tree.Id, camp.Site);
                lane = lane with { DetourAt = tick };
            }
        }
        return camp with { Street = lane };
    }

    private HomePiece? BlockingWall(Cell site, Street lane)
    {
        if (lane.GateAt != null) return null;
        Span<Cell> around = stackalloc Cell[4];
        Valley.FillNeighbors(site, Wraps, around);
        var side = NextCorner(around.IndexOf(lane.Approach));
        return WallAt(site, side) ?? WallAt(lane.Approach, Opposite(side));

        HomePiece? WallAt(Cell plot, Corner edge)
        {
            int id = LastHomeAt(plot);
            return id >= 0 && shelters![id].Plan?.Wall is { } wall && wall.From == edge ? wall : null;
        }
    }

    // A working ditch takes one wet day's sediment. The next downpour
    // overtops it, leaving mud until somebody spends an hour to clear it.
    private void StreetRunoff()
    {
        for (int i = 0; i < camps.Count; i++)
        {
            var camp = camps[i];
            if (camp.Street is not { PavedAt: not null, RunoffAt: null } lane || camp.IsRuin(tick) ||
                biosphere!.WeatherAt(camp.Site) is not (WeatherKind.Storm or WeatherKind.Hurricane)) continue;
            lane = lane.DrainedAt != null && lane.SiltAt == null
                ? lane with { SiltAt = tick } : lane with { RunoffAt = tick };
            camps[i] = camp with { Street = lane };
        }
    }

    private bool ImproveStreet(Person p, int index, Camp camp, Roadworks road)
    {
        if (camp.Street is not { Trips: >= 2 } lane || road.GradedAt >= tick ||
            biosphere!.WeatherAt(camp.Site) is WeatherKind.Storm or WeatherKind.Hurricane) return false;

        Act work;
        string reason;
        if (lane.PavedAt == null)
        {
            work = Act.PavedLane;
            string destination = camp.Well != null ? "the well" : camp.Commons != null ? "the meeting place" : "our shelf";
            reason = $"{lane.Trips} deliveries came from {BoatPoint(lane.Approach)}, the last at hour {lane.LastTripAt}. " +
                $"I spent an hour fitting stones along the approach graded at hour {road.GradedAt}. " +
                $"Loads can reach {destination} with less effort.";
            lane = lane with { PavedAt = tick };
            campWork.Add(index, camp.Shelter!);
        }
        else if (lane.RunoffAt is int wet)
        {
            bool dig = lane.DrainedAt == null;
            work = dig ? Act.DugDrain : Act.ClearedDrain;
            string job = dig ? "digging a ditch beside the stones" :
                $"clearing the silt from hour {lane.SiltAt} out of the drain dug at hour {lane.DrainedAt}";
            reason = $"Runoff at hour {wet} left mud on the lane from {BoatPoint(lane.Approach)}. " +
                $"I spent an hour {job} so loads can come straight through.";
            lane = dig ? lane with { DrainedAt = tick, RunoffAt = null }
                : lane with { ClearedAt = tick, SiltAt = null, RunoffAt = null };
            campWork.Add(index, camp.Shelter!);
        }
        else if (lane.DetourAt is int detour && BlockingWall(camp.Site, lane) is { } wall &&
            detour >= wall.Tick && FreightTimber(index) is { } wood)
        {
            work = Act.OpenedGate;
            reason = $"A cart from {BoatPoint(lane.Approach)} went around the wall from hour {wall.Tick} at hour {detour}. " +
                $"I spent an hour framing a gate beside it. The wall stays up. {wood}";
            lane = lane with { GateAt = tick };
        }
        else return false;
        camps[index] = camps[index] with { Street = lane };
        people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 2 }, work, reason, campSite: camp.Site);
        return true;
    }
}
