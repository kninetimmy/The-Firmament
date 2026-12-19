using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;

// Both passes start in a fresh process. Only the parent can choose a source
// world; the workers see a closed disposable copy and a trial-local key ring.
const string prefix = "firmament-recovery-study-";
if (args is ["--worker", "audit" or "cache" or "control"])
{
    var trial = new DirectoryInfo(Environment.CurrentDirectory);
    if (trial.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetTempPath()) ||
        !trial.Name.StartsWith(prefix, StringComparison.Ordinal) || trial.LinkTarget != null)
        throw new IOException("Expected a private recovery study directory.");
    RunWorker(args[1]);
    return;
}
if (args.Length > 1) throw new ArgumentException("Expected an optional closed world name.");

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
    var audit = Run("audit");
    var cached = Run(args.Length == 0 ? "control" : "cache");
    if (audit != cached) throw new InvalidDataException("Cache changed the world, clock, journal or next day.");
    Console.WriteLine("Matched state, clock and ordered incidents on open and through the next 24 hours.");

    string Run(string mode)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { assembly.Location, "--worker", mode },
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
                var label = mode == "audit" ? "Audit" : "Cache";
                Console.WriteLine($"{label} to decoded map: {timer.Elapsed.TotalMilliseconds:F1} ms. {line}");
            }
            else if (line.StartsWith("Evidence:", StringComparison.Ordinal)) result = line;
            else Console.WriteLine(line);
        }
        process.WaitForExit();
        if (process.ExitCode != 0 || result == null || timer.IsRunning)
            throw new InvalidDataException($"Incomplete {mode} trial (worker exit {process.ExitCode}).");
        return result;
    }
}
finally
{
    directory.Delete(recursive: true);
}

static void RunWorker(string mode)
{
    var source = mode == "audit" ? Trial.SaveHash() : null;
    var (world, clockMode, hit) = Trial.Open(mode != "audit");
    if (hit != (mode != "audit")) throw new InvalidDataException("Expected an authenticated cache hit.");
    var clock = new ValleyClock(world, null, clockMode);
    var state = clock.Published;
    var update = new MapFeed().Read(clock.Recent(), clock.RecentTag, null, null);
    using var map = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(update, MapFeed.Options));
    if (map.RootElement.GetProperty("world").GetProperty("tick").GetInt32() != state.Tick ||
        map.RootElement.GetProperty("people").GetProperty("added").GetArrayLength() != state.People.Length)
        throw new InvalidDataException("Incomplete first map.");
    using var process = Process.GetCurrentProcess();
    Console.WriteLine($"Map: {state.Seed} {state.Rules} hour {state.Tick}, {state.Events.Count} incidents, " +
        $"{process.PeakWorkingSet64} peak resident B");
    if (source != null)
    {
        var timer = Stopwatch.StartNew();
        Trial.Write(source, state, clockMode);
        timer.Stop();
        var bytes = new DirectoryInfo(".").EnumerateFiles("*", SearchOption.AllDirectories)
            .Where(f => f.Name != Trial.Database).Sum(f => f.Length);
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
            JsonSerializer.Serialize(sink, future with { Events = future.Events.Skip(state.Events.Count).ToArray() });
        }
    }
    sink.FlushFinalBlock();
    Console.WriteLine($"Evidence: {Convert.ToHexString(hash.Hash!)}");
    if (mode == "control") Trial.CheckFailures();
}
