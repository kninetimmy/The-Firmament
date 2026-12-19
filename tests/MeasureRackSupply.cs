#:project ../src/Firmament.Core/Firmament.Core.csproj
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

using System.Reflection;
using Firmament.Core;

// A one-pole loss just before unloading. Neither world is saved.
const int yara = 113, broken = 1341, delivery = 3559, end = 6720;
Cell site = new(29198, 627), tree = new(29192, 628);
var original = new World(2175, rules: RuleSet.DryingRacks);
AdvanceTo(original, broken);
var camp = original.Observe().Camps!.Single(c => c.Site == site);
if (camp.Rack != null || camp.Woodpile is not { Length: 2 } poles ||
    !original.ReadJournal().Events.Any(e => e.Tick == broken && e.CampSite == site && e.Code == Act.LostRack))
    throw new InvalidDataException("Expected the H1341 break with two stocked poles.");

AdvanceTo(original, delivery - 1);
var before = original.Observe();
foreach (var pole in poles)
{
    var roof = before.Events.Single(e => e.Tick > broken && e.CampSite == site &&
        e.Code == Act.Renewed && e.Tree == pole.Tree);
    Console.WriteLine($"{before.People[pole.SupplierId].Name} stored H{pole.StoredAt}: H{roof.Tick} {roof.Detail}");
}

var withheld = World.Restore(before);
var people = (Person[])typeof(World).GetField("people", BindingFlags.NonPublic | BindingFlags.Instance)!
    .GetValue(withheld)!;
var carrier = people[yara];
if (carrier.At != site || carrier.Base?.Site != site || carrier.TimberFrom != tree ||
    before.Fellings!.Last(f => f.Site == tree) != new Felling(tree, 3546, yara))
    throw new InvalidDataException("Expected Yara at the bare frame with the pole she cut at H3546.");
people[yara] = carrier with { TimberFrom = null };

foreach (var world in new[] { original, withheld })
{
    AdvanceTo(world, delivery);
    var journal = world.ReadJournal().Events;
    var next = journal.Skip(before.Events.Count).Single(e => e.PersonId == yara &&
        e.Code is Act.Supply or Act.SeekWood);
    if (world == original ? next.Code != Act.Supply || next.Tree != tree : next.Code != Act.SeekWood)
        throw new InvalidDataException("Expected Yara to deliver the pole or resume searching at H3559.");

    AdvanceTo(world, end);
    var final = world.Observe();
    var local = final.Events.Where(e => e.CampSite == site && e.Tick > broken).ToArray();
    var after = local.Where(e => e.Tick >= delivery).ToArray();
    bool Hand(Incident e) => e.Code == Act.PreservedStock && e.DryingJob!.Batch == null;
    string First(Func<Incident, bool> match) => after.FirstOrDefault(match) is { } e
        ? $"{final.People[e.PersonId].Name} H{e.Tick}" : "none";
    Console.WriteLine($"H{delivery}: {next.Detail} Through H{end}: {final.Events.Count} events.");
    Console.WriteLine($"Since H{broken}: {local.Count(e => e.Code == Act.StoredPole)} poles stored, " +
        $"{local.Count(e => e.Code == Act.BuiltRack)} replacements, {local.Count(Hand)} hand-dried batches, " +
        $"{local.Count(e => e.Code == Act.PreservedStock && e.DryingJob!.Batch != null)} double loads.");
    Console.WriteLine($"From H{delivery}: roof {First(e => e.Code == Act.LaidRoof)}, hand drying {First(Hand)}, " +
        $"first departure {First(e => e.Code == Act.SoughtRoom)}, " +
        $"{after.Count(e => e.Code is Act.CampMeal or Act.CampShare)} camp meals.");
}

static void AdvanceTo(World world, int hour)
{
    for (int i = world.ReadJournal().Tick; i < hour; i++) world.Advance();
}
