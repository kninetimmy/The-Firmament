using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record RoadBridge(Cell Deck, Cell Landing, int BuiltAt)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BracedAt { get; init; }
}

public sealed record Roadworks(int GradedAt, RoadBridge? Bridge = null, int? StationAt = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WagonwayAt { get; init; }
}

public sealed record BridgePath(Cell Bank, Cell Deck, Cell Landing);

public partial record Person
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<BridgePath> KnownBridges { get; init; }

    // The deck constrains edges, never adds the far bank to a walker's trail.
    internal bool AllowsBridgeStep(Cell from, Cell to)
    {
        if (KnownBridges.IsDefaultOrEmpty) return true;
        foreach (var span in KnownBridges)
        {
            if (from == span.Deck && to != span.Bank && to != span.Landing) return false;
            if (to == span.Deck && from != span.Bank && from != span.Landing) return false;
        }
        return true;
    }
}

public partial record Camp
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Roadworks? Roadworks { get; init; }
}

public sealed partial class World
{
    // Earlier worlds can have a childhood plot off the side of a bridge.
    // Learning the span can disconnect that plot from the walker's trail.
    private Person RestAwayFromHome(Person person, Cell bed) => SetGoal(RestOnRoad(person), Act.RestedOnTrail,
        $"I don't know a way home to {BoatPoint(bed)}. I'll rest here at {BoatPoint(person.At)}.");

    private bool ImproveRoute(Person p, int index, Camp camp, FreightYard yard)
    {
        var road = camp.Roadworks;
        Act work;
        string reason;
        if (road == null)
        {
            campWork.Add(index, camp.Shelter!);
            road = new(tick);
            work = Act.ImprovedRoad;
            reason = $"After {yard.Trips} loads came through {BoatPoint(p.At)}, I filled the ruts with stone " +
                "and leveled the approach. It takes less effort to move a load here.";
        }
        else if (rules.HasStreets && ImproveStreet(p, index, camp, road)) return true;
        else if (road.Bridge == null && HasSpare(index) && ShortSpan(camp.Site) is { } bridge)
        {
            var pole = RemoveSpare(index);
            road = road with { Bridge = bridge };
            work = Act.BuiltBridge;
            reason = $"Split a spare pole to carry the road from hour {road.GradedAt} over the channel " +
                $"at {BoatPoint(bridge.Deck)} to {BoatPoint(bridge.Landing)}. {Origin(pole)}";
        }
        else if (road.StationAt == null && FreightTimber(index) is { } wood)
        {
            road = road with { StationAt = tick };
            work = Act.BuiltWaystation;
            reason = $"Built a raised sleeping platform beside the road leveled at hour {road.GradedAt}. " +
                $"Travelers can rest here while the roof holds. {wood}";
        }
        else return false;
        camps[index] = camps[index] with { Roadworks = road };
        people[p.Id] = SetGoal(p with { Fatigue = p.Fatigue + 2 }, work, reason, campSite: camp.Site);
        return true;
    }

    // The graded approach and the platform need a working settlement. A fixed
    // deck, like the ground in a remembered trail, stays passable in either direction.
    private bool ImprovedRoad(Cell site) => rules.HasRoadworks && campIndexes.TryGetValue(site, out int index) &&
        camps[index].Roadworks is { } road && road.GradedAt < tick && !camps[index].IsRuin(tick);

    private Person? RestAtWaystation(Person p)
    {
        if (!ImprovedRoad(p.At) || RequiredCamp(p.At) is not { Roadworks.StationAt: int built, Shelter.Covered: true } ||
            built >= tick) return null;
        int fatigue = Math.Max(0, p.Fatigue - 19);
        return SetGoal(p with { Fatigue = fatigue }, Act.UsedWaystation,
            $"Stopped at the platform built at hour {built} at {BoatPoint(p.At)}. " +
            $"Rested under cover instead of on the trail. Fatigue fell from {p.Fatigue} to {fatigue}.", campSite: p.At);
    }

