using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Firmament.Tests;

// Save format 5: weekly state in background files, the journal in SQLite.
public sealed partial class BackgroundCheckpointTests : IDisposable
{
    private const RuleSet Newest = RuleSet.GrowerFirst;
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("firmament-checkpoints-");
    private string Save => Path.Combine(directory.FullName, "world.sqlite3");
    private string Folder => Path.Combine(directory.FullName, "frames");
    private string Pages => Path.Combine(Folder, "pages.log");
    public void Dispose() => directory.Delete(recursive: true);

    private sealed class Session : IDisposable
    {
        internal required IncidentArchive Archive;
        internal required WorldStore Store;
        internal required ValleyClock Clock;
        internal required World World;
        internal int? Replayed;
        internal void Run(int hours)
        {
            for (int i = 0; i < hours; i++) Clock.Advance();
            Assert.Null(Clock.Failure);
        }
        public void Dispose()
        {
            Store.Dispose();
            Archive.Dispose();
        }
    }

    // Pages belong in the log. A temporary page file would disappear with the host.
    private static IncidentArchive NewArchive() => new() { Open = () => throw new InvalidOperationException("Opened a temporary page file.") };

    private Session Found(int seed, RuleSet rules, bool regrowth = true, Func<string, FileStream>? create = null, StorageBudget? budget = null)
    {
        var archive = NewArchive();
        var store = new WorldStore(Save, create: true)
        {
            Archive = archive,
            Budget = budget,
            Keyframes = create == null ? new(Folder) : new(Folder) { Create = create }
        };
        var world = new World(seed, regrowth, rules);
        store.Initialize(world.Observe(), ClockMode.Running, legacy: false, keyed: true);
        return new() { Archive = archive, Store = store, World = world, Clock = new(world, store, ClockMode.Running) };
    }

    private Session Reopen(TextWriter? log = null, bool audit = false)
    {
        var archive = NewArchive();
        var store = new WorldStore(Save, create: false) { Archive = archive, Keyframes = new(Folder) };
        try
        {
            var (world, mode, replayed) = store.Keyframes.Open(store, log ?? TextWriter.Null, audit);
            return new() { Archive = archive, Store = store, World = world, Clock = new(world, store, mode), Replayed = replayed };
        }
        catch
        {
            store.Dispose();
            archive.Dispose();
            throw;
        }
    }

    private World Prepared()
    {
        using (var session = Found(2326, Newest))
        {
            session.Run(350);
            session.Store.Settle(null);
        }
        return DeepState.Control(2326, Newest, 350);
    }

    private string[] Files() => [.. Directory.EnumerateFiles(Folder, "*.keyframe").Order()];

    private object? Edit(string sql)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Save, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    [Fact]
    public void NewWorldsUseBackgroundCheckpointsUnlessAnOlderFormatIsNamed()
    {
        Assert.True(Launch.Parse(["--new", "demo"]).BackgroundCheckpoints);
        foreach (string[] older in new string[][]
        {
            [], ["--open", "demo"], ["--open", "old", "--upgrade-copy", "new"],
            ["--new", "demo", "--compressed-save"], ["--new", "demo", "--weekly-checkpoints"]
        })
            Assert.False(Launch.Parse(older).BackgroundCheckpoints);
        Assert.True(Launch.Parse(["--open", "demo", "--full-audit", "--paused"]).FullAudit);
        foreach (string[] args in new string[][]
        {
            ["--full-audit"], ["--new", "demo", "--full-audit"], ["--open", "demo", "--full-audit", "--recovery-cache"],
            ["--open", "old", "--upgrade-copy", "new", "--full-audit"]
        })
            Assert.Throws<ArgumentException>(() => Launch.Parse(args));
    }

