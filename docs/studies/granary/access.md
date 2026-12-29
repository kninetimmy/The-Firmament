# Hungry decisions and granary food · frontier-106

**Test one local choice next:** before requesting household stock, take an eligible granary meal if the first reachable portion expires strictly sooner than the first household portion. Keep commitments, water, harvest preference, reach and fatigue checks. In ordinary play **6,548 distinct portions were lost after exactly that opportunity**. That is not a prediction of 6,548 extra meals: a household portion may spoil instead, and later choices will change. Track both stores.

## What changed when crops were withheld?

Each cell is **crops on / off**, through 40 years. Hunger is the share of living person-hours at or above 40. Eaten includes confirmed travelling meals.

| Seed | Living | Starved | Hungry | Deposits | Eaten / deposits |
|---|---:|---:|---:|---:|---:|
| 1667 | 393 / 448 | 60 / 55 | 2.084% / 2.210% | 12,049 / 12,371 | 7.26% / 10.67% |
| 2326 | 406 / 411 | 108 / 90 | 3.758% / 3.353% | 10,926 / 9,275 | 9.77% / 14.06% |
| 2330 | 811 / 720 | 86 / 107 | 2.010% / 2.030% | 23,108 / 20,118 | 7.29% / 10.45% |
| 11608202 | 195 / 184 | 96 / 82 | 6.311% / 7.686% | 3,473 / 1,422 | 24.82% / 34.60% |
| **Pooled** | **1,805 / 1,763** | **350 / 334** | **3.024% / 3.141%** | **49,556 / 43,186** | **9.06% / 12.08%** |

With crops, the deposit share eaten fell on all four seeds, yet hunger fell on three. Population split two each way. These four pairs do not establish a survival benefit. Ordinary play had 13,219 row sowings, 584 replantings and 15,804 town-field sowings, versus zero of all three in controls. Every history had boat launches and orchard planting.

## Where the deposits went

| Source | Deposited | Expired | Roof failed | Ruin | Bin meals | Packed | Still in bins |
|---|---:|---:|---:|---:|---:|---:|---:|
| Town field | 16,813 | 15,738 | 691 | 0 | 369 | 6 | 9 |
| Row | 594 | 520 | 31 | 0 | 37 | 5 | 1 |
| Orchard | 7,695 | 6,887 | 474 | 0 | 263 | 18 | 53 |
| Other fruit | 24,454 | 18,056 | 2,512 | 0 | 3,467 | 325 | 94 |
| **Crops on** | **49,556** | **41,201** | **3,708** | **0** | **4,136** | **354** | **157** |
| **Crops off** | **43,186** | **34,261** | **3,581** | **0** | **4,689** | **530** | **125** |

All 354 / 530 packed portions were eaten; none were lost or still travelling. Household shelves lost 130,270 / 124,460 portions. With crops on, losses matched the independent count: **44,909 of 49,556** (90.6%), including **16,980 of 17,407** crop portions (97.5%). Of the 44,909 losses, 36,693 were undried, 4,596 dried in bins, 3,102 already dry on entry and 518 milled. Drying is not randomized; these counts cannot tell us what drying another portion would do.

## Who could eat it?

With crops on, **34,008 of 1,447,473 hungry decisions (2.35%)** had stock in reach: 27,033 here and 6,975 next door. The nearest stock was 2–24 steps away for 569,956, farther for 734,698, absent everywhere for 108,811. There were 754 hours walking on tallies, two when the nearest actual stock was already more than 24 steps away. With crops off, 36,860 of 1,430,707 decisions (2.58%) had stock in reach.

| With stock in reach, crops on | Decisions |
|---|---:|
| Commitment or travel | 1,136 |
| Water decision, possibly taking fruit | 3,009 |
| Preferred a fresh harvest | 3,132 |
| Requested household food, ineligible for bin | 2,246 |
| Requested household food, eligible for bin expiring no sooner | 8,405 |
| Requested household food, eligible for earlier-expiring bin | 8,784 |
| Reached bin check but tired / otherwise restricted | 2,936 / 224 |
| Took a bin meal | 4,136 |

Of 17,189 eligible household requests, 535 were refused. Compare the first portion offered here (then neighboring bins in lookup order) to the household queue head at decision time, not to the eventual winner of a contested claim.

Each lost portion counts once by its best opportunity: 6,292 never had a hungry decision nearby, 24,241 were nearby but never first, 3,877 came first without an eligible household request, 3,951 came first during such a request but never expired sooner, and 6,548 came first and expired sooner. **68.0% never came first**. The proposed choice can only address part of the waste.

## How old was the food when it arrived?

**First four years only (H1–2688), crops on.** Of 1,872 deposits, **none of the 345 crop portions arrived with ≤12 hours left**. All were undried. The median town-field portion had 43 hours left. Only three row portions reached bins, too few to generalize. Seed `11608202` made no deposits that early. This sample cannot establish the age mix in mature towns.

