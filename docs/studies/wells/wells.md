# Would walking to a known well spare another dig?

**Keep the existing rule.** Four paired histories ended with 242 wells in each arm. There was one fewer close pair in aggregate. Time spent thirsty increased in every history where anyone changed their mind.

| Seed | Decisions changed¹ | Wells | Pairs within 4 | Thirst ≥48 | Failed / landed | Group sites occupied / founded |
|---|---:|---:|---:|---:|---:|---:|
| 2339 | 2 | 107 → 102 | 42 → 40 | 9.87% → 9.99% | 0/0 → 0/0 | 1/1 → 1/2 |
| 2326 | 2 | 26 → 28 | 4 → 5 | 9.69% → 9.90% | 0/0 → 0/0 | 3/3 → 1/1 |
| 1432 | 0 | 67 → 67 | 22 → 22 | 9.58% → 9.58% | 1/1 → 1/1 | 1/1 → 1/1 |
| 94832131 | 1 | 42 → 45 | 10 → 10 | 14.03% → 14.42% | 1/1 → 1/1 | 0/0 → 0/0 |
| **Pooled** | **5** | **242 → 242** | **78 → 77** | **10.92% → 11.12%** | **2/2 → 2/2** | **5/5 → 3/4** |

Arrows run from the standard `frontier-101` decisions to the experimental decisions in the same build. ¹ Counts decisions to forgo digging in the candidate; later opportunities can differ between histories. All five involved caravans. All five were observed seeking water and drinking away from the adopted bed within 48 hours; four plans led to a known well, one to a bank. No founding party used the alternative. On 1432 every measured outcome matched.

- **Clustering:** Snapshot pairs count each unordered pair of wells once using wrapped Manhattan distance. Pairs within two steps fell from 29 to 28. Wells with another within four fell from 118 to 112. This distance measures proximity; the decision itself requires a walkable route.
- **Thirst:** End-of-hour observations of living residents: 354,371/3,244,435 → 360,633/3,242,979 at or above 48. At the cap of 100: 20,605 → 23,561 (0.64% → 0.73%). Living population: 1,332 → 1,320. Hunger deaths: 105 → 132. Thirst is not a recorded cause of death.
- **Landings:** Count a non-supply crew once via its leader at landfall. Both landings in each arm failed to found a port, one for lack of water. None were pending. Two landings offer little evidence about safety. Across all contexts, attempted digs at thirst ≥44 remained possible (16 → 21).
- **Settlements:** Count distinct `FoundedTown` addresses occupied at H2688 by a living resident's base, or home if without a base. This includes resettlement. The group sample is small. Across all distinct beds first adopted with a full year of follow-up, 453/598 (75.75%) → 461/612 (75.33%) were occupied exactly 672 hours after first adoption. This broader measure was nearly flat.

Dry attempts fell 169 → 109, across 57 → 53 distinct sites. Seed 2326 accounts for the drop (81 attempts at eight sites → 19 at ten). Repeated attempts can dominate the total.

## What a builder actually did

On 2339, Esme Ash knew a well two steps from a possible bed at H201. Under existing rules Esme dug at H202, settled at H205 and drank there at H215 at thirst 48. With sharing, Esme ate at H202 and settled at H203. By H215 the walk from Esme’s current position took four steps. Esme drank there at H219 at thirst 60. A safe distance from the bed did not guarantee a short trip later.

**Controls, separate from the census:** Replaying H201 without Esme's well memories left the nearest known water 109 steps away. Esme dug at H202. With the well remembered, thirst set to 44 and skins emptied, Esme also dug. On seed 1422 two staged shore inspections in each arm produced the same outcomes: a dry dig and a turn back for lack of water, or a successful dig and a food survey. These checks exercise the shore decision only. See `controls.txt`.

## Procedure

`b3e435a43b61f73b24bc62bf22ed1b4b5d39b4d9`, `RuleSet.SettlementStreets` (101), normal regrowth, identical founders per seed, no inputs, one decision worker, `DOTNET_PROCESSOR_COUNT=2`, serial `World.Advance()` through 2,688 hours (four years). No saved world or observer. Eight disposable runs. Repeating all eight with the additional dry-site and one-year occupancy counts reproduced every original measurement. The baseline uses the existing decisions with passive counters.

At a dry settlement site with at least two visible portions, a caravan may try the normal meal claim before settling, or a founding party may claim its bed, when each deciding adult independently knows a `WaterRoute` of 1–4 steps. The check budgets five thirst per hour (hottest terrain in summer) for the route plus two hours, plus the current hour for party members read before needs rise. Projected thirst must stay below 44. Drinking still takes ordinary movement and time. Solo builders already check for nearby water. Shore inspection, resupply-only digs and urgent digging retain their original paths. No knowledge of hidden wells, digging success or remote stock enters the choice.

Reproduce in PowerShell with .NET 10 (tested SDK 10.0.116). From the repository root in PowerShell 7:

```powershell
$evidence = (Resolve-Path docs/studies/wells).Path
$d = (New-Item -ItemType Directory -Path (Join-Path F:\Firmament\Studies ([guid]::NewGuid()))).FullName
git archive --format=tar --output="$d/core.tar" b3e435a Directory.Build.props global.json src/Firmament.Core
tar -xf "$d/core.tar" -C $d
Copy-Item "$evidence/run.ps1","$evidence/WellsStudy.cs" $d
pwsh -NoProfile -File "$d/run.ps1"
$env:DOTNET_PROCESSOR_COUNT = '2'
dotnet "$d/src/Firmament.Core/bin/Release/net10.0/Firmament.Core.dll" 0 controls
```

`run.ps1` patches only the disposable archive and prints CSV after the build. `paired.csv` contains the measurements. These short, diverging histories cannot establish long-term survival or attribute later deaths to particular walks.
