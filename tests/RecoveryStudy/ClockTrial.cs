using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;
using Microsoft.Data.Sqlite;

internal static class ClockTrial
{
    private const int Hours = 7 * 24;

    internal static void Run(string path)
    {
        var settings = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        bool weekly;
        using (var db = new SqliteConnection(settings.ConnectionString))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "PRAGMA user_version";
            weekly = command.ExecuteScalar() is 3L or 4L;
        }

        string expected = Measure(path, weekly);
        using var reopened = new WorldStore(path, create: false);
        var (world, mode) = reopened.Load();
        if (mode != ClockMode.Running || Digest(world.Observe()) != expected)
            throw new InvalidDataException("Reopening changed the clock, state or ordered incidents.");
        Console.WriteLine($"Verified by replay from founding. SHA256 {expected}");
    }

    private static string Measure(string path, bool weekly)
    {
        using var store = new WorldStore(path, create: false);
        var (world, mode) = store.Load();
        var clock = new ValleyClock(world, store, mode);
        clock.Set(ClockMode.Running);
        if (clock.Failure != null) throw new IOException(clock.Failure);
        if (!clock.TrySetPace(1)) throw new InvalidOperationException("Cannot select Historical speed.");
        _ = clock.Recent();
        int first = checked(clock.Published.Tick + 2);
        int last = checked(first + Hours);
        void Step()
        {
            clock.Advance();
            if (clock.Failure != null) throw new IOException(clock.Failure);
            _ = clock.Recent();
        }

        Step();
        Step();
        var samples = new double[Hours];
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Hours; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Step();
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var final = clock.Published;
        if (final.Tick != last || !clock.Recent().Events.SequenceEqual(ValleyClock.Recent(final).Events))
            throw new InvalidDataException("Incomplete week or inconsistent recent journal.");

        int boundary = last - last % Hours;
        double mean = samples.Average();
        int living = final.People.Count(p => p.Goal.Code is not (Act.Died or Act.Starved));
        Console.WriteLine($"{final.Seed} {final.Rules}, hours {first + 1}–{last}, {living} living, " +
            $"{final.IncidentCount} incidents, {allocated} B allocated on clock thread");
        double p95 = samples.Order().ElementAt((int)Math.Ceiling(Hours * 0.95) - 1);
        Console.WriteLine($"Mean {mean:F3} ms/hour (target {1000d / 24:F3}), p95 {p95:F3} ms, " +
            $"max {samples.Max():F3} ms; " + (weekly
                ? $"weekly checkpoint hour {boundary}: {samples[boundary - first - 1]:F3} ms"
                : "checkpoint every hour"));
        return Digest(final);
    }

    private static string Digest(Snapshot state)
    {
        using var hash = SHA256.Create();
        using var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        JsonSerializer.Serialize(sink, state);
        sink.FlushFinalBlock();
        return Convert.ToHexString(hash.Hash!);
    }
}
