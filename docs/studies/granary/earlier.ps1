#Requires -Version 7.4
# Build a pinned, disposable copy. Only Food.cs and its project files come from TimberStudy.
param([Parameter(Mandatory)][string] $Scratch, [string] $Results)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = Join-Path (Resolve-Path -LiteralPath $Scratch) ("earlier-" + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $root
$revision = '959ea36f2db2580a3792ad1d92985d9a231aaa88'
git -C "$PSScriptRoot/../../.." archive $revision -- global.json Directory.Build.props src/Firmament.Core `
    tests/TimberStudy/TimberStudy.csproj tests/TimberStudy/packages.lock.json tests/TimberStudy/Food.cs | tar -xf - -C $root
$study = Join-Path $root 'tests/TimberStudy'
Copy-Item "$PSScriptRoot/Earlier.cs" $study

function ReplaceOnce($file, $before, $after) {
    $source = [IO.File]::ReadAllText($file).Replace("`r`n", "`n")
    $before = $before.Replace("`r`n", "`n")
    if ($source.Split([string[]]@($before), [StringSplitOptions]::None).Length -ne 2) { throw "Unexpected source in $file" }
    [IO.File]::WriteAllText($file, $source.Replace($before, $after))
}

$claim = @'
                requests.Add(person.Id);
                return (person, null);
'@
ReplaceOnce "$root/src/Firmament.Core/World.Decisions.cs" $claim '                return RequestOrEat(person, requests);'
ReplaceOnce "$study/Food.cs" 'founders, census };' 'founders, arm = earlier ? "earlier" : "shipped", earlierMeals, overPot, householdRequests, refused = Count(Act.Refused), final = census[^1] };'

Push-Location $root
try {
    dotnet build $study -c Release -p:RestoreLockedMode=true "-p:RestoreSources=$root" -warnaserror | Out-Host
    $probe = Join-Path $study 'bin/Release/net10.0/TimberStudy.dll'
    dotnet $probe --check
} finally { Pop-Location }

if (!$Results) { return $probe }

# Only completed histories get their final name. Resume in the same directory,
# then emit the fixed seed/arm order rather than worker completion order.
$results = (Resolve-Path -LiteralPath $Results).Path
$cases = foreach ($seed in 9001..9010) {
    foreach ($arm in 'shipped','earlier') { [pscustomobject]@{ seed = $seed; arm = $arm } }
}
$cases | ForEach-Object -ThrottleLimit 5 -Parallel {
    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    $path = Join-Path $using:results "$($_.seed)-$($_.arm).json"
    if (Test-Path -LiteralPath $path) { return }
    $line = dotnet $using:probe $_.arm $_.seed 40
    $row = $line | ConvertFrom-Json
    if ($row.seed -ne $_.seed -or $row.arm -cne $_.arm -or $row.final.year -ne 40) { throw "Unexpected output for $path" }
    $partial = "$path.$([guid]::NewGuid()).partial"
    [IO.File]::WriteAllText($partial, $line)
    [IO.File]::Move($partial, $path)
    Write-Host "Saved $path"
}
foreach ($case in $cases) {
    $path = Join-Path $results "$($case.seed)-$($case.arm).json"
    $line = [IO.File]::ReadAllText($path)
    $row = $line | ConvertFrom-Json
    if ($row.seed -ne $case.seed -or $row.arm -cne $case.arm -or $row.final.year -ne 40 -or
        $row.rules -cne 'frontier-106' -or !$row.rows) { throw "Unexpected history in $path" }
    $line
}
