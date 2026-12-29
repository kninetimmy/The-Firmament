param([string[]]$Pairs = @('65795824:9408','2339:9408','73165888:9408'))
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath "$PSScriptRoot\src\Firmament.Core\Firmament.Core.csproj")) { throw 'Extract the archive first. See streets.md.' }
if (Test-Path -LiteralPath "$PSScriptRoot\.git") { throw 'Use a fresh git archive outside the checkout.' }
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_HOME = "$PSScriptRoot\.cli"
$env:TEMP = $env:TMP = "$PSScriptRoot\.tmp"
$env:NUGET_PACKAGES = "$PSScriptRoot\.nuget"
$env:NUGET_HTTP_CACHE_PATH = "$PSScriptRoot\.cache"
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
[void][IO.Directory]::CreateDirectory($env:TEMP)
[void][IO.Directory]::CreateDirectory($env:NUGET_PACKAGES)
$core = "$PSScriptRoot\src\Firmament.Core"
function Edit([string]$name, [string]$from, [string]$to) {
    $path = Join-Path $core $name
    $text = [IO.File]::ReadAllText($path)
    if ($text.Split([string[]]@($from), [StringSplitOptions]::None).Length -ne 2) { throw "Unexpected source: $name" }
    [IO.File]::WriteAllText($path, $text.Replace($from, $to))
}
if (!(Test-Path "$core\Probe.cs")) {
    Edit World.Families.cs 'int earlier = births?.Children.Count ?? 0;' "through = best?.Rank.Room == PlotRoom.ThroughRoute;`n            int earlier = births?.Children.Count ?? 0;"
    Edit World.Families.cs 'if (NewChild(p, tick, site, births) is not { } birth)' 'if (NewChild(p, tick, site, births) is not { } birth || Defer(p))'
    Edit World.StreetAccess.cs 'if (passage.Extra == 0) return next;' "CountStep(passage);`n        if (passage.Extra == 0) return next;"
    Copy-Item "$PSScriptRoot\Probe.cs" "$core\Probe.cs"
}
dotnet build "$core\Firmament.Core.csproj" -c Release -p:OutputType=Exe -p:RestoreLockedMode=true -p:RestoreSources="$env:NUGET_PACKAGES" -p:UseSharedCompilation=false --disable-build-servers -m:1 -warnaserror | Out-Host
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet "$core\bin\Release\net10.0\Firmament.Core.dll" @Pairs
if ($LASTEXITCODE) { throw 'Run failed' }
