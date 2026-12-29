#:project ../src/Firmament.Host/Firmament.Host.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;

const int year = Frontier.HoursPerYear;
if (args is ["recovery"] or ["recovery", _])
{
    await MeasureRecovery(args.Length == 2 ? args[1] : null);
    return;
}
int[] checkpoints = args switch
{
    [] => [year, 5 * year, 10 * year],
    ["smoke"] => [24, 48],
    _ => throw new ArgumentException("Expected no arguments, 'smoke' or 'recovery [closed-world-name]'.")
};

var world = new World(1422, regrowth: true, rules: RuleSet.Households);
var directory = Directory.CreateTempSubdirectory("firmament-growth-");
string path = Path.Combine(directory.FullName, "valley.sqlite3");
try
{
    using (var store = new WorldStore(path, create: true))
    {
        store.Initialize(world.Observe(), ClockMode.Running);
        SaveThrough(world, store, checkpoints[0]);
    }

    for (int i = 0; i < checkpoints.Length; i++)
    {
        // Sample the original world after SQLite closes and before replay creates a second world.
        long managed = GC.GetTotalMemory(forceFullCollection: true);
        long bytes = new FileInfo(path).Length;
        long start = Stopwatch.GetTimestamp();
        using var reopened = new WorldStore(path, create: false);
        VerifyAndReport(reopened, start, managed, bytes);
        if (i + 1 < checkpoints.Length) SaveThrough(world, reopened, checkpoints[i + 1]);
    }
}
finally
{
    foreach (string suffix in new[] { "", "-wal", "-shm", "-journal" }) File.Delete(path + suffix);
    directory.Delete();
}

static void SaveThrough(World world, WorldStore store, int through)
{
    for (int hour = world.ReadJournal().Tick; hour < through; hour++)
    {
        world.Advance();
        store.Save(world.Observe());
    }
}

void VerifyAndReport(WorldStore store, long start, long managed, long bytes)
{
    var (restored, mode) = store.Load();
    var elapsed = Stopwatch.GetElapsedTime(start);
    var expected = world.Observe();
    var actual = restored.Observe();
    if (mode != ClockMode.Running || !expected.Events.SequenceEqual(actual.Events) ||
        JsonSerializer.Serialize(expected with { Events = [] }) != JsonSerializer.Serialize(actual with { Events = [] }))
        throw new InvalidDataException($"Reopened world, history or clock differs at hour {expected.Tick}.");

    int living = expected.People.Count(p => p.Goal.Code is not (Act.Died or Act.Starved));
    Console.WriteLine($"{expected.Seed} {expected.Rules} regrowth on, hour {expected.Tick}: {living} living, " +
        $"{managed} managed B, {bytes} SQLite B, {expected.Events.Count} events, reopen {elapsed.TotalMilliseconds:F1} ms");
}

// Use a fresh host so its peak working set excludes fixture creation and earlier trials.
static async Task MeasureRecovery(string? source)
{
    string name = $"recovery-{Guid.NewGuid():N}";
    string path = WorldStore.NamedPath(name, create: true);
    string[] sidecars = ["-journal", "-wal", "-shm"];
    bool created = false;
    try
    {
        if (source == null)
        {
            var control = new World(1422, rules: RuleSet.Households);
            using var store = new WorldStore(path, create: true);
            created = true;
            store.Initialize(control.Observe(), ClockMode.Paused);
            SaveThrough(control, store, 48);
        }
        else
        {
            string original = WorldStore.NamedPath(source, create: false);
            using var input = File.Open(original, FileMode.Open, FileAccess.Read, FileShare.None);
            if (sidecars.Any(s => File.Exists(original + s)))
                throw new IOException("Use a closed save without SQLite sidecars.");
            using var copy = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true;
            input.CopyTo(copy);
        }

        var host = typeof(WorldStore).Assembly;
        var build = host.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var revision = File.ReadAllText(Path.ChangeExtension(host.Location, ".revision")).Trim();
        Console.WriteLine($"Host {build} (source {revision}), {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, " +
            $"{RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} logical CPUs, {new FileInfo(path).Length} SQLite B");
        await OpenMap(host.Location, name);
    }
    finally
    {
        if (created)
        {
            foreach (var suffix in sidecars) File.Delete(path + suffix);
            File.Delete(path);
            // Opening a copy with background checkpoints rebuilds them in a folder of its own.
            string folder = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(path))!, "Keyframes", Path.GetFileNameWithoutExtension(path));
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}

static async Task OpenMap(string assembly, string name)
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var start = new ProcessStartInfo("dotnet")
    {
        ArgumentList = { assembly, "--open", name, "--paused", "--port", port.ToString() },
        WorkingDirectory = Path.GetFullPath("src/Firmament.Host"),
        RedirectStandardError = true,
        UseShellExecute = false
    };
    using var client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        BaseAddress = new Uri($"http://127.0.0.1:{port}/")
    };
    var timer = Stopwatch.StartNew();
    using var process = Process.Start(start) ?? throw new IOException("Could not start the recovery host.");
    try
    {
        while (true)
        {
            var line = await process.StandardError.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(2))
                ?? throw new IOException("Host exited before serving the recovered world.");
            Console.WriteLine(line);
            if (line.StartsWith("Observer ready:", StringComparison.Ordinal)) break;
        }
        var ready = timer.Elapsed;
        using var map = JsonDocument.Parse(await client.GetByteArrayAsync("api/map"));
        var frame = map.RootElement;
        var update = frame.GetProperty("update");
        if (frame.GetProperty("saveName").GetString() != name || !frame.GetProperty("paused").GetBoolean() ||
            frame.GetProperty("failure").ValueKind != JsonValueKind.Null ||
            update.GetProperty("from").ValueKind != JsonValueKind.Null ||
            update.GetProperty("people").GetProperty("added").GetArrayLength() == 0 ||
            update.GetProperty("detail").ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Expected a complete paused map of the disposable world.");
        timer.Stop();
        process.Refresh();
        Console.WriteLine($"First verified map at hour {update.GetProperty("world").GetProperty("tick")}: " +
            $"{timer.Elapsed.TotalMilliseconds:F1} ms including {(timer.Elapsed - ready).TotalMilliseconds:F1} ms for map; " +
            $"{process.PeakWorkingSet64} peak resident B");
        client.DefaultRequestHeaders.Add("X-Observer", "clock");
        using var stop = await client.PostAsync("api/suspend", null);
        stop.EnsureSuccessStatusCode();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
        if (process.ExitCode != 0) throw new IOException($"Recovery host exited with {process.ExitCode}.");
    }
    finally
    {
        if (!process.HasExited)
        {
            process.Kill();
            await process.WaitForExitAsync();
        }
    }
}