    [Fact]
    public void CleanAndInterruptedReopeningMatchUninterruptedPlay()
    {
        var control = new World(2326, rules: Newest);
        int reached = 0;
        bool recorded = false;
        using (var first = Found(2326, Newest)) Run(first, 180);
        // Closed abruptly at 180, cleanly at 341, abruptly on a checkpoint hour, then again at once.
        foreach (var (hours, clean) in new[] { (161, true), (163, false), (0, false), (1, false), (170, true), (3, true) })
        {
            using var log = new StringWriter();
            using var next = Reopen(log);
            // An abrupt stop can beat the background writer. Without a recorded checkpoint, an audit is correct.
            Assert.True(next.Replayed != null == recorded, log.ToString());
            Assert.InRange(next.Replayed ?? 0, 0, 2 * WorldStore.Week);
            while (control.ReadJournal().Tick < reached) control.Advance();
            DeepState.Same(control, next.World);
            Assert.Equal(ValleyClock.Recent(control.Observe()).Events, next.Clock.Recent().Events);
            next.Clock.Set(ClockMode.Running);
            Run(next, hours);
            if (clean) next.Clock.Set(ClockMode.Suspended);
        }
        using (var last = Reopen())
        {
            Assert.Equal(0, last.Replayed);
            Assert.Equal(ClockMode.Suspended, last.Clock.Mode);
            while (control.ReadJournal().Tick < reached) control.Advance();
            DeepState.SameAhead(control, last.World, 48);
        }
        using var audit = Reopen(audit: true);
        Assert.Null(audit.Replayed);
        Assert.Equal(reached, audit.World.ReadJournal().Tick);

        void Run(Session session, int hours)
        {
            session.Run(hours);
            reached = session.Clock.Published.Tick;
            recorded = session.Store.Receipts().Count > 0;
        }
    }

    [Fact]
    public void AVisitStartsAtACheckpointAndMatchesTheHourAsItWas()
    {
        var control = new World(2326, rules: Newest);
        var expected = new Dictionary<int, string>();
        using (var session = Found(2326, Newest))
        {
            for (int i = 1; i <= 700; i++)
            {
                control.Advance();
                session.Run(1);
                if (i is 5 or 336 or 337 or 503 or 671 or 672 or 699)
                    expected[i] = JsonSerializer.Serialize(ValleyClock.Recent(control.Observe()));
            }
            session.Clock.Set(ClockMode.Suspended);
            Check(session);
        }
        using var reopened = Reopen();
        Assert.Equal(0, reopened.Replayed);
        Check(reopened);

        void Check(Session session)
        {
            var live = DeepState.Read(session.World);
            foreach (var (hour, state) in expected)
            {
                var token = TestContext.Current.CancellationToken;
                var past = World.Revisit(session.Clock.Published, hour, token, out var recent);
                Assert.Equal(state, JsonSerializer.Serialize(ValleyClock.Recent(past)));
                Assert.Equal(state, JsonSerializer.Serialize(ValleyClock.Recent(past, recent, token)));
                Assert.Equal(hour >= WorldStore.Week, recent.HasValue);
            }
            Assert.Equal(live, DeepState.Read(session.World));
        }
    }

    [Fact]
    public void AnAgeEndsAnotherBeginsAndBothSurviveReopening()
    {
        var control = new World(1427, regrowth: false, rules: RuleSet.Ages);
        using (var session = Found(1427, RuleSet.Ages, regrowth: false))
        {
            session.Run(368);
            Assert.Null(session.Clock.BeginNewAge(1));
            session.Run(30);
            session.Store.Settle(null);
        }
        for (int i = 0; i < 368; i++) control.Advance();
        Assert.Null(control.BeginNewAge(1));
        for (int i = 0; i < 30; i++) control.Advance();
        using (var reopened = Reopen())
        {
            Assert.Equal(30, reopened.Replayed);
            DeepState.Same(control, reopened.World);
        }
        // The long replay left its own checkpoint, sealed after the founding.
        using (var again = Reopen()) Assert.Equal(0, again.Replayed);
        using var audit = Reopen(audit: true);
        DeepState.SameAhead(control, audit.World, 24);
    }

    [Fact]
    public void AReplayAcrossAFoundingSealsTheNewAge()
    {
        using (var session = Found(1427, RuleSet.Ages, regrowth: false))
        {
            session.Run(368);
            session.Store.Settle(null);
            Assert.Null(session.Clock.BeginNewAge(1));
            session.Run(5);
        }
        // As if the host stopped before recording the checkpoint at the founding.
        Edit("DELETE FROM keyframes WHERE hour > 336");
        foreach (var file in Files().Where(f => !f.Contains("0336"))) File.Delete(file);
        using (var reopened = Reopen()) Assert.InRange(reopened.Replayed!.Value, 24, 100);
        using var again = Reopen();
        Assert.Equal(0, again.Replayed);
    }

