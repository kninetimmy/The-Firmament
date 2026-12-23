using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;

// Each pass starts in a fresh process. Only the parent can choose a source
// world; the workers see a closed disposable copy and a trial-local key ring.
const string prefix = "firmament-recovery-study-";
if (args is ["--worker", "prepare" or "audit" or "reference" or "cache" or "control", var count, ..] &&
    int.TryParse(count, out int appended) && appended >= 0)
{
    var trial = new DirectoryInfo(Environment.CurrentDirectory);
    if (trial.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetTempPath()) ||
        !trial.Name.StartsWith(prefix, StringComparison.Ordinal) || trial.LinkTarget != null)
        throw new IOException("Expected a private recovery study directory.");
    int? viewers = args switch
    {
        [_, _, _] => null,
        [_, "cache", _, var value] when int.TryParse(value, out int n) && n >= 0 => n,
        _ => throw new ArgumentException("Invalid recovery worker arguments.")
    };
    RunWorker(args[1], appended, viewers);
    if (args[1] == "control") Trial.CheckFailures();
    return;
}
int hours = 0;
int observers = 0;
if (args is ["--observers", ..])
{
    if (args.Length < 2 || !int.TryParse(args[1], out observers) || observers < 2)
        throw new ArgumentException("Expected --observers followed by a viewer count of at least two.");
    args = args[2..];
}
int history = 170;
bool generated = args is ["--history", ..];
if (generated)
{
    if (args.Length < 2 || !int.TryParse(args[1], out history) || history < 0)
        throw new ArgumentException("Expected --history followed by a non-negative control age in hours.");
    args = args[2..];
}
bool measureClock = args is ["--clock", ..];
bool extend = args is ["--advance", ..];
if (measureClock) args = args[1..];
if (extend)
{
    if (args.Length < 2 || !int.TryParse(args[1], out hours) || hours < 0)
        throw new ArgumentException("Expected --advance followed by a non-negative number of hours.");
    args = args[2..];
}
if (args.Length > 1 || measureClock && (observers > 0 || generated) || generated && args.Length != 0 ||
    (long)history + hours + Trial.FollowUpHours >= int.MaxValue)
    throw new ArgumentException("Expected [--observers N] [--history HOURS] [--advance HOURS] [closed-world-name] " +
        "or --clock [closed-world-name]. Use --history only on a generated control.");

