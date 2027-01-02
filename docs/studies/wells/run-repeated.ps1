param(
    [Parameter(Mandatory)][string]$Scratch,
    [Parameter(Mandatory)][ValidateSet('historical', 'current', 'fetch')][string]$Suite,
    [string]$Seeds = '2339,2326,1432,94832131'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$revision = if ($Suite -eq 'historical') { 'd2a82a413ba92e6cb11b0e9ba8842b5ddb807fcd' } else { 'd0ea590216e440e1d85d83992493ee017a28a62d' }
$root = (New-Item -ItemType Directory -Path (Join-Path $Scratch $Suite)).FullName
git archive --format=tar --output="$root/core.tar" $revision Directory.Build.props global.json src/Firmament.Core
tar -xf "$root/core.tar" -C $root
Set-Location $root

$src = Join-Path $root 'src/Firmament.Core'
function Edit([string]$name, [string]$before, [string]$after) {
    $path = Join-Path $src $name
    $body = [IO.File]::ReadAllText($path)
    if ($body.Split($before, [StringSplitOptions]::None).Length -ne 2) {
        throw "Expected one match for '$before' in $path"
    }
    [IO.File]::WriteAllText($path, $body.Replace($before, $after))
}

Edit 'Firmament.Core.csproj' '<ItemGroup>' '<PropertyGroup><OutputType>Exe</OutputType></PropertyGroup><ItemGroup>'
Edit 'World.Wells.cs' '            UseCamp(site, p.Id, tick, new(p.Id, tick)' "            StudyDug(p);`n            UseCamp(site, p.Id, tick, new(p.Id, tick)"
Edit 'World.WellLifecycle.cs' 'Hole => 5 * 24,' 'Hole => (StudyShoring && StoneAt != null ? StudyShoredDays : 5) * 24,'
Edit 'World.WellLifecycle.cs' '            var kind = silted ?' "            if (!silted) StudyCollapsed(camp);`n            var kind = silted ?"
Edit 'World.WellLifecycle.cs' '        if (p.Base?.Site != p.At || p.Fatigue' "        StudyOffered(p);`n        if (p.Base?.Site != p.At || p.Fatigue"
Edit 'World.WellLifecycle.cs' '        return leaningStem is Cell stem ?' @'
        if (leaningStem == null && studySites[p.At].NoPole == 0) studySites[p.At].NoPole = tick;
        return leaningStem is Cell stem ?
'@
Edit 'World.WellLifecycle.cs' 'h.Until > (long)saved.Tick + 5 * 24' 'h.Until > (long)saved.Tick + (Well.StudyShoring ? Well.StudyShoredDays : 5) * 24'
Copy-Item (Join-Path $PSScriptRoot 'RepeatedWells.cs') (Join-Path $src 'RepeatedWells.cs')

if ($Suite -eq 'fetch') {
    Copy-Item (Join-Path $PSScriptRoot 'FetchWellPoles.cs') (Join-Path $src 'FetchWellPoles.cs')
    Edit 'RepeatedWells.cs' '"base" => false,' '"base" or "fetch" => false,'
    Edit 'RepeatedWells.cs' '        long livingHours' @'
        studyFetch = arm == "fetch";
        using var trace = studyFetch ? OpenFetchTrace() : null;
        long livingHours
'@
    Edit 'RepeatedWells.cs' '            Advance();' @'
            Advance();
            if (trace != null) TraceFetches(trace, before);
'@
    Edit 'World.WellLifecycle.cs' '        StudyOffered(p);' @'
        StudyOffered(p);
        if (studyFetch && fetches.TryGetValue(p.Id, out var trip) && trip.Walking(p, tick - 1))
            return () => (FollowStem(p, trip), null);
'@
    Edit 'World.WellLifecycle.cs' '        return leaningStem is Cell stem ?' @'
        if (studyFetch && leaningStem == null) return FetchPole(p, well);
        return leaningStem is Cell stem ?
'@
}

$env:DOTNET_PROCESSOR_COUNT = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$cache = (New-Item -ItemType Directory -Path '.localstudy').FullName
foreach ($key in 'DOTNET_CLI_HOME','TEMP','TMP','NUGET_PACKAGES','NUGET_HTTP_CACHE_PATH','NUGET_SCRATCH') {
    Set-Item "env:$key" $cache
}
dotnet restore "$src/Firmament.Core.csproj" --locked-mode -s $cache
dotnet build "$src/Firmament.Core.csproj" -c Release --no-restore --disable-build-servers -m:1 -warnaserror
$assembly = "$src/bin/Release/net10.0/Firmament.Core.dll"
if ($Suite -eq 'historical') {
    dotnet $assembly frontier-107 base $Seeds '107-base-digs.csv' > '107-base.csv'
    dotnet $assembly frontier-108 base $Seeds '108-base-digs.csv' > '108-base.csv'
} else {
    dotnet $assembly frontier-126 base $Seeds '126-base-digs.csv' > '126-base.csv'
    $arm = if ($Suite -eq 'fetch') { 'fetch' } else { 'stone' }
    dotnet $assembly frontier-126 $arm $Seeds "126-$arm-digs.csv" > "126-$arm.csv"
}
