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

internal sealed class PagedJournal(ImmutableList<IIncidentPage> pages, ImmutableList<Incident> tail)
    : IReadOnlyList<Incident>
{
    internal const int PageSize = 4096;
    internal ImmutableList<IIncidentPage> Pages => pages;
    internal ImmutableList<Incident> Tail => tail;
    internal int Archived => pages.Count * PageSize;
    public int Count => Archived + tail.Count;

    public Incident this[int index] => index >= Archived
        ? tail[index - Archived]
        : pages[index / PageSize].Read()[index % PageSize];

    // Saving a new hour must never enumerate the preceding years.
    internal static IEnumerable<Incident> Since(IReadOnlyList<Incident> entries, int start) =>
        entries is PagedJournal journal ? journal.From(start) : entries.Skip(start);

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

    private IEnumerable<Incident> From(int start)
    {
        while (start < Archived)
        {
            var page = pages[start / PageSize].Read();
            for (int i = start % PageSize; i < PageSize; i++, start++) yield return page[i];
        }
        foreach (var entry in tail.Skip(start - Archived)) yield return entry;
    }

    public IEnumerator<Incident> GetEnumerator() => From(0).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed partial class World
{
    private ImmutableList<IIncidentPage> journalPages = [];
    private int EventCount => journalPages.Count * PagedJournal.PageSize + events.Count;

    private IReadOnlyList<Incident> Journal() => journalPages.IsEmpty
        ? events.ToImmutable()
        : new PagedJournal(journalPages, events.ToImmutable());

    // Called between hours, never during a decision or by an observer.
    internal void ArchiveJournal(Func<Incident[], IIncidentPage> write)
    {
        const int size = PagedJournal.PageSize;
        while (events.Count >= 2 * size)
        {
            var page = new Incident[size];
            events.CopyTo(0, page, 0, size);
            journalPages = journalPages.Add(write(page));
            events.RemoveRange(0, size);
        }
    }
}
