using System.Text.Json.Serialization;

namespace Firmament.Core;

public sealed record Footpath(Cell From, Cell To, int Trips, int LastWalkAt, int FirstWalkerId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SharedAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PavedAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? BuilderId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? HelperId = null)
{
    internal const int FadeHours = 72;

    // At two walks the first traveler may still be the only one using this route.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SecondWalker { get; init; }

    internal static (Cell From, Cell To) Key(Cell a, Cell b) =>
        a.X < b.X || a.X == b.X && a.Y < b.Y ? (a, b) : (b, a);

    internal Footpath Walk(int id, int hour)
    {
        bool shared = SecondWalker || id != FirstWalkerId;
        int trips = Trips == int.MaxValue ? Trips : Trips + 1;
        return this with
        {
            Trips = trips,
            LastWalkAt = hour,
            SecondWalker = trips == 2 && shared,
            SharedAt = SharedAt ?? (shared && trips >= 3 ? hour : null)
        };
    }
}

public partial record Snapshot
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Footpath[]? Footpaths { get; init; }
}

public sealed partial class World
{
    private readonly Dictionary<(Cell From, Cell To), Footpath> footpaths = [];

    // Removal and re-insertion need not produce the same dictionary order after a restart.
    private Footpath[]? CaptureFootpaths() => !rules.HasSettlementStreets ? null :
        [.. footpaths.Values.OrderBy(p => p.From.X).ThenBy(p => p.From.Y).ThenBy(p => p.To.X).ThenBy(p => p.To.Y)];

    private static void ValidateFootpaths(Snapshot state)
    {
        if (state.Level.HasSettlementStreets != (state.Footpaths != null))
            throw new InvalidDataException("Footpath records do not match the rules.");
        if (state.Footpaths == null) return;
        var seen = new HashSet<(Cell, Cell)>();
        Frontier? land = null;
        bool Dry(Cell site) => state.Seed >= 0 && Frontier.Contains(site, true) &&
            !Frontier.Water((land ??= new(state.Seed, true, true)).Terrain(site));
        bool Resident(int id) => (uint)id < state.People.Length && state.People[id] != null;
        foreach (var path in state.Footpaths)
        {
            if (path == null || !Dry(path.From) || !Dry(path.To) || path.From.Distance(path.To, true) != 1 ||
                Footpath.Key(path.From, path.To) != (path.From, path.To) || !seen.Add((path.From, path.To)) ||
                !Resident(path.FirstWalkerId) || path.Trips < 1 || path.LastWalkAt < 1 || path.LastWalkAt > state.Tick ||
                path.SecondWalker && path.Trips != 2 ||
                path.SharedAt is int shared && (shared < 1 || shared > path.LastWalkAt || path.Trips < 3))
                throw new InvalidDataException($"Invalid footpath at hour {state.Tick}.");
            if (path.PavedAt is int paved)
            {
                if (path.SharedAt == null || paved <= path.SharedAt || paved > state.Tick ||
                    path.BuilderId is not int builder || path.HelperId is not int helper || builder == helper ||
                    !Resident(builder) || !Resident(helper) ||
                    !Adult(state.People[builder], paved) || !Adult(state.People[helper], paved))
                    throw new InvalidDataException($"Invalid street work at {BoatPoint(path.From)}.");
            }
            else if (path.BuilderId != null || path.HelperId != null || state.Tick - path.LastWalkAt >= Footpath.FadeHours)
                throw new InvalidDataException($"Invalid trail wear at {BoatPoint(path.From)}.");
        }
    }

    private void AgeFootpaths()
    {
        foreach (var (edge, path) in footpaths)
            if (path.PavedAt == null && tick - path.LastWalkAt >= Footpath.FadeHours) footpaths.Remove(edge);
    }

    private void SurveyRoad(Cell a, Cell b)
    {
        Join(a, b, gate: false);
        if (!rules.HasSettlementStreets) return;

        // Check the few open roads for superseded wear, not every private track for a road.
        var edge = Footpath.Key(a, b);
        if (footpaths.TryGetValue(edge, out var path) && path.PavedAt == null) footpaths.Remove(edge);
    }

    private void SurveyFootpaths()
    {
        foreach (var path in footpaths.Values)
            if (path.SharedAt != null) Join(path.From, path.To, gate: false, path: path.PavedAt == null);
    }

    // Called after decisions in resident order, for a single real step on dry ground.
    // Only the next hour's survey can tell another walker about it.
    private Person WalkStreet(Person before, Person next)
    {
        var passage = Passage.Between(streets, before, before.At, next.At);
        if (passage.Wall || next.Dead) return next;
        var edge = Footpath.Key(before.At, next.At);
        if (passage.Road)
        {
            if (next.Fatigue == 0) return next;
            var paving = footpaths.GetValueOrDefault(edge)?.PavedAt ?? LaneBetween(before.At, next.At)?.PavedAt;
            if (paving == null) return next;
            Record(next, Act.UsedStreet,
                $"Walked from {BoatPoint(before.At)} to {BoatPoint(next.At)} on the street paved at hour {paving}. " +
                "Saved one fatigue.", null, next.At);
            return next with { Fatigue = next.Fatigue - 1 };
        }
        if (IsFarmland(before.At) || IsFarmland(next.At)) return next;
        if (!footpaths.TryGetValue(edge, out var old))
        {
            footpaths.Add(edge, new(edge.From, edge.To, 1, tick, next.Id));
            return next;
        }
        if (old.PavedAt != null) return next;
        var path = old.Walk(next.Id, tick);
        footpaths[edge] = path;
        if (old.SharedAt == null && path.SharedAt != null)
            Record(next, Act.WoreFootpath,
                $"{next.Goal.Action}. The ground between {BoatPoint(before.At)} and {BoatPoint(next.At)} " +
                $"now bears a path after {path.Trips} walks by at least two people.", null, next.At);
        return next;
    }
}
