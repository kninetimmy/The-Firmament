using System.Diagnostics;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;

// Give each observer the same cadence and a separate selected person. Use
// the host's shared map feed. No network or browser work enters these times.
internal static class ObserverTrial
{
    private const int Hours = Trial.FollowUpHours;

    internal static void Run(ValleyClock clock, IncidentArchive archive, int viewers, Action<Snapshot> record)
    {
        var feed = new MapFeed();
        string? previous = null;
        long Publish()
        {
            if (viewers == 0) return 0;
            var view = clock.Recent();
            string tag = clock.RecentTag;
            long bytes = 0;
            for (int i = 0; i < viewers; i++)
            {
                var update = feed.Read(view, tag, previous, i % view.People.Length);
                if (update.From != previous || update.World.Tick != view.Tick)
                    throw new InvalidDataException("Map update lost its previous revision or hour.");
                bytes += JsonSerializer.SerializeToUtf8Bytes(update, MapFeed.Options).Length;
            }
            previous = tag;
            return bytes;
        }

        var start = clock.Published;
        long before = DiskBytes() + archive.DiskBytes;
        clock.Set(ClockMode.Running);
        long initial = Publish();
        double clockMs = 0, mapMs = 0;
        var samples = new double[Hours];
        long bytes = 0, allocated = 0;
        for (int i = 1; i <= Hours; i++)
        {
            long allocation = GC.GetAllocatedBytesForCurrentThread();
            long begin = Stopwatch.GetTimestamp();
            clock.Advance();
            long advanced = Stopwatch.GetTimestamp();
            if (clock.Published.Tick != start.Tick + i)
                throw new InvalidDataException(clock.Failure ?? clock.StorageWarning ?? "Clock did not advance.");
            bytes += Publish();
            long end = Stopwatch.GetTimestamp();
            allocated += GC.GetAllocatedBytesForCurrentThread() - allocation;
            clockMs += Stopwatch.GetElapsedTime(begin, advanced).TotalMilliseconds;
            mapMs += Stopwatch.GetElapsedTime(advanced, end).TotalMilliseconds;
            samples[i - 1] = Stopwatch.GetElapsedTime(begin, end).TotalMilliseconds;
            if (i is 1 or 24 or Hours) record(clock.Published);
        }

        using var process = Process.GetCurrentProcess();
        int living = start.People.Count(p => p.Goal.Code is not (Act.Died or Act.Starved));
        long growth = DiskBytes() + archive.DiskBytes - before;
        int slowest = Array.IndexOf(samples, samples.Max());
        Console.WriteLine($"Viewers: {viewers}, {living} living at H{start.Tick}, {Hours} saved hours: " +
            $"clock {clockMs / Hours:F3} ms/h, map {mapMs / Hours:F3} ms/h, " +
            $"p95 {samples.Order().ElementAt((int)Math.Ceiling(Hours * 0.95) - 1):F3} ms, " +
            $"max {samples[slowest]:F3} ms at H{start.Tick + slowest + 1}, " +
            $"{initial} initial B, {bytes} delta B, {allocated} allocated B, " +
            $"{process.PeakWorkingSet64} peak resident B, {growth} disk growth B");
    }

    private static long DiskBytes() =>
        new DirectoryInfo(".").EnumerateFiles(Trial.Observed + "*").Sum(file => file.Length);
}