    [Fact]
    public void DamagedOrMissingFilesCostTimeButNeverChangeTheWorld()
    {
        var control = Prepared();
        var files = Files();
        Assert.Equal(2, files.Length);
        var good = files.ToDictionary(f => f, File.ReadAllBytes);
        var pages = File.ReadAllBytes(Pages);
        var save = File.ReadAllBytes(Save);
        void Opens(string what, params int?[] replayed)
        {
            using var text = new StringWriter();
            using (var session = Reopen(text))
            {
                Assert.True(replayed.Contains(session.Replayed), $"{what}: replayed {session.Replayed}. {text}");
                DeepState.Same(control, session.World);
            }
            foreach (var file in Files()) File.Delete(file);
            foreach (var (path, bytes) in good) File.WriteAllBytes(path, bytes);
            File.WriteAllBytes(Pages, pages);
            File.WriteAllBytes(Save, save);
        }

        Opens("intact", 14);
        var random = new Random(76);
        for (int i = 0; i < 12; i++)
        {
            var bytes = good[files[1]].ToArray();
            int at = i < 6 ? i * 9 : random.Next(bytes.Length);
            bytes[at] ^= (byte)(1 << random.Next(8));
            File.WriteAllBytes(files[1], bytes);
            // A changed compressor setting can still decode to exactly the same contents.
            Opens($"flipped byte {at}", 14, 182);
        }
        foreach (int length in new[] { 0, 60, good[files[1]].Length - 1 })
        {
            File.WriteAllBytes(files[1], good[files[1]][..length]);
            Opens($"cut to {length}", 182);
        }
        File.Delete(files[1]);
        Opens("newest missing", 182);
        File.WriteAllBytes(files[1], good[files[0]]);
        Opens("older file under the newer name", 182);
        File.WriteAllBytes(files[0], [1]);
        File.WriteAllBytes(files[1], [2]);
        Opens("both damaged", [null]);
        File.Delete(Pages);
        Opens("page log missing", [null]);
        File.WriteAllBytes(Pages, pages[..(pages.Length / 2)]);
        Opens("page log cut", 182, null);
        var swapped = pages.ToArray();
        swapped[10] ^= 1;
        File.WriteAllBytes(Pages, swapped);
        Opens("page index changed", 182, null);
        File.WriteAllBytes(Pages, [.. pages, .. new byte[900]]);
        Opens("page log with an unfinished page", 14);
        Directory.Delete(Folder, recursive: true);
        Directory.CreateDirectory(Folder);
        Opens("folder lost", [null]);
    }

    // Whatever the recovery had to do, the checkpoint it leaves must open at once next time.
    [Theory]
    [InlineData("UPDATE keyframes SET seal = X'00' WHERE hour = 336", 182)]
    [InlineData("DELETE FROM keyframes WHERE hour = 336", 182)]
    [InlineData("DELETE FROM keyframes WHERE hour = 168", null)]
    [InlineData("DELETE FROM keyframes", null)]
    [InlineData("UPDATE keyframes SET seal = X'00'", null)]
    [InlineData("UPDATE keyframes SET codec = 0", null)]
    public void AReceiptThatCannotBeTrustedIsPaidForOnce(string sql, int? replayed)
    {
        var control = Prepared();
        Edit(sql);
        using (var session = Reopen())
        {
            Assert.Equal(replayed, session.Replayed);
            DeepState.Same(control, session.World);
            // Close without a clean stop. The recovery has already recorded its checkpoint.
        }
        using (var again = Reopen()) Assert.Equal(0, again.Replayed);
        using var audit = Reopen(audit: true);
        DeepState.Same(control, audit.World);
    }

    [Fact]
    public void AnUpdatedHostAuditsOnceEvenWithACheckpointAtTheLastHour()
    {
        using (var session = Found(2326, Newest))
        {
            session.Run(340);
            session.Clock.Set(ClockMode.Suspended);
        }
        using (var same = Reopen()) Assert.Equal(0, same.Replayed);
        // Another build cannot read any earlier seal.
        Edit("UPDATE keyframes SET seal = X'00'");
        using (var updated = Reopen())
        {
            Assert.Null(updated.Replayed);
            Assert.Equal(ClockMode.Suspended, updated.Clock.Mode);
        }
        using var again = Reopen();
        Assert.Equal(0, again.Replayed);
    }