    // A single timber span can cross a narrow stream or the inside bend of
    // a wider river. It cannot extend from one water cell to the next.
    private RoadBridge? ShortSpan(Cell bank)
    {
        if (Frontier.Water(frontier!.Terrain(bank))) return null;
        foreach (var deck in frontier!.Neighbors(bank))
        {
            if (!Frontier.Fresh(frontier.Terrain(deck)) || BridgeAt(deck) != null) continue;
            foreach (var landing in frontier.Neighbors(deck))
                if (landing != bank && !Frontier.Water(frontier.Terrain(landing)))
                    return new(deck, landing, tick);
        }
        return null;
    }

    private (Cell Bank, RoadBridge Span)? BridgeAt(Cell deck)
    {
        Span<Cell> around = stackalloc Cell[4];
        Valley.FillNeighbors(deck, Wraps, around);
        foreach (var site in around)
            if (campIndexes.TryGetValue(site, out int index) &&
                camps[index].Roadworks?.Bridge is { } span && span.Deck == deck)
                return (site, span);
        return null;
    }

    private Cell? BridgeExit(Cell from, Cell deck)
    {
        if (!rules.HasRoadworks || BridgeAt(deck) is not { } bridge || bridge.Span.BuiltAt >= tick) return null;
        if (from == bridge.Bank) return bridge.Span.Landing;
        return from == bridge.Span.Landing ? bridge.Bank : null;
    }

    private Person RememberBridge(Person walker)
    {
        if (BridgeAt(walker.At) is not { } bridge) return walker;
        var path = new BridgePath(bridge.Bank, walker.At, bridge.Span.Landing);
        var known = walker.KnownBridges;
        if (!known.IsDefault && known.Contains(path)) return walker;
        return walker with { KnownBridges = known.IsDefault ? [path] : known.Add(path) };
    }

    private Person LeaveBridge(Person p, Trek trek, Caravan trip, Cell landing)
    {
        var bridge = BridgeAt(p.At) ?? throw new InvalidOperationException($"Missing bridge under {p.Name} at hour {tick}.");
        if (trip.Trade is { } trade)
        {
            int next = trade.Index + (trade.Returning ? 1 : -1);
            if ((uint)next >= (uint)p.Road!.Course.Count || p.Road.Course[next] != landing)
                return AbandonBridgeRoute(p);
            trip = trip with { Trade = trade with { Index = next } };
        }
        else trip = ExtendRoad(p, trip, landing);
        string support = "";
        if (rules.HasBridgeBracing && bridge.Span.BracedAt is int braced && braced < tick &&
            p.Fatigue > 0 && (!trip.Stores.IsEmpty || p.TimberFrom != null))
        {
            p = p with { Fatigue = p.Fatigue - 1 };
            support = $" The braces fitted at hour {braced} steadied my load. Saved one fatigue.";
        }
        return SetGoal(p with { At = landing, Trek = trek with { Previous = null, Caravan = trip } }, Act.CrossedBridge,
            $"Crossed the bridge from hour {bridge.Span.BuiltAt} over {BoatPoint(p.At)}. " +
            $"Reached the bank at {BoatPoint(landing)}.{support}", campSite: bridge.Bank);
    }

    private Person AbandonBridgeRoute(Person p) => SetGoal(p with { Trek = null }, Act.AbandonedRoad,
        $"The mapped road at {BoatPoint(p.At)} doesn't match the bridge landings. I'll turn back.");

    private Person? TradeBridgeStep(Person p, Trek trek, Caravan trip)
    {
        var trade = trip.Trade!;
        var road = p.Road!;
        int end = trade.Returning ? road.Course.Count - 1 : road.Stop?.Index ?? 0;
        if (trade.Index == end) return null;
        int direction = trade.Returning ? 1 : -1;
        int index = trade.Index + direction;
        if ((uint)index >= (uint)road.Course.Count) return AbandonBridgeRoute(p);
        var deck = road.Course[index];
        if (!p.AllowsBridgeStep(p.At, deck)) return AbandonBridgeRoute(p);
        if (!Frontier.Water(frontier!.Terrain(deck))) return null;
        int exit = index + direction;
        if (index == end || (uint)exit >= (uint)road.Course.Count ||
            BridgeExit(p.At, deck) != road.Course[exit]) return AbandonBridgeRoute(p);
        var load = trip with { Trade = trade with { Index = index } };
        return SetGoal(p with { At = deck, Trek = trek with { Previous = p.At, Caravan = load } }, Act.SetOutToTrade,
            $"Following the mapped road onto the bridge at {BoatPoint(deck)}.");
    }
}
