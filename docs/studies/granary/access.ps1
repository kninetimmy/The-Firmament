#Requires -Version 7.4
# Add probes to a fresh copy of the current checkout, never to the host or Core.
param([Parameter(Mandatory)][string] $Scratch)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = Join-Path (Resolve-Path -LiteralPath $Scratch) ("access-" + [guid]::NewGuid())
$repo = Resolve-Path "$PSScriptRoot/../../.."
$core = Join-Path $root 'src/Firmament.Core'
$study = Join-Path $root 'tests/TimberStudy'
$null = New-Item -ItemType Directory -Path $root, $core, $study
Copy-Item "$repo/global.json", "$repo/Directory.Build.props" $root
Copy-Item "$repo/src/Firmament.Core/*.cs" $core
Copy-Item "$repo/tests/TimberStudy/*.cs", "$repo/tests/TimberStudy/*.csproj", "$repo/tests/TimberStudy/packages.lock.json" $study
Copy-Item "$PSScriptRoot/Access.cs" $study

function Insert($name, $before, $after) {
    $file = if ($name -eq 'Food') { Join-Path $study 'Food.cs' } else { Join-Path $core "World.$name.cs" }
    $source = [IO.File]::ReadAllText($file)
    if ($source.Split([string[]]@($before), [StringSplitOptions]::None).Length -ne 2) { throw "Unexpected $name source: $before" }
    [IO.File]::WriteAllText($file, $source.Replace($before, $after))
}

# Decide publishes exactly once on the serial path, including already arranged hours.
Insert Decisions 'void PublishObservations()' 'gate = "commitment"; void PublishObservations()'
Insert Decisions 'if (observations != null)' 'InspectMeal(person, guardian); if (observations != null)'
Insert Decisions 'var choice = travel ??' 'gate = "travel"; var choice = travel ??'
Insert Decisions 'if (person.Thirst >= Thirsty' 'gate = "water"; if (person.Thirst >= Thirsty'
Insert Decisions 'if (person.Farming?.PickFirst' 'gate = "cropFirst"; if (person.Farming?.PickFirst'
Insert Decisions 'if (rules.HasReserves && CanRequest' 'gate = "request"; if (rules.HasReserves && CanRequest'
Insert Decisions 'if (rules.HasCampStores && CampMealDecision' 'gate = "camp"; if (rules.HasCampStores && CampMealDecision'
Insert Granaries 'if (!FreeForGranary(p))' 'gate = "blocked"; if (!FreeForGranary(p))'
Insert Granaries 'int index = GranaryInReach(p.At,' 'gate = "checked"; int index = GranaryInReach(p.At,'
Insert FoodTallies 'if (p.Sites == null ||' 'if (gate == "checked") gate = "noWalk"; if (p.Sites == null ||'
Insert FoodTallies 'return () => (SetGoal(p with' 'gate = "walk"; return () => (SetGoal(p with'
Insert Food 'counts[e.Code] = Count(e.Code) + 1;' 'counts[e.Code] = Count(e.Code) + 1; if (e.Code == Act.Refused && readyAt.GetValueOrDefault(e.PersonId) == tick) refused++;'

Insert Granaries 'var portion = shelf[own];' 'var portion = shelf[own]; EnterBin(camps[to].Site, portion);'
Insert Granaries 'var portion = bin.Stock[lost++];' 'var portion = bin.Stock[lost++]; LeaveBin(camp.Site, portion, ruin ? "ruins" : camp.Shelter!.Covered ? "expired" : "roof");'
Insert Granaries 'return (EatFromGranary(p, camp,' 'LeaveBin(camp.Site, bin.Stock[0], "meal"); return (EatFromGranary(p, camp,'
Insert FoundingParties 'var (source, portion) = meals[i];' 'var (source, portion) = meals[i]; LeaveBin(camps[source].Site, portion, "packed");'
$dried = 'portion with { Food = portion.Food with { DriedAt = tick } }'
Insert BulkPreservation $dried "DryInBin(camp.Site, portion, $dried)"
Insert DaughterTowns 'portion with { Food = food }' 'DryInBin(camp.Site, portion, portion with { Food = food })'
Insert Food 'founders, census };' 'founders, census, access = AccessReport(counts) };'

Push-Location $root
try {
    dotnet build $study -c Release -p:RestoreLockedMode=true "-p:RestoreSources=$root" -warnaserror | Out-Host
    Join-Path $study 'bin/Release/net10.0/TimberStudy.dll'
} finally { Pop-Location }
