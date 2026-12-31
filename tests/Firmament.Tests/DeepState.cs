using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Xunit;

namespace Firmament.Tests;

// Reads the living world's own fields, never a snapshot or a serializer. A field
// that nobody has classified stops the check instead of being skipped.
internal static class DeepState
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

    // What the next decision depends on. A keyframe must carry all of it.
    private static readonly string[] Causal = ["seed", "rules", "populationLimit", "tick", "people", "patches", "camps", "shelters", "fires",
        "fellings", "newAges", "workings", "biosphere", "footpaths"];

    // Rebuilt from the state above, from geography, or cleared within the hour.
    // The journal and the boat withdrawals are compared separately.
    private static readonly string[] Rebuilt = ["terrain", "frontier", "lightning", "events", "journalPages", "history",
        "firstWarm", "lastCut", "nextRoofSurvey", "roofWear", "indexedPatches", "patchSites", "betweenDawns", "surveyed", "lastSurvey", "recentSightings",
        "campIndexes", "origins", "occupancy", "campWork", "campsToTend", "recentCampSightings", "territoryNames",
        "childByCarer", "indexedCareHour", "childByCarerNextHour", "indexedCareNextHour", "homeSites", "indexedHomes", "peopleAt",
        "residents", "nextAtSite", "indexedLocations", "waitingForNeighborMeal", "catchesThisHour", "invitations", "streets",
        "CampSightingGroups", "DecisionWorkers", "boatMaterialsTaken", "fishTaken", "cartOrders"];

    private static readonly string[] CausalRegions = ["regions", "taken"];
    private static readonly string[] RebuiltRegions = ["land", "coast", "moves", "grid"];

    // Lists of these are packed by hand. A new field needs a place in KeyframeColumns first.
    private static readonly Dictionary<Type, string[]> Packed = new()
    {
        [typeof(Cell)] = ["X", "Y"],
        [typeof(Sighting)] = ["PatchId", "Portions", "Tick"]
    };

    private static readonly Dictionary<Type, FieldInfo[]> Layout = [];

    private static FieldInfo[] Fields(Type type)
    {
        lock (Layout)
        {
            if (Layout.TryGetValue(type, out var known)) return known;
            var fields = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(object); t = t.BaseType) fields.AddRange(t.GetFields(Own));
            return Layout[type] = [.. fields.OrderBy(f => f.Name, StringComparer.Ordinal)];
        }
    }

    private static string NameOf(FieldInfo field) =>
        field.Name.StartsWith('<') ? field.Name[1..field.Name.IndexOf('>')] : field.Name;

    // Both directions: a new field needs a decision, and a removed one leaves the list.
    internal static void RequireClassified(Type type, params string[] known)
    {
        var fields = Fields(type).Select(NameOf).ToArray();
        if (fields.Except(known).ToArray() is { Length: > 0 } added)
            throw new InvalidOperationException($"Unclassified {type.Name} state: {string.Join(", ", added)}.");
        if (known.Except(fields).ToArray() is { Length: > 0 } gone)
            throw new InvalidOperationException($"{type.Name} no longer has {string.Join(", ", gone)}.");
    }

    private static object? Value(World world, string name) =>
        Fields(typeof(World)).Single(f => NameOf(f) == name).GetValue(world);

    internal static Dictionary<string, string> Read(World world)
    {
        RequireClassified(typeof(World), [.. Causal, .. Rebuilt]);
        var result = new Dictionary<string, string>();
        foreach (var name in Causal) result[name] = Hash(w => Walk(w, Value(world, name)));
        if (((RuleSet)Value(world, "rules")!).HasBoats)
            foreach (var name in new[] { "BoatMaterials", "Fish" })
            {
                var taken = (Dictionary<Cell, int>)typeof(World).GetProperty(name, Own)!.GetValue(world)!;
                result[name] = Hash(w => Walk(w, taken.OrderBy(p => p.Key.X).ThenBy(p => p.Key.Y)));
            }
        return result;
    }

    internal static string[] Residents(World world) =>
        [.. ((Person[])Value(world, "people")!).Select(p => Hash(w => Walk(w, p)))];

    internal static World Control(int seed, RuleSet rules, int hours)
    {
        var world = new World(seed, rules: rules);
        for (int i = 0; i < hours; i++) world.Advance();
        return world;
    }

    internal static void Same(World expected, World actual)
    {
        var (a, b) = (Read(expected), Read(actual));
        foreach (var (part, digest) in a)
            if (b[part] != digest)
            {
                var (p, q) = (Residents(expected), Residents(actual));
                int first = Enumerable.Range(0, Math.Min(p.Length, q.Length)).FirstOrDefault(i => p[i] != q[i], -1);
                Assert.Fail($"{part} differs at hour {expected.ReadJournal().Tick}; first resident {first}.");
            }
        Assert.Equal(PagedJournal.LengthOf(expected.ReadJournal().Events), PagedJournal.LengthOf(actual.ReadJournal().Events));
    }

    internal static void SameAhead(World expected, World actual, int hours)
    {
        long from = PagedJournal.LengthOf(expected.ReadJournal().Events);
        Same(expected, actual);
        for (int i = 0; i < hours; i++)
        {
            expected.Advance();
            actual.Advance();
            var (a, b) = (expected.ReadJournal().Events, actual.ReadJournal().Events);
            Assert.Equal(PagedJournal.Since(a, from), PagedJournal.Since(b, from));
            from = PagedJournal.LengthOf(a);
        }
        Same(expected, actual);
    }

    private static string Hash(Action<BinaryWriter> body)
    {
        using var hash = SHA256.Create();
        using (var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write))
        using (var buffer = new BufferedStream(sink, 1 << 16))
        using (var writer = new BinaryWriter(buffer)) body(writer);
        return Convert.ToHexString(hash.Hash!);
    }

    private static void Cells(BinaryWriter w, ReadOnlySpan<Cell> cells)
    {
        w.Write(cells.Length);
        w.Write(MemoryMarshal.AsBytes(cells));
    }

    private static void Walk(BinaryWriter w, object? value)
    {
        switch (value)
        {
            case null: w.Write((byte)0); return;
            case string text: w.Write((byte)1); w.Write(text); return;
            case bool flag: w.Write((byte)2); w.Write(flag); return;
            case int number: w.Write((byte)3); w.Write(number); return;
            case long number: w.Write((byte)4); w.Write(number); return;
            case Enum code: w.Write((byte)5); w.Write(Convert.ToInt64(code)); return;
            case Cell[] cells: w.Write((byte)6); Cells(w, cells); return;
            case ImmutableList<Cell> cells: w.Write((byte)7); Cells(w, cells.ToArray()); return;
            case Dictionary<(Cell From, Cell To), Footpath> paths:
                Walk(w, paths.OrderBy(p => p.Key.From.X).ThenBy(p => p.Key.From.Y)
                    .ThenBy(p => p.Key.To.X).ThenBy(p => p.Key.To.Y));
                return;
            case Biosphere:
                RequireClassified(typeof(Biosphere), [.. CausalRegions, .. RebuiltRegions]);
                foreach (var field in Fields(typeof(Biosphere)))
                    if (CausalRegions.Contains(field.Name)) Walk(w, field.GetValue(value));
                return;
        }
        var type = value.GetType();
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ImmutableArray<>) &&
            (bool)type.GetProperty("IsDefault")!.GetValue(value)!)
        {
            w.Write((byte)8);
            return;
        }
        if (value is IEnumerable many)
        {
            w.Write((byte)9);
            int count = 0;
            foreach (var item in many) { Walk(w, item); count++; }
            w.Write(count);
            return;
        }
        if (type.IsPrimitive || type.Namespace is not ("Firmament.Core" or "System" or "System.Collections.Generic"))
            throw new InvalidOperationException($"Unexpected value of type {type}.");
        w.Write((byte)10);
        foreach (var field in Fields(type))
        {
            // Lazy copies belong to published snapshots. A living resident never holds one.
            if (type == typeof(Person) && NameOf(field) is "MemoryCopy" or "TrailCopy")
            {
                if (field.GetValue(value) != null) throw new InvalidOperationException("A living resident holds a lazy copy.");
                continue;
            }
            Walk(w, field.GetValue(value));
        }
    }

    // Every kind of record a keyframe holds, found from the world's own causal fields.
    internal static Type[] Records() =>
    [
        .. Fields(typeof(World)).Where(f => Causal.Contains(NameOf(f))).SelectMany(f => Parts(f.FieldType))
            .Where(t => t != typeof(Biosphere)),
        typeof(Ecology), typeof(Excavation), typeof(Incident), typeof(World.BoatWithdrawals)
    ];

    // Fields the serializer leaves out or cannot read back, whether private or public.
    internal static string[] Unsaved(JsonSerializerOptions json, params Type[] records)
    {
        var lost = new SortedSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>(records);
        while (queue.TryDequeue(out var type))
        {
            if (!seen.Add(type)) continue;
            string[] saved = Packed.TryGetValue(type, out var columns) ? columns
                : [.. json.GetTypeInfo(type).Properties
                    .Where(p => p.Get != null && (p.Set != null || p.AssociatedParameter != null)).Select(p => p.Name)];
            foreach (var field in Fields(type))
                if (!saved.Contains(NameOf(field))) lost.Add($"{type.Name}.{NameOf(field)}");
                else foreach (var part in Parts(field.FieldType)) queue.Enqueue(part);
        }
        return [.. lost];
    }

    private static IEnumerable<Type> Parts(Type type)
    {
        if (type.IsArray) return Parts(type.GetElementType()!);
        if (type.IsGenericType) return type.GetGenericArguments().SelectMany(Parts);
        return type.Namespace == "Firmament.Core" && !type.IsEnum ? [type] : [];
    }
}
