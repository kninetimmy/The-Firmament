#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Firmament.Core;

if (args is not [string scenario, string repeatCount] || !int.TryParse(repeatCount, out int repeats) || repeats < 1)
    throw new ArgumentException("Expected a scenario (ordinary, recent, or scaled) and a positive repeat count.");

var (seed, rules, hours) = scenario switch
{
    "ordinary" => (1407, RuleSet.Camps, 800),
    "recent" => (1421, RuleSet.Tallies, 2400),
    "scaled" => (1407, RuleSet.Camps, 160),
    _ => throw new ArgumentException($"Unknown scenario: {scenario}.")
};

for (int repeat = -2; repeat < repeats; repeat++)
{
    var world = new World(seed, rules: rules);
    if (scenario == "scaled") AddDistantHistory(world);

    GC.Collect(2, GCCollectionMode.Forced, blocking: true);
    long start = GC.GetAllocatedBytesForCurrentThread();
    long timestamp = Stopwatch.GetTimestamp();
    for (int hour = 0; hour < hours; hour++) world.Advance();
    var elapsed = Stopwatch.GetElapsedTime(timestamp);
    long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
    if (repeat < 0) continue;

    var state = world.Observe();
    string digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state)));
    Console.WriteLine($"{scenario} {elapsed.TotalMilliseconds:F1} ms {allocated} B " +
        $"{state.People.Length} people {state.Patches.Length} patches {state.Camps?.Length} camps {state.Events.Count} events {digest}");
}

static void AddDistantHistory(World world)
{
    for (int hour = 0; hour < 200; hour++) world.Advance();

    // Add inert, distant sites to model accumulated history without simulating ages first.
    FieldInfo Field(string name) => typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    var camps = (List<Camp>)Field("camps").GetValue(world)!;
    var patches = (Patch[])Field("patches").GetValue(world)!;
    var people = (Person[])Field("people").GetValue(world)!;
    camps.AddRange(Enumerable.Range(0, 1024).Select(i => new Camp(new(1000 + i, 1000), 0, 1, 1, 1, 48)));
    Field("patches").SetValue(world, patches.Concat(Enumerable.Range(0, 1024).Select(i =>
        new Patch(patches.Length + i, "Old fruit", new(1000 + i, 1001), 0, 2, 0))).ToArray());
    Field("people").SetValue(world, Enumerable.Range(0, 4).SelectMany(group => people.Select(p => p with
    {
        Id = group * people.Length + p.Id
    })).ToArray());
}
