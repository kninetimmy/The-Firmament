# What if families leave through routes open?

**Keep the current fallback.** In three paired 14-year histories, making a family wait whenever only a remembered through route remained cut detours around buildings from 184.7 to 173.8 per 1,000 steps. Births fell in every world (688 → 601 total). Hunger deaths rose from 247 to 253 despite less time at risk (25.1 → 27.9 per million living person-hours). The share of time spent hungry barely moved, 4.57% → 4.51%. These pooled rates use summed denominators.

**Existing rules → Wait at hour 9,408.** Open sites are a snapshot. Detours are per 1,000 steps; death rates are per million living person-hours.

| Seed | Open sites / through sites | Detours | Births | Time hungry | Hunger deaths | Death rate | Living |
|---|---|---:|---:|---:|---:|---:|---:|
| 65795824 | 337/800 (42.1%) → 408/783 (52.1%) | 194.6 → 177.5 | 176 → 124 | 6.71% → 6.76% | 77 → 94 | 24.8 → 36.0 | 349 → 280 |
| 2339 | 335/907 (36.9%) → 266/817 (32.6%) | 161.8 → 161.0 | 311 → 289 | 2.55% → 2.39% | 63 → 62 | 16.7 → 17.0 | 493 → 472 |
| 73165888 | 298/749 (39.8%) → 329/718 (45.8%) | 196.2 → 182.0 | 201 → 188 | 4.89% → 5.16% | 107 → 97 | 36.0 → 34.4 | 344 → 341 |

Through-route reservations fell from 242 to zero. Of 334 parents turned away, 227 later reserved a different kind of plot. On `65795824` only 46 of 107 did so. At the historical H4357 checkpoint on that seed, open sites rose from 391/659 to 414/673 and births fell from 147 to 92. Hunger deaths fell from 61 to 57 at that point, then the comparison reversed.

**Timing matters.** The first generation born here can become independent only after 8,064 hours of care. In H8065–9408, detours around buildings on `65795824` fell from 260.1 to 181.9 per 1,000 steps, while hunger deaths rose from 10 to 21. On `2339` the broader count including rubble and rings actually grew from 281.2 to 288.0 per 1,000. A reservation alone puts no wall in the road. Population and traffic diverged well before children could build. Relocation and food demand can also change. These three seeds test the consequences of waiting; they cannot isolate how much walking a particular house caused.

## What changed in the experiment

`frontier-101` already ranks clear land above endpoints, and endpoints above through routes. **Wait** uses the existing `NewChild` search, including town alternatives. When the best available plot is `PlotRoom.ThroughRoute`, `WelcomeChildren` takes its usual no-plot branch before committing the birth. The parent relies on remembered road or worn-path edges on at least two sides (`World.HouseholdStreets.cs`), including edges remembered from next door. No new survey, search radius, path knowledge or construction restriction. Families can try again. `deferrals` counts attempts, including retries; `NoFamilyPlot` is logged only during `FamilyHour`.

**Access** is a physical proxy from the named hour's pre-action survey: open cells with road/path links to at least two open neighbors, divided by all cells linked on at least two sides. It can change with traffic, 72-hour path decay and development. It says nothing about who knows a route. **Detours** count actual `TracePassage` steps around a wall, roof or frame per 1,000 eligible steps (one cell, independent walker, no voyage or crossing). The wider `SkirtedPlot` count also includes rubble and low rings. Neither measures extra distance from replanning. **Hunger** counts `Starved` incidents and the share of end-of-hour living person-hours with hunger ≥40. Counts accumulate from founding unless a time interval is given.

## Reproduction

Fresh, regrowing worlds; same seed, founders, rules and hourly order within each pair; baseline first. One decision worker, `DOTNET_PROCESSOR_COUNT=2`, .NET SDK 10.0.116 Release, no host, save, external inputs or replay points. `Probe.cs` checks births and deaths against the roster, excludes through births in Wait, and checks the `65795824` H4357 baseline against the published checkpoint: 900,603 incidents, 336 living, 147 births, 78 through reservations, 61 hunger deaths.

All three baseline H672 living and hunger-death counts match `ROADMAP.md`. A fresh archive repeated all columns for both `73165888` arms at H672 and H1344. `measurements.csv` contains all five checkpoints for both arms (`protect=False` is baseline); subtract H8064 counts from H9408 for the late interval.

From the repository root in PowerShell 7:

```powershell
$study = (Resolve-Path docs/studies/streets).Path
$scratch = Join-Path F:\Firmament\Studies ([guid]::NewGuid())
New-Item -ItemType Directory -Path $scratch -ErrorAction Stop
git archive --format=tar --output="$scratch\core.tar" b3e435a43b61f73b24bc62bf22ed1b4b5d39b4d9 src/Firmament.Core Directory.Build.props global.json
tar -xf "$scratch\core.tar" -C $scratch
Copy-Item "$study\Probe.cs","$study\run.ps1" $scratch
Push-Location $scratch
try { ./run.ps1 | Set-Content repeat.csv } finally { Pop-Location }
Compare-Object (Get-Content "$study\measurements.csv") (Get-Content "$scratch\repeat.csv") -SyncWindow 0
```
