# Learning to sow · headless census

`frontier-109` (`--sowing-discovery`) starts with no sowers. At a roofed camp on arable ground, an unmilled portion that expires on the household shelf can leave seeds beside it. A storm must wet them within 48 hours. Look for `FoundSeedling` 4–17 hours after the last wet hour, then follow that resident's `Sowed` entries. `TaughtSowing` and `LearnedSowing` are the two accounts of **one** lesson. The teacher must have harvested an earlier row and be able to show their own tended row.

## The sprout beside the shelf

On seed `9006`, Cora Reed’s camp lost a portion to rot at hour 122. Rain soaked the seeds at 143. At 147 Cora pulled up the sprout and saw where its root began. At 148 she spent a different portion to try growing a row. Two portions remained on the shelf.

After [building Alder Vale](../TECHNICAL.md#run-alder-vale) in Release, run:

```powershell
dotnet run --project src/Firmament.Host -c Release --no-build -- --sowing-discovery --seed 9006 --watch-from 147
```

Open [Cora’s journal](http://127.0.0.1:5080/?person=2) and resume for one hour. For a lesson at another camp, start the same seed with `--watch-from 328` and open [Finn Reed’s journal](http://127.0.0.1:5080/?person=6). Ena Reed had already harvested a row of her own. She showed Finn where she sowed the next one at hour 299 and tended it at 303.

Knowledge stays with the person. A farmer can die before teaching anyone. A new sprout can start the process again. People can still pick a crop they did not sow or settle near wild fruit. Planting a household row, a town field, clover or an orchard requires a discovery or a lesson.

## What changed over forty years?

Every one of the ten villages sowed a household row within the first two years. In all ten, someone learned from a neighbour and went on to harvest a row of their own. Both counts exceeded the target of eight villages: a first row within ten years and a pupil harvesting within forty. The study checked the actor’s prior knowledge at every planting.

**The discovery came with a survival cost in these histories.** Hunger took a larger share of living hours in nine of ten pairs. Recorded starvation deaths rose from 1,493 to 1,783. The difference varied by seed: 106 more deaths on `9008`, 35 fewer on `9006`. The histories diverge after the first different choice, so they cannot isolate the contribution of fewer orchards, delayed sowing or changes in where people settled.

Each arrow compares `frontier-108` → `frontier-109` through hour 26,880. The first row and pupil columns show `109` alone. Hunger is the share of living person-hours spent at or above 40. The pooled row weights each hour equally.

| Seed | First row (hour) | Pupils harvesting / taught | Living | Starved | Hungry |
|---|---:|---:|---:|---:|---:|
| 9001 | 484 | 39 / 189 | 627 → 617 | 193 → 188 | 3.491% → 3.774% |
| 9002 | 148 | 15 / 67 | 474 → 336 | 181 → 269 | 2.997% → 3.278% |
| 9003 | 124 | 14 / 65 | 462 → 434 | 108 → 92 | 5.358% → 5.899% |
| 9004 | 148 | 19 / 76 | 396 → 426 | 95 → 71 | 4.165% → 4.261% |
| 9005 | 892 | 35 / 140 | 402 → 340 | 246 → 271 | 3.094% → 3.768% |
| 9006 | 148 | 24 / 97 | 481 → 463 | 139 → 104 | 2.405% → 2.784% |
| 9007 | 340 | 19 / 85 | 519 → 487 | 113 → 115 | 3.445% → 3.119% |
| 9008 | 340 | 22 / 92 | 458 → 336 | 83 → 189 | 5.729% → 6.220% |
| 9009 | 100 | 27 / 168 | 703 → 625 | 211 → 257 | 2.839% → 3.402% |
| 9010 | 364 | 14 / 59 | 466 → 362 | 124 → 227 | 3.879% → 4.027% |
| **Pooled** | | **228 / 1,038** | **4,988 → 4,426** | **1,493 → 1,783** | **3.676% → 4.000%** |

Across the ten discovery runs, 2,144 residents found sprouts and 376 people taught at least once. Of 1,038 pupils, 228 harvested a row they had sown. Nobody triggered the recorded loss of the last local sower. A [controlled test](../tests/Firmament.Tests/SowingTests.cs) covers a death, a survivor with no inherited knowledge and a later discovery.

People sowed 36,330 → 24,850 household rows from reserves and 24,814 → 14,655 town fields. Orchard plantings fell from 2,950 to 2,102. The final occupied roof count fell from 1,258 to 1,165. Group founding events rose from 51 to 61, while new ports fell from 11 to 4. [All twenty histories](sowing-census.jsonl) include the interim counts.

## Repeat the count

Run the [study](../tests/TimberStudy/Census.cs) at `8f989e0` from the repository root with PowerShell, .NET 10 and one decision worker per world. Each pair starts from identical founders with regrowth, boats and crops enabled. No observer inputs, new ages or saved worlds are involved.

```powershell
$project = 'tests/TimberStudy/TimberStudy.csproj'
dotnet restore $project --locked-mode
dotnet build $project -c Release --no-restore -warnaserror
foreach ($seed in 9001..9010) {
    foreach ($rules in 'frontier-108','frontier-109') {
        dotnet tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll --sowing $rules --seed $seed --years 40
        if ($LASTEXITCODE) { throw "Census failed on $rules seed $seed" }
    }
}
```

Use the last `census` entry in each line. Check `firstRow` against hour 6,720 and `pupilGrowers` against zero in the discovery runs. The first-row measure excludes clover, replants, town fields and orchards.

Only `--sowing` adds these discovery and settlement counters. Under discovery rules it checks every row, replant, town field, clover sowing and orchard planting against the actor's knowledge hour, even if the crop is gone by the next census. `--agriculture` keeps the original [granary study](studies/granary/access.md) format.

## Reading the counters

- `firstFind`, `firstRow` and `firstLesson` are hours, or null if absent. `finds` counts independent discoveries; `teachers` and `pupils` count distinct residents, including those who later died. `pupilGrowers` counts pupils who subsequently picked food from a row they grew themselves, once per pupil. `knowers` is the living count at the census.
- `losses` counts deaths at an active home camp with no other resident who knows how to sow, including residents away from home in that check. `rediscoveries` counts the first new find at the same address after such a loss. It does not count arrivals or lessons, prove that the site stayed ignorant in between, or infer world extinction.
- The [food census](../tests/TimberStudy/Food.cs) counts end-of-hour hunger at 40 or above. Compare `hungryHours / personHours`, `starved`, `living`, `sown`, `replanted`, `sownFields` and `orchards`. All action counts are cumulative. Before discovery rules, the lack of discovery records does not mean people could not sow.
- `occupiedRoofs` counts distinct, covered, unruined camps with a living resident's base. `towns` and `ports` count founding events. `townHomes` uses the [settlement census](../tests/TimberStudy/Settlements.cs) to count populated meeting places, their residents and the largest population at the census.
