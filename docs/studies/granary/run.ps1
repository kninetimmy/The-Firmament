#Requires -Version 7.4
# Binary native pipes preserve the tar archive. Work only in a fresh subdirectory.
param([Parameter(Mandatory)][string] $Scratch,
      [int[]] $Seeds = @(1432, 2326, 2339),
      [ValidateRange(1, 40320)][int] $Hours = 6720,
      [switch] $Access)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = Join-Path (Resolve-Path -LiteralPath $Scratch) ("granary-" + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $root
Write-Host "Disposable copy: $root"
git -C "$PSScriptRoot/../../.." archive 9f9512051a06d9595a044cb353ed226488248a9b -- global.json Directory.Build.props src/Firmament.Core | tar -xf - -C $root
$core = Join-Path $root 'src/Firmament.Core'
Copy-Item -LiteralPath "$PSScriptRoot/Program.cs", "$PSScriptRoot/Probe.cs" -Destination $core

# Mark the actual branches of SelectDecision in this private copy.
function Insert($name, $before, $after) {
    $file = Join-Path $core "World.$name.cs"
    $source = [IO.File]::ReadAllText($file)
    if ($source.Split([string[]]@($before), [StringSplitOptions]::None).Length -ne 2) { throw "Unexpected $name source: $before" }
    [IO.File]::WriteAllText($file, $source.Replace($before, $after))
}
if ($Access) {
    Insert Decisions 'return Commitment(' 'gate = "commitment"; var choice = Commitment('
    Insert Decisions '?? ChooseAction(person, partner, thirstCost, packers, requests);' '?? ChooseAction(person, partner, thirstCost, packers, requests); InspectMeal(person, guardian); return choice;'
    Insert Decisions 'if (person.Thirst >= Thirsty' 'gate = "water"; if (person.Thirst >= Thirsty'
    Insert Decisions 'if (person.Farming?.PickFirst' 'gate = "crop"; if (person.Farming?.PickFirst'
    Insert Decisions 'if (rules.HasReserves && CanRequest' 'gate = "request"; if (rules.HasReserves && CanRequest'
    Insert Decisions 'if (rules.HasCampStores && CampMealDecision' 'gate = "store"; if (rules.HasCampStores && CampMealDecision'
    Insert Granaries 'if (p.Goal.Since == tick ||' 'gate = "blocked"; if (p.Goal.Since == tick ||'
    Insert Granaries 'int index = GranaryInReach(p.At,' 'gate = "meal"; int index = GranaryInReach(p.At,'
    Insert Granaries 'var portion = bin.Stock[lost++];' 'var portion = bin.Stock[lost++]; InspectLoss(portion);'
    $dried = 'portion with { Food = portion.Food with { DriedAt = tick } }'
    Insert BulkPreservation $dried "TrackDrying(portion, $dried)"
}
dotnet build $core -c Release -p:OutputType=Exe -p:RestoreLockedMode=true "-p:RestoreSources=$root" -warnaserror
foreach ($seed in $Seeds) { dotnet "$core/bin/Release/net10.0/Firmament.Core.dll" $seed $Hours }