| Source at deposit | Portions | Hours left, min–max | ≤12 h | ≤24 h |
|---|---:|---:|---:|---:|
| Town field | 342 | 15–47 | 0 | 114 |
| Row | 3 | 38–45 | 0 | 0 |
| Orchard | 109 | 19–47 | 0 | 27 |
| Other fruit, undried | 1,104 | 4–47 | 6 | 310 |
| Other fruit, already dried | 314 | 68–333 | 0 | 0 |

`entryHours` records [SpoilsAt](../../../src/Firmament.Core/World.FoodStorage.cs) minus the deposit hour, before any later drying. Age starts at ripening for crops and picking for fruit. Bins reject portions with only one hour left. Expiry precedes decisions in the expiry hour. The two threshold columns overlap.

## What counts

[Eight histories](access.jsonl), each from founding through H26,880 (40 × 672 hours). One decision worker, regrowth, no interventions or new ages. `rows: true` is ordinary play. `false` changes only the study's [CanPlant switch](../../../src/Firmament.Core/World.Farming.cs), which [town fields](../../../src/Firmament.Core/World.Farmland.cs) also check. This is **not** the earlier trial that also removed boats. The two worlds for a seed share founders, not later choices.

- [Census](../../../tests/TimberStudy/Food.cs): `hungryHours` counts living people at hunger ≥40 **after** each hour, including children. Divide by `personHours` within each world. `sown` and `sownFields` spend household stock; `replanted` spends selected seed. `storedRows` and `storedFields` go to shelves, not necessarily to bins. `shelfLosses` counts `CampLoss`, not broken pots, personal stores or standing crops.
- [Access](Access.cs): count one [decision](../../../src/Firmament.Core/World.Decisions.cs) per independent person-hour when their updated hunger or their dependent's hunger reaches 40 or more, including repeated hunger and commitments. Inspect just before execution, after earlier residents' withdrawals. `distances` counts the nearest **stocked** bin in wrapped cardinal steps (`-1` = none); `gates` splits the selected branches by range. Distance is not a known route. Only the probe sees distant stock; [walks](../../../src/Firmament.Core/World.FoodTallies.cs) count hours following remembered reports, not successful arrivals.
- [Granaries](../../../src/Firmament.Core/World.Granaries.cs): follow each deposit by bin and portion through batch and hand drying. [Shelf drying](../../../src/Firmament.Core/World.Drying.cs) can put the same record in two slots. Equal expiries keep arrival order. Distinguish `FarmCrop` (town plot), `Crop` (row), orchard and other fruit **before** considering patch IDs, which crops inherit from seed. The incident alone lacks the town plot tag. `outcomes` groups by source and preservation at exit or census. `shelfDried` means already dry on entry, excluding milled cakes. Expiry under cover, failed roof and ruin are distinct; ruin takes precedence.
- One `GranaryMeal` consumes a portion even if a third is shared. [Founders](../../../src/Firmament.Core/World.FoundingParties.cs) pack a dried portion apiece. Follow the carrier until a ration meal (including `SavedShare` or eating on arrival/disbanding), loss or closing stock in transit. Packing is a bin exit, **not** another meal. Neither sowing nor [feeding goats](../../../src/Firmament.Core/World.Animals.cs) withdraws from bins.

## Reproduce

Core `f2fdc4f`, study `204b6df`. Use PowerShell 7.4+, .NET 10 and Node 24 from the checkout with this evidence. [Build the probe](access.ps1) in a new directory under an existing scratch root. It instruments a copy, checks each insertion is unique and fails if decisions, withdrawals and journal totals disagree. The ordinary executable emits the census without `access`; on `2326` through H2016 both arms matched the probe byte for byte after removing that field.

The first probe assumed unique record references and stopped on `1667` and `11608202`. Both pairs ran again with per-slot tracking. For the two already completed pairs (`2326`, `2330`), I added only the entry histograms from four-year replays. Their year-four censuses matched the long runs; both probe versions with entry logging produced byte-identical four-year reports. The command below collects both intervals together.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:TEMP = $env:TMP = (New-Item -ItemType Directory -Path (Join-Path 'F:\Firmament' ([guid]::NewGuid()))).FullName
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
node --test tests/TimberStudy/agriculture.test.mjs
$study = 'tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll'
dotnet $study --agriculture frontier-106 --seed 2326 --years 3
$probe = ./docs/studies/granary/access.ps1 -Scratch $env:TEMP
$results = foreach ($seed in 1667,2326,2330,11608202) {
    dotnet $probe --agriculture frontier-106 --seed $seed --years 40
}
if ($results.Count -ne 8 -or (Compare-Object (Get-Content docs/studies/granary/access.jsonl) $results -SyncWindow 0 -CaseSensitive)) {
    throw 'The eight histories did not reproduce.'
}
```

For the next trial, run the ordinary command for each rules level on seeds `9001`–`9010` for 40 years and use only the `rows: true` lines. Read `census[-1]` in PowerShell. Require `(meals + travellingMeals) / deposits` to rise on at least eight seeds, `hungryHours / personHours` to fall on at least eight and total `starved` not to rise. Keep closing stock in the denominator. Report direct bin meals separately and watch shelf losses for displaced spoilage.
