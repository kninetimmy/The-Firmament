# Try the bin before asking at home

**Do not promote this choice.** The share of deposits eaten rose on **10/10** seeds (target ≥8), and total starvation deaths fell **1,284 → 1,281** (target no increase). But hunger fell on only **4/10** seeds (target ≥8), rising on six. Neither ratio tied; no arm had zero deposits. Deaths fell on four seeds, rose on five and tied on `9007`. No other change was tried.

## Forty years on each seed

Values are **shipped / earlier**. Substitutions count trial meals taken instead of requesting household food; the shipped count is always zero. The pooled row weights each proportion by its denominator, not by seed. It does not determine the two seed-count targets.

| Seed | Substitutions | Deposits eaten | Hungry hours | Starved | Shelf losses | Refusals |
|---|---:|---:|---:|---:|---:|---:|
| 9001 | 2,227 | 14.726% / 28.725% | 2.784% / 2.884% | 228 / 222 | 43,344 / 42,204 | 3,439 / 3,556 |
| 9002 | 2,475 | 10.001% / 24.363% | 2.710% / 2.859% | 147 / 124 | 45,362 / 43,472 | 1,089 / 1,344 |
| 9003 | 1,887 | 11.565% / 26.425% | 4.290% / 4.389% | 110 / 114 | 27,920 / 25,039 | 1,095 / 1,787 |
| 9004 | 1,824 | 11.560% / 29.986% | 3.390% / 3.568% | 85 / 140 | 26,975 / 23,587 | 1,249 / 1,153 |
| 9005 | 2,130 | 9.966% / 29.232% | 2.452% / 2.566% | 110 / 111 | 38,485 / 35,644 | 1,254 / 1,016 |
| 9006 | 3,559 | 5.689% / 22.552% | 1.875% / 1.858% | 70 / 59 | 46,266 / 45,450 | 944 / 861 |
| 9007 | 2,713 | 18.553% / 32.805% | 3.001% / 2.889% | 121 / 121 | 27,064 / 28,012 | 1,619 / 1,328 |
| 9008 | 757 | 17.699% / 32.140% | 5.034% / 4.836% | 129 / 142 | 13,601 / 13,497 | 1,207 / 1,828 |
| 9009 | 4,379 | 12.464% / 22.016% | 3.084% / 2.880% | 182 / 120 | 51,571 / 58,381 | 2,068 / 2,263 |
| 9010 | 2,607 | 7.968% / 21.008% | 2.973% / 3.040% | 102 / 128 | 41,617 / 40,119 | 960 / 789 |
| **Pooled** | 24,558 | 10.945% / 25.560% | 3.105% / 3.117% | 1,284 / 1,281 | 362,205 / 355,405 | 14,924 / 15,925 |

**Food ledger.** With the shipped decision, 13,707 bin meals and 2,179 confirmed travelling meals used 15,886 of 145,149 deposits. Six of the 2,185 packed portions were still travelling (three each on `9001` and `9007`). The trial used 38,581 of 150,944 deposits: 35,847 at bins and all 2,734 packed portions on the road. Neither arm lost a travelling portion. Bins still held 492 / 486 portions.

**Displacement.** Bin losses dropped from 128,765 to 111,877. Shelf losses also fell overall, by 6,800, but rose on `9007` (+948) and `9009` (+6,810). Of 24,558 substitutions, one displaced a request for a sealed pot (`9009`). Fewer household requests were queued (408,297 → 384,984), but refusals rose from 3.655% to 4.137% of requests.

**Hunger.** The trial had 2,078 fewer hungry person-hours (3,335,119 → 3,333,041) but also 479,734 fewer living person-hours (107,399,745 → 106,920,011). The pooled hunger share rose. On `9004` alone, hunger deaths rose by 55; on `9009` they fell by 62. More meals from bins did not consistently reduce time spent hungry.

## One change, outside the game

