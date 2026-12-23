using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;

// Each pass starts in a fresh process. Only the parent can choose a source
// world; the workers see a closed disposable copy and a trial-local key ring.
const string prefix = "firmament-recovery-study-";
if (args is ["--worker", "prepare" or "audit" or "reference" or "cache" or "control", var count] &&
    int.TryParse(count, out int appended) && appended >= 0)
{
    var trial = new DirectoryInfo(Environment.CurrentDirectory);
    if (trial.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetTempPath()) ||
        !trial.Name.StartsWith(prefix, StringComparison.Ordinal) || trial.LinkTarget != null)
        throw new IOException("Expected a private recovery study directory.");
    RunWorker(args[1], appended);
    if (args[1] == "control") Trial.CheckFailures();
    return;
}
int hours = 0;
bool measureClock = args is ["--clock", ..];
bool extend = args is ["--advance", ..];
if (measureClock) args = args[1..];
if (extend)
{
    if (args.Length < 2 || !int.TryParse(args[1], out hours) || hours < 0)
        throw new ArgumentException("Expected --advance followed by a non-negative number of hours.");
    args = args[2..];
}
if (args.Length > 1) throw new ArgumentException("Expected [--advance HOURS | --clock] [closed-world-name].");

var directory = Directory.CreateTempSubdirectory(prefix);
try
{
    string path = Path.Combine(directory.FullName, Trial.Database);
    if (args.Length == 0)
    {
        var world = new World(1422, rules: RuleSet.Households);
        using var store = new WorldStore(path, create: true);
        store.Initialize(world.Observe(), ClockMode.Paused, legacy: false, weekly: true);
        for (int i = 0; i < 170; i++)
        {
            world.Advance();
            store.Save(world.Observe());
        }
    }
    else
    {
        string source = WorldStore.NamedPath(args[0], create: false);
        using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.None);
        Trial.RequireClosed(source);
        using var copy = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        input.CopyTo(copy);
    }

    var assembly = Assembly.GetExecutingAssembly();
    Console.WriteLine($"{assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion}; " +
        $"{new FileInfo(path).Length} SQLite B");
    if (measureClock)
    {
        ClockTrial.Run(path);
        return;
    }
    if (extend) Run("prepare");
    var audit = Run(extend ? "reference" : "audit");
    var cached = Run(!extend && args.Length == 0 ? "control" : "cache");
    if (audit != cached) throw new InvalidDataException("Cache changed the world, clock, journal or next day.");
    Console.WriteLine("Matched state, clock and ordered incidents on open and through the next 24 hours.");

    string Run(string mode)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { assembly.Location, "--worker", mode, hours.ToString() },
            WorkingDirectory = directory.FullName,
            UseShellExecute = false,
            RedirectStandardOutput = true
        };
        var timer = Stopwatch.StartNew();
        using var process = Process.Start(start) ?? throw new IOException("Cannot start study worker.");
        string? result = null;
        while (process.StandardOutput.ReadLine() is { } line)
        {
            if (line.StartsWith("Map:", StringComparison.Ordinal))
            {
                timer.Stop();
                var label = mode is "cache" or "control" ? "Cache" : "Audit";
                Console.WriteLine($"{label} to decoded map: {timer.Elapsed.TotalMilliseconds:F1} ms. {line}");
            }
            else if (line.StartsWith("Evidence:", StringComparison.Ordinal)) result = line;
            else Console.WriteLine(line);
        }
        process.WaitForExit();
        if (mode == "prepare" && process.ExitCode == 0) return "";
        if (process.ExitCode != 0 || result == null || timer.IsRunning)
            throw new InvalidDataException($"Incomplete {mode} trial (worker exit {process.ExitCode}).");
        return result;
    }
}
finally
{
    directory.Delete(recursive: true);
}

static void RunWorker(string mode, int hours)
{
    using var store = new WorldStore(Trial.Database, create: false);
    bool cached = mode is "cache" or "control";
    var (world, clockMode, replayed) = Trial.Open(store, cached);
    if (cached && replayed != hours)
        throw new InvalidDataException($"Expected {hours} replayed hours, got {replayed?.ToString() ?? "full audit"}.");
    if (mode == "prepare")
    {
        var initial = world.Observe();
        if ((long)initial.Tick + hours + 24 >= int.MaxValue) throw new ArgumentOutOfRangeException(nameof(hours));
        WriteCache(initial);
        store.Record(ClockMode.Running);
        for (int i = 0; i < hours; i++)
        {
            world.Advance();
            store.Save(world.Observe());
        }
        store.Record(ClockMode.Suspended);
        Console.WriteLine($"Extended hour {initial.Tick} by {hours} saved hours and two clock inputs.");
        return;
    }
    var clock = new ValleyClock(world, null, clockMode);
    var state = clock.Published;
    var update = new MapFeed().Read(clock.Recent(), clock.RecentTag, null, null);
    using var map = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(update, MapFeed.Options));
    if (map.RootElement.GetProperty("world").GetProperty("tick").GetInt32() != state.Tick ||
        map.RootElement.GetProperty("people").GetProperty("added").GetArrayLength() != state.People.Length)
        throw new InvalidDataException("Incomplete first map.");
    using var process = Process.GetCurrentProcess();
    Console.WriteLine($"Map: {state.Seed} {state.Rules} hour {state.Tick}, {state.IncidentCount} incidents, " +
        $"{process.PeakWorkingSet64} peak resident B");
    if (cached) Console.WriteLine($"Replayed {replayed} hours; restored clock: {clockMode}.");
    if (mode == "audit") WriteCache(state);

    void WriteCache(Snapshot snapshot)
    {
        var timer = Stopwatch.StartNew();
        Trial.Write(store, snapshot);
        timer.Stop();
        var bytes = new DirectoryInfo(".").EnumerateFiles("*", SearchOption.AllDirectories)
            .Where(f => !f.Name.StartsWith(Trial.Database, StringComparison.Ordinal)).Sum(f => f.Length);
        Console.WriteLine($"Create cache: {timer.Elapsed.TotalMilliseconds:F1} ms, " +
            $"{bytes} extra B including receipt and keys");
    }

    // Keep the comparison out of the timing. Include human-readable accounts,
    // the full ordered prefix and every new incident, even for a paused clock.
    using var hash = SHA256.Create();
    using var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
    JsonSerializer.Serialize(sink, new { clockMode, state });
    for (int i = 1; i <= 24; i++)
    {
        world.Advance();
        if (i is 1 or 24)
        {
            var future = world.Observe();
            JsonSerializer.Serialize(sink, future with { Events = future.IncidentsFrom(state.IncidentCount).ToArray() });
        }
    }
    sink.FlushFinalBlock();
    Console.WriteLine($"Evidence: {Convert.ToHexString(hash.Hash!)}");
}