var directory = Directory.CreateTempSubdirectory(prefix);
try
{
    string path = Path.Combine(directory.FullName, Trial.Database);
    if (args.Length == 0)
    {
        var world = new World(1422, rules: RuleSet.Households);
        var budget = StorageBudget.FromEnvironment(Environment.GetEnvironmentVariable);
        using var archive = Trial.Archive(directory.FullName, budget);
        using var store = new WorldStore(path, create: true) { Archive = archive, Budget = budget };
        store.Initialize(world.Observe(), ClockMode.Paused, legacy: false, weekly: true);
        for (int i = 0; i < history; i++)
        {
            if (i % WorldStore.Week == 0) store.RequireStorage();
            world.Advance();
            store.Save(world);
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
        $"{new FileInfo(path).Length} SQLite B; {Environment.Version} runtime, " +
        $"{Environment.ProcessorCount} processors, {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes} GC budget B");
    if (measureClock)
    {
        ClockTrial.Run(path);
        return;
    }
    if (extend) Run("prepare");
    var audit = Run(extend ? "reference" : "audit");
    if (observers == 0)
    {
        var cached = Run(!extend && args.Length == 0 && history == 170 ? "control" : "cache");
        if (audit != cached) throw new InvalidDataException("Cache changed the world, clock, journal or following hours.");
    }
    else
    {
        foreach (int viewers in new[] { 0, 1, observers })
        {
            string observed = Path.Combine(directory.FullName, Trial.Observed);
            Trial.RequireClosed(path);
            File.Copy(path, observed);
            if (Run("cache", viewers) != audit)
                throw new InvalidDataException($"State or ordered history changed with {viewers} viewers.");
            Trial.RequireClosed(observed);
            File.Delete(observed);
        }
    }
    Console.WriteLine($"Matched state, clock and ordered incidents on open and through the next 48 hours. {audit}");

    string Run(string mode, int? viewers = null)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { assembly.Location, "--worker", mode, hours.ToString() },
            WorkingDirectory = directory.FullName,
            UseShellExecute = false,
            RedirectStandardOutput = true
        };
        if (viewers != null) start.ArgumentList.Add(viewers.Value.ToString());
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

static void RunWorker(string mode, int hours, int? viewers)
{
    string path = viewers == null ? Trial.Database : Trial.Observed;
    Trial.RequireClosed(path);
    var timer = Stopwatch.StartNew();
    var budget = StorageBudget.FromEnvironment(Environment.GetEnvironmentVariable);
    using var archive = Trial.Archive(Environment.CurrentDirectory, budget);
    using var store = new WorldStore(path, create: false) { Archive = archive, Budget = budget };
    bool cached = mode is "cache" or "control";
    var (world, clockMode, replayed) = Trial.Open(store, cached);
    var load = timer.Elapsed;
    if (cached && replayed != hours)
        throw new InvalidDataException($"Expected {hours} replayed hours, got {replayed?.ToString() ?? "full audit"}.");
    if ((long)world.ReadJournal().Tick + (mode == "prepare" ? hours : 0) + Trial.FollowUpHours >= int.MaxValue)
        throw new ArgumentOutOfRangeException(nameof(hours));
    if (mode == "prepare")
    {
        var initial = world.Observe();
        WriteCache(initial);
        store.Record(ClockMode.Running);
        for (int i = 0; i < hours; i++)
        {
            if (i % WorldStore.Week == 0) store.RequireStorage();
            world.Advance();
            store.Save(world);
        }
        store.Record(ClockMode.Suspended);
        Console.WriteLine($"Extended hour {initial.Tick} by {hours} saved hours and two clock inputs.");
        return;
    }
    var clock = new ValleyClock(world, store, clockMode);
    var state = clock.Published;
    var recent = clock.Recent();
    var trails = timer.Elapsed;
    var update = new MapFeed().Read(recent, clock.RecentTag, null, null);
    var payload = JsonSerializer.SerializeToUtf8Bytes(update, MapFeed.Options);
    using var map = JsonDocument.Parse(payload);
    if (map.RootElement.GetProperty("world").GetProperty("tick").GetInt32() != state.Tick ||
        map.RootElement.GetProperty("people").GetProperty("added").GetArrayLength() != state.People.Length)
        throw new InvalidDataException("Incomplete first map.");
    timer.Stop();
    using var process = Process.GetCurrentProcess();
    Console.WriteLine($"Map: {state.Seed} {state.Rules} hour {state.Tick}, {state.IncidentCount} incidents, " +
        $"{process.PeakWorkingSet64} peak resident B, {state.People.Length} people ever, {payload.Length} map B, " +
        $"{store.CacheBytes} cache B, {archive.DiskBytes - archive.Replay.DiskBytes} journal B, " +
        $"{archive.Replay.DiskBytes} replay B, {new FileInfo(path).Length} SQLite B");
    Console.WriteLine($"Load {load:c}; recent {trails - load:c}; map {timer.Elapsed - trails:c}; in-process {timer.Elapsed:c}");
    if (cached) Console.WriteLine($"Replayed {replayed} hours; restored clock: {clockMode}.");
    if (mode == "audit") WriteCache(state);

    void WriteCache(Snapshot snapshot)
    {
        var timer = Stopwatch.StartNew();
        Trial.Write(store, snapshot);
        timer.Stop();
        var bytes = new DirectoryInfo("recovery").EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        Console.WriteLine($"Create cache: {timer.Elapsed.TotalMilliseconds:F1} ms, " +
            $"{bytes} extra B including receipt and keys");
    }

    // Keep the comparison out of the timing. Include human-readable accounts,
    // the full ordered prefix and every new incident, even for a paused clock.
    using var hash = SHA256.Create();
    using var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
    JsonSerializer.Serialize(sink, state with { Events = [] });
    sink.FlushFinalBlock();
    Console.WriteLine($"State without incidents: {Convert.ToHexString(hash.Hash!)}");
    using var evidence = SHA256.Create();
    using var ordered = new CryptoStream(Stream.Null, evidence, CryptoStreamMode.Write);
    JsonSerializer.Serialize(ordered, new { clockMode, state.Tick, state.IncidentCount, State = hash.Hash, recent.Events });
    // Fixed comparison boundaries independent of the host's page layout.
    foreach (var batch in state.IncidentsFrom(0).Chunk(4096))
        JsonSerializer.Serialize(ordered, batch);
    void Record(Snapshot future) =>
        JsonSerializer.Serialize(ordered, future with { Events = future.IncidentsFrom(state.IncidentCount).ToArray() });

    if (viewers != null) ObserverTrial.Run(clock, archive, viewers.Value, Record);
    else
    {
        for (int i = 1; i <= Trial.FollowUpHours; i++)
        {
            world.Advance();
            if (i is 1 or 24 or Trial.FollowUpHours) Record(world.Observe());
        }
    }
    ordered.FlushFinalBlock();
    Console.WriteLine($"Evidence: {Convert.ToHexString(evidence.Hash!)}");
}
