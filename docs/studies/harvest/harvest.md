# Where the harvest went

**Most measured spoilage happened before storage.** In four one-year `frontier-99` histories, 751 of 1,172 ripe portions expired unpicked. A further 114 were lost standing to other causes. Of the remainder, residents ate 165 directly (163 from rows and two from town plots), kept one as seed and stored 141. Of those stored, 33 reached a meal (including three travel rations), 72 expired, 20 were sown again, six fed herds and ten remained in stock. Of the 198 traced meals, 189 reduced hunger for someone already at the hunger threshold. This study does not establish that hungry people could reach those 751 portions.

**A baseline meal.** On `2339`, Rae Briar (#107) sowed at (−30919, −5695) at H341. The crop ripened and was packed at H365. Dina Cove (#58) ate at her home (−30920, −5695) at H377. Her hunger fell from 40 to 0. The adjacent site is the growing plot; this does not establish a delivery between households.

**A shared meal.** On `2326`, Gwen Reed (#7) sowed at (15106, −7643) at H384. The row ripened at H408. At H444 Kira Reed (#10) delivered one portion to (15105, −7643). Resident #0 was present at delivery. Dara Reed (#4) ate the portion at her own base at H446. Hunger fell from 40 to 0.

## Matched outcomes at H672

All counts are sums over the four worlds, except the rate and the four separate largest-town sizes. Expiry counts standing plus tracked storage spoilage; meals count portions eaten on the traced paths. Town sizes are in seed order `2339`, `1432`, `2326`, `94832131`. Zero means no residents assigned to an active meeting place.

| Arm | Ripe | Expired | Meals (hungry) | Hungry hours / 1,000 living hours | Hours at 100 | Starved | Living | Largest towns | Work hours |
|---|---:|---:|---:|---:|---:|---:|---:|---|---:|
| Baseline | 1,172 | 823 | 198 (189) | 64.264 | 3,035 | 36 | 1,261 | 89, 117, 42, 0 | 1,739 |
| Grower priority | 1,131 | 822 | 186 (179) | 64.807 | 2,659 | 32 | 1,258 | 116, 121, 0, 86 | 1,683 |
| Market | 1,172 | 823 | 198 (189) | 64.264 | 3,035 | 36 | 1,261 | 89, 117, 42, 0 | 1,739 |
| Sharing | 1,173 | 825 | 203 (190) | 64.110 | 3,005 | 35 | 1,263 | 83, 117, 41, 0 | 1,756 |

- Moving farm work earlier produced twelve fewer traced meals and 390 more hungry person-hours, alongside four fewer starvation deaths. The largest town increased on three seeds and dropped from 42 to zero on `2326`. These outcomes do not give a consistent welfare ranking.
- All 16 potential barter offers (nine on `2339`, seven on `2326`, including repeated opportunities) failed the first price check: the receiving camp lacked a spare pole. No completed trade means this measures access to barter only. The effects of an operating market remain unknown.
- Sharing moved five portions: four reached traced meals and one was lost from storage. Only Dara met the hunger threshold among those four primary eaters. Total hungry hours fell by 106: +29 on `2339`, −135 on `2326`, unchanged elsewhere. The five additional traced meals overall include downstream changes; only one additional meal overall went to a person already hungry. Work rose by 17 hours and spoilage by two portions.

Four selected seeds over one year give no estimate of long-run settlement effects or typical performance across worlds. Policies change later births, travel and work. The evidence favors investigating who was present and free to pick before expiry. It is insufficient to recommend a shipping rule.

## How to repeat

Run from the repository root in PowerShell 7 with Git, tar, Python 3 and .NET 10. Copy the runner into a fresh directory to keep generated measurements separate from the reference.

```powershell
$d = (New-Item -ItemType Directory -Path (Join-Path F:\Firmament\Studies ([guid]::NewGuid()))).FullName
Copy-Item docs/studies/harvest/run.py,docs/studies/harvest/check.py,docs/studies/harvest/Probe.cs $d
python -B "$d/run.py" (Get-Location).Path
python -B "$d/check.py"
Compare-Object (Get-Content docs/studies/harvest/evidence.jsonl) (Get-Content "$d/evidence.jsonl") -SyncWindow 0
```

`run.py` exports `b3e435a43b61f73b24bc62bf22ed1b4b5d39b4d9` into a new `work` directory, inserts the probe, reuses `CountTownHomes` from `tests/TimberStudy/Settlements.cs`, builds Core in Release with a local restore source and writes `evidence.jsonl`. It refuses to reuse a `work` directory. The scripts are disposable study code; inspect and remove the generated `work` tree after use. No new dependency, save, observer or host.

Each arm starts the same coastal founders on the four seeds in the project's town-center study. Run H1–672, one local year, with regrowth, no interventions or new ages, one decision worker and no replay index. As in the settlement study, prime fish and boat material indexes and clear the journal between hours. `base` uses `RuleSet.TownCenters` (`frontier-99`). Each alternative changes only the indicated decisions in that same executable.

- **Grower priority (`grow`).** Residents with farming experience, proven provisioning or their own row check ordinary farm work before seeking town work, joining a household and other discretionary plans. They keep the usual eligibility, food, water, weather, prior obligations and shared work limits. This approximates specialization. Nobody has a full-time occupation. `priority` counts early selections, including work they might have chosen anyway.
- **Delivery.** Before granary work, a free resident may pick one portion from a household row holding at least two, leaving one or more. Protect the grower's first claim and meals due to residents present. Deliver to a covered neighboring roof with an adult resident present and zero or one shelf portion. Both work slots must be free. Retain ripening time and require survival past the next hour. Charge the carrier one hour and one extra fatigue. Assume a visible offer and one-step handoff, with no travel beyond that step. This model allows same-hour shelf claims; the recipient need not be hungry at delivery.
- **Market (`market`).** Require a second free adult there to exchange a real spare pole and room for it at the farm. Charge that trader another hour and one extra fatigue. **Sharing (`share`)** waives the pole and second worker. `possible` counts eligible site-hour offers considered before the price check, including repeats until a handoff. This is local barter and gifting, without a price system, standing merchant, negotiated refusal or long-distance route.

## Checks

The Release build finished with zero warnings or errors. All 16 combinations passed the harvest balance and consistency checks. The runner repeats all four `2339` arms and requires identical output strings. Counting the source of each portion at sowing, feeding and travel resolved the remaining balance. Population, labor, reported hunger and spoilage matched the earlier runs in all 16 histories. The experimental rules were exercised headlessly, without saving or replaying entire states. These experimental actions reuse existing work codes inside the archive and are unsuitable for persistence.

## Counting

`ripe` counts individual portions when household rows and town plots mature. Each run checks that it equals direct meals + ordinary deposits + study transfers + paired seed kept + standing portions + unpicked losses. `expired` counts spoilage while standing; `cropExpired` counts stored crop portions at or beyond expiry when removed from shelves or granaries. Frost, roof and weather losses can also appear in `unpicked` or `cropLoss`. `allLoss` covers all camp and bin food loss incidents, including wild fruit.

`Trace` records actual direct consumption at the plot, in camps, from granaries and on the road, including wages eaten at camp. A saved third does not count a second meal. `hungryMeals` requires pre-meal hunger ≥40 and a decrease. `otherEaters` means someone besides the grower; that alone does not imply a different household. Examples require the eater to be at their own base. Stock at the final hour includes reserves, granaries, pots and food held by people. The runner rejects a history unless meals, losses, sowing, animal feed and remaining stock account for every stored portion.

`hungry` and `severe` count living person-hours at end-of-hour hunger ≥40 and 100 respectively, including children. `town` assigns living residents to the nearest non-ruined meeting place within 24 steps of home, using the carer's home for dependents and the oldest foundation to break ties. `workerHours` includes sowing, replanting, tending, thinning, seed selection, soil work, canal digging/opening, plough making/use, crop deposits and experimental handoffs. It excludes eating, inputs gathered earlier, preservation, unrelated hauling and displaced work. This measures selected person-hours. Total food-system costs remain unknown.
