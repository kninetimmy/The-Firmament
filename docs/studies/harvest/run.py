"""From a fresh folder holding this file and Probe.cs, pass the path to a local Git repository."""
from pathlib import Path
import os
import subprocess as sp
import sys

if len(sys.argv) != 2:
    raise SystemExit('Usage: python run.py PATH_TO_REPOSITORY')

root = Path(__file__).resolve().parent
work = root / 'work'
core = work / 'src/Firmament.Core'
sha = 'b3e435a43b61f73b24bc62bf22ed1b4b5d39b4d9'
if (root / 'evidence.jsonl').exists():
    raise FileExistsError("Copy the scripts into a fresh directory. See harvest.md.")
work.mkdir()
with sp.Popen(['git','-C',str(Path(sys.argv[1]).resolve()),'archive','--format=tar',sha,
               'Directory.Build.props','global.json','src/Firmament.Core','tests/TimberStudy/Settlements.cs'],
              stdout=sp.PIPE) as git:
    sp.run(['tar','-xf','-','-C',work],stdin=git.stdout,check=True)
    if git.wait():
        raise RuntimeError("Cannot export the reference revision")

def change(file, before, after):
    path = core/('World.'+file+'.cs' if file else 'World.cs')
    text = path.read_text(encoding='utf-8')
    if text.count(before) != 1:
        raise ValueError(f"Expected one match for {before!r} in {path}")
    path.write_text(text.replace(before, after), encoding='utf-8')

change('', 'if (rules.HasGranaries) ArrangeGranaries', 'if (arm is "share" or "market") Deliver(partners!);\n        if (rules.HasGranaries) ArrangeGranaries')
change('Decisions', 'if (rules.HasTownWork && SeekTownWork', '''if (arm == "grow" && (person.Farming != null || person.Pursuit?.Provisioning is { Proven: true } ||
            FindCamp(person.At)?.Field?.GrowerId == person.Id) && FarmDecision(person, packers) is { } job)
            return new(() => { priority++; return job(); });
        if (rules.HasTownWork && SeekTownWork''')
change('Farming','if (rules.HasFertility) camp = DepleteSoil','ripe += field.Yield;\n                if (rules.HasFertility) camp = DepleteSoil')
change('Farming','var grower = people[field.GrowerId];','unpicked += field.Portions; if (spoiled) expired += field.Portions;\n        var grower = people[field.GrowerId];')
change('Farmland','Record(people[field.GrowerId], Act.LostField','unpicked += field.Portions; if (loss.Contains("spoiled unpicked")) expired += field.Portions;\n                    Record(people[field.GrowerId], Act.LostField')
change('Farmland','fields = fields.SetItem(n, field with { Portions = field.Yield });','{ ripe += field.Yield; fields = fields.SetItem(n, field with { Portions = field.Yield }); }')
change('Farming','return (LearnFromHarvest(eater, camp, field), null);','Trace(p, eater, camp.Site, field.GrowerId, field.SownAt, field.RipeAt, null, "row");\n            return (LearnFromHarvest(eater, camp, field), null);')
change('Farmland','return share ? SetGoal(fed, Act.SavedShare','Trace(p, fed, field.Site, field.GrowerId, field.SownAt, field.RipeAt, null, "field");\n        return share ? SetGoal(fed, Act.SavedShare')
change('Reserves','var portion = stock[lost++];','var portion = stock[lost++]; Loss(portion);')
change('Granaries','var portion = bin.Stock[lost++];','var portion = bin.Stock[lost++]; Loss(portion);')
change('Granaries','return share ? SetGoal(fed, Act.CampShare','StoredMeal(p, fed, portion.Food, "bin");\n        return share ? SetGoal(fed, Act.CampShare')
change('CampStores','private Person EatPortion(Person p, Camp camp, CampPortion portion)','''private Person EatPortion(Person p, Camp camp, CampPortion portion)
    {
        var fed = EatObservedPortion(p, camp, portion);
        StoredMeal(p, fed, portion.Food, "camp");
        return fed;
    }

    private Person EatObservedPortion(Person p, Camp camp, CampPortion portion)''')
# Town plots and caravan food can have no CropSource on the incident.
# Count the actual provision removed by each consuming decision.
change('Farmland', 'var seed = shelf[own];',
       'var seed = shelf[own]; if (FromField(seed.Food)) resown++;')
change('Farming', 'var seedFood = stock[own];',
       'var seedFood = stock[own]; if (FromField(seedFood.Food)) resown++;')
change('Animals', 'if (fodder?.GoatPack != null)',
       'if (FromField(fodder?.Food)) fedHerd++;\n        if (fodder?.GoatPack != null)')
change('FoundingTravel', 'return SetGoal(p with { Hunger = remaining, Trek = trek with { Food = null } },',
       'StoredMeal(p, p with { Hunger = remaining }, ration, "march");\n            return SetGoal(p with { Hunger = remaining, Trek = trek with { Food = null } },')
change('Treks', 'string source = ration.Crop is { } crop ?',
       'StoredMeal(p, fed, ration, "trek");\n            string source = ration.Crop is { } crop ?')
change('FoodStorage','FarmCrop?.RipeAt ??','Delivery?.RipeAt ?? FarmCrop?.RipeAt ??')
study=(work/'tests/TimberStudy/Settlements.cs').read_text(encoding='utf-8')
method=study[study.index('    private object CountTownHomes'):study.index('    // Count each address')]
(core/'Probe.cs').write_text((root/'Probe.cs').read_text(encoding='utf-8').replace('    // HOMES',method), encoding='utf-8')
os.environ.update(DOTNET_PROCESSOR_COUNT='2',DOTNET_CLI_HOME=str(work),NUGET_PACKAGES=str(work/'nuget'),
                  DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
                  DOTNET_GENERATE_ASPNET_CERTIFICATE='false',TEMP=str(work),TMP=str(work),
                  DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER='1')
sp.run(['dotnet','build','-c','Release','--disable-build-servers','-m:1','-p:OutputType=Exe',
        '-p:UseSharedCompilation=false','-p:RestoreLockedMode=true','-warnaserror','-p:RestoreSources='+str(work)],cwd=core,check=True)
with (root/'evidence.jsonl').open('x', encoding='utf-8') as out:
    sp.run(['dotnet','bin/Release/net10.0/Firmament.Core.dll'],cwd=core,stdout=out,check=True)
