param([int]$Years=4,[string]$Seeds='2339,2326,1432,94832131')
# Only for a fresh disposable git archive of b3e435a.
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if (!(Test-Path -LiteralPath "$PSScriptRoot\src\Firmament.Core\Firmament.Core.csproj")) { throw 'Extract the archive first. See wells.md.' }
Set-Location $PSScriptRoot
if (Test-Path .git) {throw 'Use a disposable archive'}
$src=Join-Path $PSScriptRoot 'src/Firmament.Core'
if (Test-Path "$src/WellsStudy.cs") {throw 'Start with a fresh archive'}
$env:DOTNET_PROCESSOR_COUNT='2'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$cache=(New-Item -ItemType Directory -Path '.localstudy').FullName
foreach($key in 'DOTNET_CLI_HOME','TEMP','TMP','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH','NUGET_SCRATCH','APPDATA','LOCALAPPDATA'){ Set-Item "env:$key" $cache }
function Edit([string]$name,[string]$before,[string]$after) {
    $path=Join-Path $src $name
    $body=[IO.File]::ReadAllText($path).Replace("`r`n","`n")
    $before=$before.Replace("`r`n","`n")
    if ($body.Split($before,[StringSplitOptions]::None).Length -ne 2) {throw "Expected one match in $path"}
    [IO.File]::WriteAllText($path,$body.Replace($before,$after.Replace("`r`n","`n")).Replace("`n","`r`n"))
}
Edit 'World.FoundingTravel.cs' 'if (fresh && ClaimFoundingSite(leader, trek, adults))' @'
bool share = sharing && !fresh && Arable(p.At) && march.DugAtStep != march.Step &&
                    RoadSite(leader, trek) && adults.All(id => Walkable(people[id], 1));
                if ((fresh || share) && ClaimFoundingSite(leader, trek, adults))
'@
Edit 'World.FoundingTravel.cs' 'if (trek.Food is { } packed) p = FinishRation(p, packed);' @'
if (share) NoteShare(p, true);
                    if (trek.Food is { } packed) p = FinishRation(p, packed);
'@
Edit 'World.Caravans.cs' '            return (DigWell(Carry(trip)), null);' @'
        {
            if (sharing && bed && fruit is { Portions: > 1 } && Walkable(p, 0))
            {
                NoteShare(p, false);
                return (Carry(trip with { SeekingBed = true }), fruit.PatchId);
            }
            return (DigWell(Carry(trip)), null);
        }
'@
Edit 'World.Wells.cs' '        var site = p.At;' @'
        if (p.Thirst >= Thirsty - 4) urgentDigs++;
        if (p.Crossing != null) landingDigs++;
        var site = p.At;
'@
Edit 'Firmament.Core.csproj' '<ItemGroup>' '<PropertyGroup><OutputType>Exe</OutputType></PropertyGroup><ItemGroup>'
Copy-Item WellsStudy.cs "$src/WellsStudy.cs"
dotnet restore "$src/Firmament.Core.csproj" --locked-mode -s $cache
dotnet build "$src/Firmament.Core.csproj" -c Release --no-restore --disable-build-servers -m:1 -warnaserror
dotnet "$src/bin/Release/net10.0/Firmament.Core.dll" $Years $Seeds