    [Theory]
    [InlineData("DELETE FROM history WHERE hour = 2")]
    [InlineData("DELETE FROM history WHERE hour = 345")]
    [InlineData("UPDATE history SET events = CAST(events || X'00' AS BLOB) WHERE hour = 20")]
    [InlineData("UPDATE history SET events = (SELECT events FROM history WHERE hour = 344) WHERE hour = 345")]
    [InlineData("UPDATE checkpoint SET event_count = event_count + 1")]
    [InlineData("UPDATE checkpoint SET hour = 349")]
    [InlineData("UPDATE state_parts SET state = X'00'")]
    [InlineData("UPDATE keyframes SET digest = zeroblob(32) WHERE hour = 336")]
    [InlineData("UPDATE keyframes SET digest = zeroblob(32) WHERE hour = 168")]
    [InlineData("INSERT INTO keyframes SELECT 400, codec, digest, seal FROM keyframes WHERE hour = 336")]
    public void ACheckpointCannotHideADamagedSave(string sql)
    {
        Prepared();
        Edit(sql);
        var before = SHA256.HashData(File.ReadAllBytes(Save));
        Assert.Throws<InvalidDataException>(() => Reopen());
        Assert.Throws<InvalidDataException>(() => Reopen(audit: true));
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(Save)));
        Assert.Empty(Directory.EnumerateFiles(Folder, "*.tmp"));
    }

    [Fact]
    public void AFullAuditRebuildsADamagedPageThatAQuickOpenOnlyFindsWhenRead()
    {
        var control = Prepared();
        using (var log = File.Open(Pages, FileMode.Open))
        {
            // Skip the first block's length and digest, then damage its contents.
            log.Position = 50;
            int value = log.ReadByte();
            log.Position = 50;
            log.WriteByte((byte)(value ^ 1));
        }
        using (var session = Reopen())
        {
            Assert.Equal(14, session.Replayed);
            DeepState.Same(control, session.World);
            var journal = Assert.IsType<PagedJournal>(session.Clock.Published.Events);
            var error = Assert.Throws<InvalidDataException>(() => journal.ForPerson(0).Count());
            Assert.Contains("--full-audit", error.Message);
        }
        using (var audit = Reopen(audit: true)) Assert.Equal(control.ReadJournal().Events, audit.Clock.Published.Events);
        using var again = Reopen();
        Assert.Equal(control.ReadJournal().Events, again.Clock.Published.Events);
    }

    // Fails, stalls or watches at a chosen point while a checkpoint is written.
    private sealed class Drive(string path, Action<string> at) : FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1)
    {
        private int writes;
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (++writes == 8) at("writing");
            base.Write(buffer);
        }
        public override void Flush(bool flushToDisk)
        {
            base.Flush(flushToDisk);
            if (flushToDisk) at("flushed");
        }
    }

    [Theory]
    [InlineData("opening")]
    [InlineData("writing")]
    [InlineData("flushed")]
    [InlineData("renaming")]
    public void AFailedCheckpointLosesNoHistory(string stage)
    {
        bool broken = true;
        void At(string now)
        {
            if (Volatile.Read(ref broken) && now == stage)
                throw new IOException("There is not enough space on the disk.", unchecked((int)0x80070070));
        }
        string blocked = Path.Combine(Folder, "0000000168.keyframe");
        using (var session = Found(2326, Newest, create: path => { At("opening"); return new Drive(path, At); }))
        {
            if (stage == "renaming") Directory.CreateDirectory(blocked);
            session.Run(199);
            session.Store.Settle(null);
            session.Run(1);
            Assert.Contains("journal is safe", session.Clock.StorageWarning);
            Assert.Empty(session.Store.Receipts());
            Assert.Empty(Directory.EnumerateFiles(Folder, "*.tmp"));
            Volatile.Write(ref broken, false);
            session.Run(150);
            session.Store.Settle(null);
            session.Run(1);
            Assert.Null(session.Clock.StorageWarning);
        }
        using var reopened = Reopen();
        Assert.Equal(351 - 336, reopened.Replayed);
        DeepState.SameAhead(DeepState.Control(2326, Newest, 351), reopened.World, 24);
    }

    [Fact]
    public void ADriveAtItsReserveStopsTheClockAtTheLastPublishedHour()
    {
        long free = 1L << 40;
        var budget = new StorageBudget(200_000_000_000, 50_000_000_000, 4_000_000_000, _ => Interlocked.Read(ref free));
        using var session = Found(2326, Newest, budget: budget);
        session.Run(170);
        Interlocked.Exchange(ref free, 1);
        session.Clock.Advance();
        Assert.Equal(170, session.Clock.Published.Tick);
        Assert.Equal(ClockMode.Paused, session.Clock.Mode);
        // Save and exit still works; it just leaves no new checkpoint.
        session.Store.Settle(session.World);
        Assert.Equal([168], session.Store.Receipts().Select(r => r.Hour));
        Interlocked.Exchange(ref free, 1L << 40);
        session.Clock.Set(ClockMode.Running);
        session.Clock.Advance();
        Assert.Equal(171, session.Clock.Published.Tick);
    }

    [Fact]
    public async Task TheClockKeepsGoingUntilASecondCheckpointIsDue()
    {
        using var release = new ManualResetEventSlim();
        int running = 0, most = 0;
        using var session = Found(2326, Newest, create: path => new Drive(path, now =>
        {
            if (now != "writing") return;
            most = Math.Max(most, Interlocked.Increment(ref running));
            release.Wait();
            Interlocked.Decrement(ref running);
        }));
        // The first checkpoint is stuck. A whole week still commits and publishes.
        session.Run(2 * WorldStore.Week - 1);
        Assert.Equal(2 * WorldStore.Week - 1, session.Clock.Published.Tick);
        Assert.Empty(session.Store.Receipts());
        var due = Task.Run(() => session.Run(1), TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.False(due.IsCompleted);
        release.Set();
        await due;
        session.Run(3 * WorldStore.Week);
        session.Store.Settle(null);
        Assert.Equal(1, most);
        Assert.Equal([168, 336, 504, 672, 840], session.Store.Receipts().Select(r => r.Hour));
    }

    [Fact]
    public void ClosingDuringACheckpointLeavesNothingHalfWritten()
    {
        using (var started = new ManualResetEventSlim())
        using (var session = Found(2326, Newest, create: path => new Drive(path, _ => { started.Set(); Thread.Sleep(50); })))
        {
            session.Run(168);
            started.Wait(TestContext.Current.CancellationToken);
        }
        Assert.Empty(Directory.EnumerateFiles(Folder, "*.tmp"));
        using var reopened = Reopen();
        DeepState.Same(DeepState.Control(2326, Newest, 168), reopened.World);
    }

    [Fact]
    public void WeeklyVisitsFitWithoutDiscardingAnyReceipt()
    {
        using (var session = Found(1407, RuleSet.Camps))
        {
            session.Run(9 * WorldStore.Week + 5);
            session.Store.Settle(null);
            Assert.Equal(9, session.Store.Receipts().Count);
            Assert.Equal(Enumerable.Range(1, 9).Select(i => i * WorldStore.Week),
                Files().Select(f => int.Parse(Path.GetFileNameWithoutExtension(f))));
        }
        using var audit = Reopen(audit: true);
        Assert.Equal(9 * WorldStore.Week + 5, audit.World.ReadJournal().Tick);
    }

    [Fact]
    public void ANewWorldIgnoresFilesLeftByADeletedOne()
    {
        Prepared();
        File.Delete(Save);
        using (var session = Found(1422, Newest))
        {
            Assert.Empty(Files());
            session.Run(170);
            session.Store.Settle(null);
        }
        using var reopened = Reopen();
        Assert.Equal(2, reopened.Replayed);
        DeepState.Same(DeepState.Control(1422, Newest, 170), reopened.World);
    }

    [Fact]
    public void TheSaveAloneIsACompleteBackup()
    {
        var control = Prepared();
        Directory.Delete(Folder, recursive: true);
        using (var restored = Reopen())
        {
            Assert.Null(restored.Replayed);
            Assert.Equal(control.ReadJournal().Events, restored.Clock.Published.Events);
            DeepState.Same(control, restored.World);
        }
        Assert.Equal(5L, Edit("PRAGMA user_version"));
        using var archive = new IncidentArchive();
        using var store = new WorldStore(Save, create: false) { Archive = archive, Keyframes = new(Folder) };
        var error = Assert.Throws<InvalidDataException>(() =>
            store.UpgradeCopy(Path.Combine(directory.FullName, "copy.sqlite3"), weekly: true, compressed: true));
        Assert.Contains("already uses the newest", error.Message);
    }
}
