# A second bearing and a second helping

[Run Alder Vale](../../../TECHNICAL.md#what-the-claim-is-worth) · [Final census for each run](census.jsonl) · [Extract the measurements](collect.mjs)

At hour 544 on seed `9006`, Vale Cove and Bela Cove agreed they had both seen fruit beside Valewells. Bela seconded the boundary claim. At 545 she could see a surplus there and none at the usual tree, so she brought a portion home. A vote can now change which patch someone picks. It still cannot put a pear on a tree.

## Which decisions changed?

These are cumulative rules. Compare adjacent rows to see what changed after each addition. The four seeds (`9006`, `2339`, `46879613`, `2473`) were chosen for previous port activity. Each history starts from founding, lasts 40 years (26,880 hours), and uses regrowth, one decision worker and no outside inputs.

**Forty-year totals across four worlds**

| Rules | Living at end | Starved | Hungry | Boundary votes | Gathered by claim | Rails built / used | Full rail trips | All cart portions | Early meals |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 126 | 2,222 | 309 | 4.233% | 36,332 | 0 | 189 / 32 | 46 | 1,633 | 0 |
| 127 | 2,222 | 309 | 4.233% | 36,332 | 0 | 189 / 32 | 46 | 1,633 | 0 |
| 128 | 2,272 | 258 | 4.197% | 31,822 | 0 | 190 / 32 | 41 | 1,707 | 0 |
| 129 | 2,184 | 255 | 4.016% | 37,397 | 0 | 20 / 13 | 15 | 2,096 | 0 |
| 130 | 2,178 | 241 | 4.059% | 441 | 6,810 | 9 / 3 | 4 | 1,499 | 0 |
| 131 | 2,254 | 258 | 3.912% | 425 | 5,003 | 15 / 9 | 14 | 1,944 | 215 |
| 132 | 2,235 | 282 | 3.902% | 433 | 5,270 | 18 / 10 | 15 | 1,982 | 218 |

| Rules | Ports founded / occupied | Residents at port sites | Settlement trips from ports | Settlement provisions, all launches | Hulls fitted / caulked | Supply runs | Shelf unloads |
|---|---:|---:|---:|---:|---:|---:|---:|
| 126 | 8 / 7 | 15 | 6 | 153 | 3 / 0 | 2 | 1 |
| 127 | 8 / 7 | 15 | 6 | 153 | 3 / 0 | 2 | 1 |
| 128 | 8 / 7 | 15 | 2 | 144 | 3 / 1 | 1 | 1 |
| 129 | 9 / 9 | 20 | 0 | 183 | 2 / 0 | 0 | 0 |
| 130 | 5 / 4 | 6 | 4 | 150 | 0 / 0 | 0 | 0 |
| 131 | 11 / 10 | 17 | 5 | 189 | 2 / 0 | 1 | 0 |
| 132 | 10 / 10 | 19 | 10 | 201 | 2 / 2 | 2 | 0 |

There was no consistent survival gain. On `2339`, starvation deaths rose from 72 to 98 between 126 and 132, and the last history founded no port. The three other worlds had fewer starvation deaths. Under 132 the two fitted hulls were both caulked, but [neither supply run unloaded food](#why-both-holds-came-back-empty). Consumption of settlement provisions rose from 153 to 201 portions across the full sequence of changes.

Comparing the freight rule alone (128 to 129), builders spent 20 poles on rails instead of 190. Full rail trips fell from 41 to 15, while all carts together delivered 2,096 portions, up from 1,707. The histories diverge, so those totals cannot tell us what a particular driver would have hauled on the old road.

- **127 · Passage estimates.** The four final censuses matched 126. [The port fixture](../../../tests/Firmament.Tests/PortCraftTests.cs) isolates what those worlds missed: when the founding log alone predicts a trip at least as long as dried fruit keeps, a well-stocked port uses distance. A short tally can still trigger an earlier order, and distance can still put the port out of range.
- **128 · Failed crossings.** On `9006` the cost of provisioning settlement voyages fell from 60 portions to 36. On `2473` it rose from 39 to 54. `2339` and `46879613` stayed at 27 each. Seven of eight ports were occupied at the end under both rules. The [crew tests](../../../tests/Firmament.Tests/CrossingMemoryTests.cs) cover swapping navigators, waiting a year, trying another direction and allowing resupply.
- **129 · Freight demand.** A builder checks the same visible tree a driver would choose. The [cart fixture](../../../tests/Firmament.Tests/CartCraftTests.cs) varies the stock and the winning approach. Later claims can still leave less than three portions. Track the cost in poles as well as all food delivered by cart. A driver with a horse might have hauled three without rails.
- **130 · Common ground.** Each boundary vote costs two adult-hours. Both voters need a memory of the same fruit source or a covered camp to extend a claim. Count successful shelf deliveries from a different patch, after ordinary food claims. Other residents remain free to pick there.
- **131 · The last serving.** The [two alternatives](#why-keep-wrapping) reduced later shelf meals. The adopted rule keeps the existing wrapping decision. When a wrap will spoil next hour, one resident close to mealtime can ask early through the existing ownership and sharing rules.
- **132 · An idle hull.** A fitter can spend an hour gathering nearby driftwood. Keep the roof pole and, when a local ocean navigator is present, leave a neighboring source for the rig. Another job can claim the spare before the fitter gets a turn. In the [yard fixture](../../../tests/Firmament.Tests/PortCraftTests.cs) the fitter stores a pole at 104, seals the hull at 108, and the crew boards at 141. Under 132, Cora Reed sealed the hull at hour 17,116 on `2473` and Zev Cove did so at 18,391 on `9006`. The crews cited the work when provisioning at hours 20,665 and 20,255 respectively. Run `--settlements` in place of `--sowing` to inspect those journal examples. A completed hull still needs a crew, provisions and a reachable shore.

## Sixteen more worlds

On seed `24001`, the first 89,754 incident records agree under 130 and 132. Finn Briar stored a portion at hour 870 and wrapped it at 888. Under 130 it spoiled at 918. Under 132, Finn ate two thirds at 917 and saved a third for Eira. At 918 he fed Eira her third. Her hunger fell from 24 to 4. At a different roof, Quin Pike saw six pears at the end of the paved lane and laid rails at 538. The cart brought back three portions at 539 and again at 675.

These consecutive seeds (`24001`–`24016`) were separate from the four port histories and the earlier exploratory trials. Each pair starts with the same founders and ends after four years (2,688 hours). The checks for a contributor's first claim and for cask timber were refined after the first run; the table uses the revised behavior. Treat this as an exploratory comparison.

| Rules | Living at end | Starved | Hungry | Boundary votes | Gathered by claim | Rails built / used | Full rail trips | All cart portions | Early meals |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 126 | 5,032 | 358 | 4.622% | 5,337 | 0 | 40 / 6 | 8 | 654 | 0 |
| 132 | 4,993 | 362 | 4.554% | 360 | 571 | 3 / 1 | 2 | 681 | 62 |

Starvation deaths fell on 7 seeds and rose on 9. The hungry share fell on 9 seeds and rose on 7. The sample does not establish a survival benefit. The same starting population can make quite different decisions once a single worker spends an hour elsewhere.

| Horizon | Rules | Wrapped | Eaten before / after original expiry | Expired | Roof lost | Dried or sealed | Withdrawn | Still there |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 40 years | 126 | 5,594 | 278 / 1,974 | 2,315 | 135 | 195 | 697 | 0 |
| 40 years | 130 | 5,113 | 249 / 1,785 | 2,029 | 119 | 252 | 679 | 0 |
| 40 years | 131 | 6,032 | 268 / 2,274 | 2,353 | 136 | 245 | 756 | 0 |
| 40 years | 132 | 6,110 | 278 / 2,324 | 2,429 | 123 | 235 | 721 | 0 |
| 4 years | 126 | 2,384 | 101 / 860 | 937 | 54 | 136 | 296 | 0 |
| 4 years | 132 | 2,522 | 89 / 947 | 975 | 44 | 141 | 326 | 0 |

On `24001` at hour 2,688, an independent count of the 294,850 journal records matched the census: 258 wraps, five early meals, 35 deliveries from marked ground, 17 votes and 53 portions moved by carts.

A portion is followed until its **first change on the original shelf**. The two meal counts cover direct consumption there, split at the original 24-hour deadline. A share counts once. `withdrawn` includes work, travel, planting and transfers away from that shelf; its later fate is outside this measurement. An early meal is a subset of the after-expiry column. None of these counts establish how many people would otherwise have missed a meal.

Hungry time is the sum of living hours at hunger 40 or above divided by all living person-hours. Occupancy counts living residents by base or, without one, home at the end. `fromPorts` counts provisioned settlement voyages from a charted site. Settlement provisions count three portions per successfully packed voyage, even when the crew later turns back. Each supply run counts once at provisioning; unloading onto two shelves records two unloads.

### Why keep wrapping?

The four-year trials below started from `frontier-126`. Cells give **wraps / direct shelf meals at or after the original expiry**. Each experiment ran alone on a scratch copy. Both cut the number of these meals across the four seeds, so neither change is in the rules.

| Seed | Control | Skip a second wrap | Wait for a likely meal |
|---|---:|---:|---:|
| 9006 | 225 / 84 | 197 / 66 | 273 / 89 |
| 2326 | 110 / 40 | 90 / 38 | 76 / 31 |
| 65795824 | 71 / 28 | 63 / 23 | 93 / 34 |
| 2339 | 69 / 36 | 71 / 36 | 49 / 20 |
| **Total** | **475 / 188** | **421 / 163** | **491 / 174** |

To repeat, add one condition before `var cooled` in `TryCoolFruit`, rebuild the study and use `--years 4`. For the second-wrap trial, skip when another undried wrap is on the shelf, nobody else is present and the worker will have to wait until at least the fruit's original deadline for a meal. For the other trial, wait when more than one hour remains and a resident here will be hungry before that deadline. Both estimates use `tick + Hungry - p.Hunger` before the hour's needs rise.

## Why both holds came back empty

At H26880 the `frontier-132` census counted one supply run and no unloads on each of these seeds. Both navigators found the charted shore. Neither found **two portions on one patch**. [Loading](../../../src/Firmament.Core/World.SeaRoutes.cs) comes after local claims and earlier freight orders. The navigator can take up to six portions from a single patch at the landing or one step away, but must leave one behind. The two meals packed at the port feed the crew; they aren't cargo.

| Seed | Navigator + mate (person IDs) | Packed / boarded | Landfall / `NoSurplus` | First sail home / returned | Free places on the port shelf at return |
|---|---|---|---|---|---:|
| `9006` | Dara Reed (4) + Zev Cove (54) | H20255 / H20271 | H20338 / H20339 | H20340 / H20408 | 3 of 3 |
| `2473` | Cora Reed (2) + Brin Reed (230) | H20665 / H20681 | H20771 / H20772 | H20774 / H20862 | 1 of 3 |

- **9006.** At H20337 there were two portions within one step of the charted landing, but only one on each patch. At H20338 Linden Cove took the last shore pear and saved a third for Brin Cove. At H20339 Linden fed Brin. Dara checked the same shore that hour: no pears on patch 0, one portion on orchard 406. The last portion stayed on the tree.
- **2473.** Ena Briar won the last shore pear at H20770, the first of three claims. At H20771 she gave Yara Reed the third she had saved. By Cora's check at H20772 both the shore pears (patch 0) and orchard 384 were empty. The crew rested at H20773 before sailing back.

Both crews came home to covered, usable shelves. [The journal and inventories](supply.txt) show the failure at loading, not spoilage or lack of room. The [return routine](../../../src/Firmament.Core/World.Seafaring.cs) never called for an unload: neither navigator had cargo. These two visits say nothing about how often a later crew might find surplus.

## Reproduce

Use the locked dependencies from the repository root. These headless runs never open a saved world. The rules number selects behavior; use the source at this revision for every row.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
$study = 'tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll'
$collect = 'docs/studies/technology/collect.mjs'
dotnet $study --sowing frontier-132 --seed 9006 --years 40 | node $collect
```

To check the entire table, use the same shell and run the rows in order. This takes considerably longer.

```powershell
$rows = Get-Content docs/studies/technology/census.jsonl
$actual = $rows | ForEach-Object {
    $row = $_ | ConvertFrom-Json
    dotnet $study --sowing $row.rules --seed $row.seed --years $row.year
} | node $collect
if (Compare-Object $rows $actual -SyncWindow 0 -CaseSensitive) { throw 'Census mismatch' }
```

### Repeat just the two supply runs

From the repository root in PowerShell 7, use Git, tar, .NET 10 and Node 24. This adds [one observation](Supply.cs) after each hour in a disposable copy of TimberStudy. Its `--sowing` command starts at founding with regrowth, one decision worker and no outside inputs. Both final rows at H26880 must match the published census; the trace comparison should print no differences.

The probe follows the navigator and mate on the crossing at `ProvisionedShip`, not every resident reporting `NoSurplus`. It rejects cargo on either sailor, any loading, drying, loss or delivery event, or a missing partner at return. Patch rows show end-of-hour stock/capacity from the charted cell while the navigator is within one step, with selected meal and sharing records beneath. Shelf rows show used places/capacity at the end of the return hour, including adjacent camps. These are observer counts, not reports the crew had before setting out.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$docs = 'docs/studies/technology'
$root = (New-Item -Type Directory (Join-Path F:\Firmament\Studies ([guid]::NewGuid()))).FullName
git archive --format=tar --output="$root/source.tar" 09187aab9fdce1d304e0e54ecfd835c481854676 Directory.Build.props global.json src/Firmament.Core tests/TimberStudy
tar -xf "$root/source.tar" -C $root
$study = "$root/tests/TimberStudy"
Copy-Item "$docs/Supply.cs" $study
$food = "$study/Food.cs"
(Get-Content -Raw $food).Replace('Advance();', "Advance();`n            TraceSupply();") | Set-Content -NoNewline $food
$cache = (New-Item -Type Directory "$root/cache").FullName
dotnet build $study -c Release -p:RestoreLockedMode=true -p:RestoreSources="$cache" -warnaserror
$app = "$study/bin/Release/net10.0/TimberStudy.dll"
$rows = Get-Content "$docs/census.jsonl"
foreach ($seed in 9006,2473) {
    dotnet $app --sowing frontier-132 --seed $seed --years 40 2> "$root/$seed.txt" > "$root/$seed.json"
    $actual = Get-Content "$root/$seed.json" | node "$docs/collect.mjs"
    if ($actual -cnotin $rows) { throw "Census mismatch for $seed" }
}
Get-Content "$root/9006.txt","$root/2473.txt" | Set-Content "$root/supply.txt"
git diff --no-index --ignore-space-at-eol "$docs/supply.txt" "$root/supply.txt"
```
