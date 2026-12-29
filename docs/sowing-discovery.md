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

## Repeat the count

From the repository root in PowerShell, build the [study](../tests/TimberStudy/Census.cs) once. Each invocation runs one independent disposable world, keeps crops and boats enabled and prints one JSON line. No preview or saved world is needed.

```powershell
$project = 'tests/TimberStudy/TimberStudy.csproj'
dotnet restore $project --locked-mode
dotnet build $project -c Release --no-restore -warnaserror
foreach ($seed in 9001..9010) {
    dotnet run --project $project -c Release --no-build -- --sowing frontier-109 --seed $seed --years 10
    if ($LASTEXITCODE) { throw "Census failed on seed $seed" }
}
```

Use the last `census` entry per seed. The ten-year target is at least eight seeds with `sown > 0` by hour 6,720. This counts the first household rows, not clover, replants, town fields or orchards. For a survival comparison **after frontier-108 is integrated**, run the same seeds for 40 years under each of `frontier-108` and `frontier-109` from the same build. Compare within seeds, not just pooled totals. Record the commit, rules and duration with the results.

Only `--sowing` adds these discovery and settlement counters. Under discovery rules it checks every row, replant, town field, clover sowing and orchard planting against the actor's knowledge hour, even if the crop is gone by the next census. `--agriculture` keeps the original [granary study](studies/granary/access.md) format.

## Reading the counters

- `firstFind`, `firstRow` and `firstLesson` are hours, or null if absent. `finds` counts independent discoveries; `teachers` and `pupils` count distinct residents, including those who later died. `pupilGrowers` counts pupils who subsequently picked food from a row they grew themselves, once per pupil. `knowers` is the living count at the census.
- `losses` counts deaths at an active home camp with no other resident who knows how to sow, including residents away from home in that check. `rediscoveries` counts the first new find at the same address after such a loss. It does not count arrivals or lessons, prove that the site stayed ignorant in between, or infer world extinction.
- The [food census](../tests/TimberStudy/Food.cs) counts end-of-hour hunger at 40 or above. Compare `hungryHours / personHours`, `starved`, `living`, `sown`, `replanted`, `sownFields` and `orchards`. All action counts are cumulative. Before discovery rules, the lack of discovery records does not mean people could not sow.
- `occupiedRoofs` counts distinct, covered, unruined camps with a living resident's base. `towns` and `ports` count founding events. `townHomes` uses the [settlement census](../tests/TimberStudy/Settlements.cs) to count populated meeting places, their residents and the largest population at the census.
