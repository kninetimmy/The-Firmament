#:project ../src/Firmament.Host/Firmament.Host.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Diagnostics;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;

const int year = Frontier.HoursPerYear;
int[] checkpoints = args switch
{
    [] => [year, 5 * year, 10 * year],
    ["smoke"] => [24, 48],
    _ => throw new ArgumentException("Expected no arguments or 'smoke'.")
};

var world = new World(1422, regrowth: true, rules: RuleSet.Households);
var directory = Directory.CreateTempSubdirectory("firmament-growth-");
string path = Path.Combine(directory.FullName, "valley.sqlite3");
try
{
    using (var store = new WorldStore(path, create: true))
    {
        store.Initialize(world.Observe(), ClockMode.Running);
        SaveThrough(store, checkpoints[0]);
    }

    for (int i = 0; i < checkpoints.Length; i++)
    {
        // Sample the original world after SQLite closes and before replay creates a second world.
        long managed = GC.GetTotalMemory(forceFullCollection: true);
        long bytes = new FileInfo(path).Length;
        long start = Stopwatch.GetTimestamp();
        using var reopened = new WorldStore(path, create: false);
        VerifyAndReport(reopened, start, managed, bytes);
        if (i + 1 < checkpoints.Length) SaveThrough(reopened, checkpoints[i + 1]);
    }
}
finally
{
    foreach (string suffix in new[] { "", "-wal", "-shm", "-journal" }) File.Delete(path + suffix);
    directory.Delete();
}

void SaveThrough(WorldStore store, int through)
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
