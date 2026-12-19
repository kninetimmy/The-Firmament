#:project ../src/Firmament.Host/Firmament.Host.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;
using Firmament.Host;

// Reproduce with: dotnet run -c Release --file tests/MeasureRecent.cs
// Use separate copies for the two clock implementations so the file app cannot reuse its build.
const int seed = 1551;
const int historyHours = 3 * Frontier.HoursPerYear;
const int warmupHours = 24;
const int measuredHours = 168;
var world = new World(seed, rules: RuleSet.CaregiverTrade);
for (int i = 0; i < historyHours; i++) world.Advance();
var clock = new ValleyClock(world, null, ClockMode.Running);
_ = clock.Recent();
for (int i = 0; i < warmupHours; i++)
{
    clock.Advance();
    _ = clock.Recent();
}

var first = clock.Published;
using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
long projectionTicks = 0;
long allocated = 0;
for (int i = 0; i < measuredHours; i++)
{
    clock.Advance();
    long bytesBefore = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    var view = clock.Recent();
    projectionTicks += Stopwatch.GetTimestamp() - start;
    allocated += GC.GetAllocatedBytesForCurrentThread() - bytesBefore;

    var expected = ValleyClock.Recent(clock.Published);
    if (!view.Events.SequenceEqual(expected.Events))
        throw new InvalidDataException($"Ordered incident trail differs at hour {view.Tick}.");
    digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(view, JsonSerializerOptions.Web));
}

var last = clock.Published;
int living = last.People.Count(p => p.Goal.Code is not (Act.Died or Act.Starved));
Console.WriteLine($"Seed {seed}, {last.Rules}, H{first.Tick + 1}–{last.Tick}: " +
    $"{living} living, {last.People.Length} people ever, {first.Events.Count} → {last.Events.Count} incidents");
Console.WriteLine($"{measuredHours} live projections: {Stopwatch.GetElapsedTime(0, projectionTicks).TotalMilliseconds:F2} ms, " +
    $"{allocated:N0} B; all ordered trails equal to static; snapshots SHA-256 {Convert.ToHexString(digest.GetHashAndReset())}");
