using System.Runtime.CompilerServices;

namespace Firmament.Core;

// An index belongs to an immutable prefix. Two walks can extend it in
// different directions without teaching either traveller the other's route.
internal readonly ref struct TrailLookup
{
    private const int LinearLimit = 32;
    private const int MaxTail = 16;
    private static readonly ConditionalWeakTable<Cell[], Prefix> Indexes = new();

    private sealed class Prefix(Cell[] cells)
    {
        internal readonly int Length = cells.Length;
        internal readonly HashSet<Cell> Sites = new(cells);
    }

    private readonly Prefix? index;
    private readonly ReadOnlySpan<Cell> tail;

    internal TrailLookup(Cell[]? trail, bool buildIndex)
    {
        if (trail is { Length: > LinearLimit })
        {
            if (buildIndex) index = Indexes.GetValue(trail, static cells => new(cells));
            else Indexes.TryGetValue(trail, out index);
        }
        tail = trail.AsSpan(index?.Length ?? 0);
    }

    internal bool Contains(Cell site) => index?.Sites.Contains(site) == true || tail.Contains(site);

    internal static Cell[] Append(Cell[]? trail, Cell site)
    {
        Cell[] extended = [.. trail ?? [], site];
        // After 16 discoveries, let the next search build a fresh index.
        if (trail is { Length: > LinearLimit } && Indexes.TryGetValue(trail, out var prefix) &&
            extended.Length - prefix.Length <= MaxTail)
            Indexes.Add(extended, prefix);
        return extended;
    }
}
