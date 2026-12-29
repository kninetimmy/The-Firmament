using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Firmament.Core;

namespace Firmament.Host;

internal sealed record MapRows<T>(T[] Added, Dictionary<int, T> Edits);
internal sealed record MapMove(int Id, int Hunger, int Thirst, int Fatigue,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Cell? At,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Goal? Goal);
internal sealed record MapUpdate(string Revision, string? From, Snapshot World, Person Detail,
    MapRows<Person> People, List<MapMove> Moves, MapRows<Patch> Patches, MapRows<Camp>? Camps,
    MapRows<ShelterPlot>? Shelters, MapRows<Felling>? Fellings, MapRows<Cell[]> RememberedSites);

// Only live views use deltas. A late tab or a replacement host starts with complete tables.
internal sealed class MapFeed
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { MapJson.SummarizeTrail, SeparateTables } }
    };

    private static void SeparateTables(JsonTypeInfo info)
    {
        if (info.Type != typeof(Snapshot)) return;
        // ShouldSerialize runs after the getter has copied the entire camp directory.
        foreach (var property in info.Properties)
            if (property.Name is "people" or "patches" or "camps" or "shelters" or "fellings" or "excavations")
                property.Get = null;
    }

    // Do not keep a second copy of the population's walking trails and memories.
    private sealed record Tables(string Revision, int Tick, Person[] People, Patch[] Patches,
        Camp[]? Camps, ShelterPlot[]? Shelters, Felling[]? Fellings, Cell[][] RememberedSites);

    private readonly Lock gate = new();
    private Tables? latest;
    private Tables? previous;
    // Pin one existing table per recent tab. A fast desktop can publish many
    // revisions while another tab is still downloading its last response.
    private const int ViewerLimit = 4;
    private readonly List<(Guid Viewer, Tables Last)> viewers = [];

    internal MapUpdate Read(Snapshot view, string revision, string? from, int? person, Guid? viewer = null)
    {
        Tables? prior;
        Tables current;
        lock (gate)
        {
            prior = latest?.Revision == from ? latest : previous?.Revision == from ? previous : null;
            if (prior?.Tick > view.Tick) prior = null;
            current = latest?.Revision == revision ? latest : new(revision, view.Tick,
                Array.ConvertAll(view.People, Marker), view.Patches, view.CampRows, view.ShelterRows, view.Fellings,
                Array.ConvertAll(view.People, p => p.Sites == null ? [] : Array.ConvertAll(p.Sites, s => s.Site)));
            if (latest != current && (latest == null || view.Tick >= latest.Tick))
                (previous, latest) = (latest, current);

            if (viewer is Guid tab)
            {
                int index = viewers.FindIndex(entry => entry.Viewer == tab);
                var last = index < 0 ? null : viewers[index].Last;
                // Requests can reach this lock out of order after leaving the clock lock.
                if (last == null || last.Tick <= view.Tick)
                {
                    if (last?.Revision == from) prior = last;
                    if (index >= 0) viewers.RemoveAt(index);
                    else if (viewers.Count == ViewerLimit) viewers.RemoveAt(0);
                    viewers.Add((tab, current));
                }
            }
        }

        int id = person is >= 0 && person < view.People.Length ? person.Value : view.NewAges?.LastOrDefault()?.FirstId ?? 0;
        var news = view.Events.Where((e, i) => e.PersonId == id || i == view.Events.Count - 1).ToArray();
        var moves = new List<MapMove>();
        bool ChangedOnlyInMotion(Person before, Person after)
        {
            if (before == after) return true;
            if (!Same(before.Encounters, after.Encounters) ||
                before with
                {
                    Encounters = after.Encounters,
                    At = after.At,
                    Hunger = after.Hunger,
                    Thirst = after.Thirst,
                    Fatigue = after.Fatigue,
                    Goal = after.Goal
                } != after) return false;
            if (before.At != after.At || before.Hunger != after.Hunger || before.Thirst != after.Thirst ||
                before.Fatigue != after.Fatigue || before.Goal != after.Goal)
                moves.Add(new(after.Id, after.Hunger, after.Thirst, after.Fatigue,
                    before.At == after.At ? null : after.At, before.Goal == after.Goal ? null : after.Goal));
            return true;
        }

        // Walks that have not left a shared track belong only to the simulation.
        var paths = view.Footpaths?.Where(p => p.SharedAt != null).ToArray();
        return new(revision, prior?.Revision, view with { Events = news, Footpaths = paths }, view.People[id],
            Diff(current.People, prior?.People, ChangedOnlyInMotion)!, moves,
            Diff(current.Patches, prior?.Patches, (a, b) => a == b)!,
            DetachedChanges(current.Camps, prior?.Camps, SameCamp, c => c.Copy()),
            DetachedChanges(current.Shelters, prior?.Shelters, SameBed, plot => plot.Copy()),
            Diff(current.Fellings, prior?.Fellings, (a, b) => a == b),
            Diff(current.RememberedSites, prior?.RememberedSites, Same)!);
    }

    private static Person Marker(Person p) => p with
    {
        Memory = [],
        // The camp directory only needs locations. The selected account has the dated sightings.
        Sites = null,
        Trail = null,
        KnownWells = default,
        Streets = default,
        KnownBridges = default,
        MainRoadFrom = null,
        Road = null,
        Trip = null,
        Directions = null,
        Trek = null,
        Boat = p.Voyage == null ? null : p.Boat,
        Expedition = null,
        TimberFrom = null,
        Pressure = null,
        LocalWeather = default,
        Goal = p.Goal with { Reason = "" }
    };

    private static bool Same<T>(T[]? a, T[]? b) =>
        a == b || a != null && b != null && a.AsSpan().SequenceEqual(b);

    private static bool SameBed(ShelterPlot? a, ShelterPlot? b) =>
        a == b || a != null && b != null && Same(a.Parts, b.Parts) && Same(a.Forks, b.Forks) &&
        a with { Parts = b.Parts, Forks = b.Forks } == b;

    private static bool SameCamp(Camp a, Camp b) =>
        a == b || SameBed(a.Shelter, b.Shelter) && Same(a.Reserve, b.Reserve) && Same(a.Woodpile, b.Woodpile) &&
        a with { Shelter = b.Shelter, Reserve = b.Reserve, Woodpile = b.Woodpile } == b;

    private static MapRows<T>? DetachedChanges<T>(T[]? rows, T[]? prior, Func<T, T, bool> same, Converter<T, T> copy)
    {
        var changes = Diff(rows, prior, same);
        return changes == null ? null : new(Array.ConvertAll(changes.Added, copy),
            changes.Edits.ToDictionary(pair => pair.Key, pair => copy(pair.Value)));
    }

    private static MapRows<T>? Diff<T>(T[]? rows, T[]? prior, Func<T, T, bool> same)
    {
        if (rows == null) return null;
        if (prior == null) return new(rows, []);
        Dictionary<int, T> edits = [];
        if (rows != prior)
            for (int i = 0; i < prior.Length; i++)
                if (!same(prior[i], rows[i])) edits.Add(i, rows[i]);
        return new(rows[prior.Length..], edits);
    }
}
