# Where the granary food went · frontier-88

Across the [three 60-year histories](../ROADMAP.md#the-second-bank), **68,830 of 75,064 portions were lost (91.7%)**. Expiry under cover accounted for **63,017 losses (91.6%)**. Beyond one step a full granary is out of reach. Even beside it, a household request takes priority over communal food that expires sooner.

## Balance at H40320

| Seed | Deposits | Expired | Roof failed | Ruin | Meals | Packed for founders | Still in bins |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1432 | 21,393 | 17,275 | 1,276 | 523 | 1,785 | 518 | 16 |
| 2326 | 21,973 | 19,003 | 991 | 699 | 1,086 | 133 | 61 |
| 2339 | 31,698 | 26,739 | 1,656 | 668 | 2,445 | 152 | 38 |
| **Total** | **75,064** | **63,017** | **3,923** | **1,890** | **5,316** | **803** | **115** |

[Contributors](../src/Firmament.Core/World.Granaries.cs) move one portion off a full shelf, leaving two. [Food ages](../src/Firmament.Core/World.FoodStorage.cs) from picking or crop ripeness: 24 hours in summer, 48 otherwise under cover, 336 if dried. [Each hour](../src/Firmament.Core/World.cs), weather and decay precede `AgeGranaries`, which removes losses **before meals**. When triggers coincide, the journal gives ruin precedence over roof failure, then age.

`GranaryMeal` removes one portion even if shared. Each `LedParty` or `JoinedFounders` removes one [dried ration](../src/Firmament.Core/World.FoundingSupplies.cs), including on unsuccessful journeys. Drying changes food in place. The 2,725 `LostGranary` events count frames; `LostGranaryFood` counts portions.

## Who could eat it? H1–6720 only

Count one decision per independent person per hour when they or their dependent met the [hunger threshold](../src/Firmament.Core/World.Decisions.cs) of 40, including commitments and repeated hunger. Across all seeds, **5,611 of 251,986 decisions (2.2%)** had a stocked bin here or one cardinal step away. In 105,261 the nearest stock was 2–24 steps away; in 141,114 it was farther or absent. In 35,163 of those 2–24 cases, the person reached the granary check and passed its other conditions. The meal decision offers no walk to a bin.

| With stock in reach, what happened first? | Decisions |
|---|---:|
| Existing commitment | 331 |
| Thirst took priority (may still seek fruit) | 725 |
| Preferred the field harvest | 55 |
| Requested household food | 2,528 |
| Granary check failed with fatigue ≥ 24 | 929 |
| Another restriction, such as carrying or resting | 45 |
| Took a granary meal | 998 |

Of the 2,528 [household requests](../src/Firmament.Core/World.Reserves.cs), **2,180** could have drawn from the granary at that instant. **109** of those requests were refused. Asking spends the hour.

**Follow the food.** Of 4,609 deposits, 3,460 were lost (3,182 expired, 278 lost cover; 3,192 were undried). The local bin precedes neighbors in lookup order. Its earliest expiry comes first. Classify each lost portion once, by its best opportunity before loss:

| Opportunity | Portions |
|---|---:|
| Nobody meeting the threshold within one step | 255 |
| Someone nearby, but another portion or bin always came first | 1,867 |
| First at least once, without the eligible household choice below | 338 |
| First when someone could take it but requested household food instead | 1,000 |

Thus **61.3%** never came first for anyone meeting the threshold. Giving the bin priority could shift losses onto household shelves. The first ten years lost 75.1% of deposits versus 92.8% over the next fifty. The access measurements cover only the first period.

## Tavi Cove and the next bank · seed 2339

- **H611–658, `(-30925, -5694)`.** Tavi (#49) deposited H610 fruit. At H657 hunger reached 40. Tavi could take that fruit, first in the bin, but asked at home. Yara Hill still held the last shelf claim. At H658 Tavi's fruit expired. Tavi ate from Yara's longer-lived H520 portion and set aside a third for Roan. Hunger fell from 41 to 1.
- **H918–930.** Ari Pike's party took three of Tavi's dried portions. One fresh H906 portion remained. At H923 Tavi saw five others and counted three portions. [Crowding](../src/Firmament.Core/World.Crowding.cs) counts visible patches and the home reserve, omitting the bin. Even four would fall short. Tavi packed a [shelf ration](../src/Firmament.Core/World.Branches.cs) to leave with Roan at H924. The H906 portion expired at H930.
- **H986–6720, `(-30957, -5713)`.** Ari's party settled 51 steps away. In **180** qualifying decisions by people standing at their base there after founding, **none** had a stocked bin in reach. In 78 the nearest was 2–24 steps away. Other food could still be available.

## Reproduce

The original `founding-88-cd17065` program saved event counts and just the first example per code in `recheck-{seed}.log`. Those logs cannot split causes, verify closing stock or reconstruct choices. Fresh coastal worlds at `9f95120`, one decision worker and no inputs, reproduced each seed's deposits, losses, meals and rations. In PowerShell 7.4+ with .NET 10, set `$scratch` to an existing directory outside the checkout:

```powershell
./docs/studies/granary/run.ps1 -Scratch $scratch -Hours 40320
./docs/studies/granary/run.ps1 -Scratch $scratch -Access -Hours 6720
```

For Tavi's trace use `-Access -Seeds 2339 -Hours 1000`. The [runner](studies/granary/run.ps1) extracts a disposable archive per invocation. [Counts](studies/granary/Program.cs) check flows against inventory every 3,360 hours and at the end. `-Access` adds [observations](studies/granary/Probe.cs) between selection and execution, checks the alternative meal without executing it and follows individual portions through drying. On 2339, the serialized journals with and without these observations matched byte for byte through H6720 (1,462,020 events).
