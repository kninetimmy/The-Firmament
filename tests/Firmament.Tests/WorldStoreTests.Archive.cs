using Firmament.Core;
using Firmament.Host;
using Xunit;

namespace Firmament.Tests;

public partial class WorldStoreTests
{
    private static Incident[] Sightings(int count) => Enumerable.Range(0, count)
        .Select(i => new Incident(1, (i / PagedJournal.PageSize + i % 3) % 6, Act.Saw, $"Saw patch {i}.", i))
        .ToArray();

    [Fact]
    public void TrimmingSeveralPagesMatchesSerialBlocksAndResumesAtTheSameBoundary()
    {
        const int size = PagedJournal.PageSize;
        var entries = Sightings(8 * size + 17);
        var world = new World();
        var state = world.Observe() with { Events = entries };
        World.ReplayIndex.Resume(world, state);
        string path = Path.Combine(directory.FullName, "pages.log");
        using var archive = new IncidentArchive();
        archive.OpenLog(path, 0, null);
        archive.Trim(world);
        archive.SyncLog();
        var (pages, chain) = archive.LogPosition();
        Assert.Equal(7, pages);
        var journal = Assert.IsType<PagedJournal>(world.ReadJournal().Events);
        Assert.Equal(entries[(pages * size)..], journal.Tail);
        Assert.Equal(entries, journal);
        Assert.Equal(entries.Where(e => e.PersonId == 2), journal.ForPerson(2));

        // Cache pages have the same two frames as the log, preceded by a page count.
        using var serial = new MemoryStream();
        using var writer = new BinaryWriter(serial);
        IncidentArchive.WritePages(writer, entries[..(pages * size)]);
        archive.CloseLog();
        Assert.Equal(serial.ToArray()[sizeof(int)..], File.ReadAllBytes(path));

        var restored = archive.OpenLog(path, pages, chain);
        var resumed = new World();
        var more = Sightings(3 * size);
        var tail = journal.Tail.AddRange(more);
        World.ReplayIndex.Resume(resumed, state with { Events = new PagedJournal(restored, tail) });
        archive.Trim(resumed);
        Assert.Equal(pages + 3, archive.LogPosition().Pages);
        Assert.Equal(entries.Concat(more), resumed.ReadJournal().Events);
        // Reopening the earlier checkpoint discards only pages newer than its receipt.
        var earlier = archive.OpenLog(path, pages, chain);
        Assert.Equal(entries, new PagedJournal(earlier, journal.Tail));
        Assert.Equal((pages, chain), archive.LogPosition());
    }

    [Fact]
    public void FailedCompressionLeavesTheWholeBatchAvailable()
    {
        var world = new World();
        var entries = Sightings(3 * PagedJournal.PageSize);
        World.ReplayIndex.Resume(world, world.Observe() with { Events = entries });
        var failure = Assert.Throws<InvalidDataException>(() => world.ArchiveJournal<Incident[]>(2,
            page => page[0].PatchId == 0 ? page : throw new InvalidDataException("Could not compress saved data."),
            _ => throw new InvalidOperationException("Partial batch reached storage.")));
        Assert.Equal("Could not compress saved data.", failure.Message);
        Assert.Equal(entries, world.ReadJournal().Events);
    }

    private sealed class FailingPageFile(string path, int failAt) : FileStream(path, FileMode.CreateNew)
    {
        private int writes;
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (++writes == failAt) throw new IOException("Could not write the incident block.");
            base.Write(buffer);
        }
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(4, 1)]
    public void AFailedPageWriteStopsBeforePublishingOrDroppingTheFailedPage(int failAt, int written)
    {
        var world = new World();
        var start = world.Observe();
        string path = Path.Combine(directory.FullName, "pages");
        using (var archive = new IncidentArchive { Open = () => new FailingPageFile(path, failAt) })
        using (var store = new WorldStore(FileName, create: true) { Archive = archive })
        {
            store.Initialize(start, ClockMode.Running);
            var clock = new ValleyClock(world, store, ClockMode.Running);
            var staged = start with { Events = [.. start.Events, .. Sightings(5 * PagedJournal.PageSize)] };
            World.ReplayIndex.Resume(world, staged);
            clock.Advance();
            Assert.Contains("Could not write the incident block.", clock.Failure);
            Assert.Equal(0, clock.Published.Tick);
            var events = world.ReadJournal().Events;
            Assert.Equal(written, (events as PagedJournal)?.Pages.Count ?? 0);
            Assert.Equal(staged.Events, events.Take(staged.Events.Count));
        }
        using var reopened = new WorldStore(FileName, create: false);
        Assert.Equal(start.Events, reopened.Load().World.ReadJournal().Events);
    }
}