The [access study](access.md) found household requests passing up earlier-expiring granary food. Test just that choice. The [runner](earlier.ps1) exports `959ea36` to scratch. `shipped` uses the usual household request; `earlier` is a private trial based on the same `frontier-106` code, **not** a published ruleset. Each seed starts twice with regrowth, ordinary rows, town fields, boats and orchards, one decision worker, no external inputs and no new ages. No crop-off arms.

The [trial](Earlier.cs) runs inside the existing [request delegate](../../../src/Firmament.Core/World.Decisions.cs). The resident has already passed commitments, thirst, the grower's harvest preference and [CanRequest](../../../src/Firmament.Core/World.Reserves.cs), including remembered refusals. At execution in resident order:

1. Ask the normal [granary meal decision](../../../src/Firmament.Core/World.Granaries.cs) for an eligible action. It checks fatigue, carrying, rest and other restrictions, then looks here before one-step neighbors in normal order. Never search for a better bin.
2. Compare that bin's first portion with the first shelf offering. If only a [sealed pot](../../../src/Firmament.Core/World.Pottery.cs) is offered, use the pot's expiry, not the loose fruit's.
3. Only for **strictly earlier** expiry, execute that same meal, including child sharing, instead of queuing a request. Otherwise queue as usual. A tie stays at home. No new knowledge, movement, journal code or change to shared-claim order.

`earlierMeals` counts these substitutions, not the difference in total meals between diverging histories. `overPot` is a subset. `householdRequests` counts queued claims; `refused` counts `Act.Refused` during resolution, not a remembered refusal that kept someone from asking. `shelfLosses` counts `CampLoss`, excluding pots, personal stores and unpicked crops. Report both shelf and bin losses; their changes need not be one-for-one transfers.

## How to score it

Use the [food census](../../../tests/TimberStudy/Food.cs) through H26,880 on each seed. Count a shared portion once. Eaten share is `(meals + travellingMeals) / deposits`: packing is not eating. The second term requires a recorded meal by the founding-party carrier, not merely a departure. Keep losses and closing stock in the denominator. Hunger is `hungryHours / personHours` measured after each hour among everyone alive, including dependents.

Compare fractions within each pair by exact integer cross-products before rounding. Ties and undefined shares (either denominator zero) earn no win; keep all ten pairs. Require a higher eaten share on at least eight, lower hunger on at least eight and **no increase** in the sum of starvation deaths. The [checks](earlier.test.mjs) verify records and print the verdict; a valid negative trial passes the evidence checks.

## Reproduce

Study `c214dad`, PowerShell 7.4+, .NET 10, Node 24. The shipped control on `2326` through H2688 matched the complete year-four census from the access study, including 321,933 incidents. All 20 trial histories recorded row sowings, town-field sowings, boat launches and planted orchards.

Run from the repository root. Use a new results folder for a new trial. After interruption, reuse that same folder **only for the same probe**. Up to five workers save one file per completed history by renaming a temporary file. The runner reuses those files and emits the [20 rows](earlier.jsonl) in seed order, shipped first.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:DOTNET_PROCESSOR_COUNT = '2'
$scratch = (New-Item -ItemType Directory -Path (Join-Path 'F:\Firmament' ([guid]::NewGuid()))).FullName
$env:TMP = $env:TEMP = $scratch
$results = (New-Item -ItemType Directory -Path "$scratch/results").FullName
$rows = ./docs/studies/granary/earlier.ps1 -Scratch $scratch -Results $results
if ($rows.Count -ne 20 -or (Compare-Object (Get-Content docs/studies/granary/earlier.jsonl) $rows -SyncWindow 0 -CaseSensitive)) {
    throw 'Trial output differs from the recorded histories.'
}
node --test docs/studies/granary/earlier.test.mjs
```

For one pair, omit `-Results` to build and check the decision fixtures without running the batch:

```powershell
$probe = ./docs/studies/granary/earlier.ps1 -Scratch $scratch
dotnet $probe shipped 9001 40
dotnet $probe earlier 9001 40
```
