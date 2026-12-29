# Run in PowerShell 7 from a checkout containing b3e435a. Use a new directory for each trial.
param([string] $Scratch = 'F:\Firmament\Studies', [int[]] $Seeds = @(1432,2326,2339,94832131))
$ErrorActionPreference = 'Stop'
if (!$Seeds.Count -or ($Seeds | Where-Object {$_ -lt 0})) {throw 'Invalid arguments'}
$root = Join-Path (Resolve-Path -LiteralPath $Scratch) ('workers-' + [guid]::NewGuid())
if (Test-Path -LiteralPath $root) {throw 'Choose an unused output directory'}
New-Item -Type Directory -Path $root | Out-Null
$revision = 'b3e435a43b61f73b24bc62bf22ed1b4b5d39b4d9'
git archive --format=tar -o "$root\source.tar" $revision src/Firmament.Core Directory.Build.props global.json tests/TimberStudy/WorkMoves.cs
if ($LASTEXITCODE) {throw 'Archive failed'}
Push-Location $root
try {
    tar -xf source.tar
    if ($LASTEXITCODE) {throw 'Extraction failed'}
    $env:DOTNET_PROCESSOR_COUNT='2'
    $env:DOTNET_CLI_HOME="$root\.cli"
    $env:TMP=$env:TEMP="$root\.tmp"
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    $env:DOTNET_NOLOGO='1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE='0'
    New-Item -Type Directory .tmp | Out-Null
    $project='src/Firmament.Core'
    $f=(Resolve-Path "$project/World.TownWork.cs").Path
    $s=[IO.File]::ReadAllText($f)
    $find='foreach (var sight in p.Sites!)'
    if ($s.Split($find).Count -ne 2) {throw 'Unexpected search source'}
    [IO.File]::WriteAllText($f, $s.Replace($find,'foreach (var sight in StudyNews(p))'))
    Copy-Item tests/TimberStudy/WorkMoves.cs $project
    Copy-Item "$PSScriptRoot/Study.cs" $project
    dotnet restore $project --locked-mode --source "$root\.tmp" --disable-build-servers
    if ($LASTEXITCODE) {throw 'Restore failed'}
    dotnet build $project -c Release -p:OutputType=Exe --no-restore --disable-build-servers -warnaserror
    if ($LASTEXITCODE) {throw 'Build failed'}
    dotnet "$project/bin/Release/net10.0/Firmament.Core.dll" 5 @Seeds > workers.jsonl
    if ($LASTEXITCODE) {throw 'Study failed'}
    $lines = @(Get-Content workers.jsonl)
    if ($lines.Count -ne 2*$Seeds.Count) {throw 'Missing pair'}
    $expected = Join-Path $PSScriptRoot 'workers.jsonl'
    foreach ($line in $lines) {
        $row = $line | ConvertFrom-Json
        $e = $row.employment
        if ($row.tick -ne 3360 -or $row.maxDirect -gt 1 -or $row.maxAge -gt 46 -or
            $e.moves -ne $row.paid.Count -or $e.paidAgain -ne @($row.paid | Where-Object Repeat).Count -or
            $e.beyond24 -ne @($row.paid | Where-Object Change -gt 24).Count -or
            $e.heldYear -ne @($row.paid | Where-Object Stayed).Count -or
            $e.observedYear -ne @($row.paid | Where-Object {$null -ne $_.Stayed}).Count) {throw 'Inconsistent counts'}
        if ((Test-Path $expected) -and $row.seed -in @(1432,2326,2339,94832131) -and
            $line -cnotin (Get-Content $expected)) {throw "Reference mismatch: $($row.seed), relay=$($row.relay)"}
    }
    Write-Output "Verified $($lines.Count) histories in $root\workers.jsonl"
} finally { Pop-Location }
