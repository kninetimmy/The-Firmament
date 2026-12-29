using System.Collections;
using System.Collections.Immutable;

namespace Firmament.Core;

// Pages are immutable and shared by earlier views. The host owns the backing
// storage; temporary simulations can keep using the in-memory journal alone.
internal interface IIncidentPage
{
    IReadOnlyList<int> People { get; }
    IReadOnlyList<Incident> Read();
}

public partial record Snapshot
{
    [System.Text.Json.Serialization.JsonIgnore]
    public long IncidentCount => PagedJournal.LengthOf(Events);

    public IEnumerable<Incident> IncidentsFrom(long offset) => PagedJournal.Since(Events, offset);
}

internal sealed class PagedJournal(ImmutableList<IIncidentPage> pages, ImmutableList<Incident> tail)
    : IReadOnlyList<Incident>
{
    internal const int PageSize = 4096;
    internal ImmutableList<IIncidentPage> Pages => pages;
    internal ImmutableList<Incident> Tail => tail;
    internal long Archived => (long)pages.Count * PageSize;
    private long Length => Archived + tail.Count;

    // IReadOnlyList is also the public JSON shape. Use IncidentCount for the full journal.
    public int Count => checked((int)Length);
    public Incident this[int index] => At(index);

    internal Incident At(long index) => index >= Archived
        ? tail[checked((int)(index - Archived))]
        : pages[checked((int)(index / PageSize))].Read()[(int)(index % PageSize)];

    internal static long LengthOf(IReadOnlyList<Incident> entries) =>
        entries is PagedJournal journal ? journal.Length : entries.Count;

    // Saving a new hour must never enumerate the preceding years.
    internal static IEnumerable<Incident> Since(IReadOnlyList<Incident> entries, long start)
    {
        if (start < 0 || start > LengthOf(entries)) throw new ArgumentOutOfRangeException(nameof(start));
        return entries is PagedJournal journal ? journal.From(start) : entries.Skip((int)start);
    }

    internal IEnumerable<Incident> ForPerson(int id)
    {
        foreach (var page in pages)
        {
            if (!page.People.Contains(id)) continue;
            foreach (var entry in page.Read())
                if (entry.PersonId == id) yield return entry;
        }
        foreach (var entry in tail)
            if (entry.PersonId == id) yield return entry;
    }

    private IEnumerable<Incident> From(long start)
    {
        while (start < Archived)
        {
            var page = pages[(int)(start / PageSize)].Read();
            for (int i = (int)(start % PageSize); i < PageSize; i++, start++) yield return page[i];
        }
        foreach (var entry in tail.Skip((int)(start - Archived))) yield return entry;
    }

    public IEnumerator<Incident> GetEnumerator() => From(0).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed partial class World
{
    private ImmutableList<IIncidentPage> journalPages = [];
    private long EventCount => (long)journalPages.Count * PagedJournal.PageSize + events.Count;

    private IReadOnlyList<Incident> Journal() => journalPages.IsEmpty
        ? events.ToImmutable()
        : new PagedJournal(journalPages, events.ToImmutable());

    // Preparing may run in parallel. Only the caller appends to the archive,
    // and a failed write must leave that page in the live tail for diagnosis.
    internal void ArchiveJournal(Func<Incident[], IIncidentPage> write) =>
        ArchiveJournal(1, static page => page, write);

    internal void ArchiveJournal<T>(int lanes, Func<Incident[], T> prepare, Func<T, IIncidentPage> write)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lanes);
        const int size = PagedJournal.PageSize;
        while (events.Count >= 2 * size)
        {
            int count = Math.Min(lanes, events.Count / size - 1);
            if (count == 1)
            {
                var single = new Incident[size];
                events.CopyTo(0, single, 0, size);
                Append(prepare(single));
                continue;
            }

            var batch = new T[count];
            var tail = events.ToImmutable();
            try
            {
                Parallel.For(0, count, i =>
                {
                    var page = new Incident[size];
                    tail.CopyTo(i * size, page, 0, size);
                    batch[i] = prepare(page);
                });
            }
            catch (AggregateException error) when (error.InnerExceptions.All(e => e is InvalidDataException))
            {
                // Keep compression failures on the clock's failed-save path.
                throw new InvalidDataException(error.InnerException!.Message, error);
            }
            foreach (var page in batch) Append(page);
        }

        void Append(T page)
        {
            journalPages = journalPages.Add(write(page));
            events.RemoveRange(0, size);
        }
    }
}
