# Can residents bring a pole back to a watering hole?

**Yes, but keep the existing rules.** Residents brought back 57 poles and used 20 to line the original holes. In 15 of those 20 cases the same person gathered the stones, fetched the pole and lined the hole. Across four pairs, repeat digs fell from **520 to 395**, but residents spent more time thirsty on three seeds and more time at maximum thirst on all four. The longest uninterrupted spell at 100 more than doubled.

## Four years from founding

Each arrow compares standard `frontier-126` with fetching enabled. A repeat is another successful dig on the same tile after collapse, whoever dug it. Thirst samples are living residents at the end of each hour. Percentages use each run's own living hours; the pooled row divides total thirsty hours by total living hours.

| Seed | Repeat digs | Thirst ≥48 | Hours at 100 | Share at 100 | Longest stretch at 100 (h) |
| --- | ---: | ---: | ---: | ---: | ---: |
| 2339 | 211 → 161 | 10.90% → 10.98% | 1,048 → 2,070 | 0.1109% → 0.2209% | 170 → 587 |
| 2326 | 52 → 14 | 10.18% → 11.04% | 1,302 → 1,625 | 0.2508% → 0.3187% | 245 → 234 |
| 1432 | 91 → 131 | 9.76% → 9.52% | 820 → 839 | 0.1000% → 0.1001% | 169 → 188 |
| 94832131 | 166 → 89 | 12.80% → 13.35% | 4,832 → 5,395 | 0.5217% → 0.5821% | 252 → 252 |
| **Pooled** | **520 → 395** | **11.04% → 11.29%** | **8,002 → 9,929** | **0.2492% → 0.3091%** | **252 → 587** |

Thirst reached 100 in every run; 129 residents reached it in each arm across seeds. Hours at or above 48 rose from 354,479/3,211,042 to 362,708/3,212,411. Mean thirst rose from 26.15 to 26.28. Successful digs fell 1,059 → 895, dry digs rose 135 → 159 and total linings fell 74 → 72. The 140 digging hours saved exclude time spent fetching. These histories diverge: the 20 direct linings do not explain every change in digging or establish the cause of a later thirst spell.

## Which poles reached the well?

The [study-only change](FetchWellPoles.cs) adds an outward walk after the usual well work finds stones but no carried pole, spare, usable local stem, wedge-making opportunity or driftwood. The adult must be at their own bed, have the timber lesson, carry no provision and have no dependent. The existing ruin-repair planner picks a remembered stem within 20 walking steps on a known route, allowing the last step to a sighting beside the trail. The study skips a target within one tile or a trip that looks too late for the five-day hole, budgeting twice the outward distance, a wedge if needed, cutting and lining.

Food, water, weather and other prior duties still come first. An interruption cancels the outward search; a tired walker can rest on the trail. The fetch decision checks the actual stock at the tree, never from home. After a real cut the usual hauling and well decisions take over. Neither pole nor hole is reserved.

Of 475 treatment holes with a recorded shortage, 81 prompted at least one walk. There were 248 departures, including retries. On 141 trips the walker had gathered the stones themselves; those trips returned 38 poles. Of 191 departures without a cut, 101 ended seeking water or drinking, 33 found no usable stem, 56 stopped for other reasons and one was still underway at H2688. All 57 cuts yielded a carried pole back at the original bed. The next use was **20 direct linings, 33 poles stored and 4 supplied to shelter work**. A stored pole might later help a well. Only immediate use counts as direct delivery.

[Selected hourly traces](fetch-well-poles-trace.csv) show three different outcomes:

- **2339, resident 236.** In both arms resident 234 dug at `(-30961, -5714)` at H7. The site had stones at H40 and lacked a pole at H42. The baseline hole collapsed at H127; resident 236 dug there again at H140 at thirst 48. With fetching, 236 gathered the stones and then walked two steps to `(-30963, -5714)`, remembered from H18. They made a wedge at H44, cut at H45, hauled the pole home by H47 and used it to line the original hole at H48. No further dig there through H2688.
- **2326, resident 11.** At H235 the worker set out from `(15081, -7562)` at thirst 45. At H236 thirst reached 48 and they turned back for water. A second trip brought a pole home at H260, but it went to shelter work at H262. A third trip returned with a different pole at H273. They drank at H274 and lined the hole at H275.
- **94832131, resident 228.** A stem seen at H60 at `(15305, -7912)` drew the worker out at H96. They reached the site at H104 and found no usable stem at H105. No pole was granted. The hole collapsed at H123.

**Checks outside the paired runs.** In disposable replays of `2339` through H41, changing only resident 236 before the next `Advance()` changed the H42 choice from `SeekWood` to `StockedCamp` with `KnownStems` cleared, `Drank` with thirst set to 48, `Ate` with hunger set to 40 or `SleepUnderRoof` with fatigue set to 24. Skipping the fetch trace on `2339` reproduced both arms’ H2688 counts and hashes.

## Reproduce

Use the [repeat-dig runner](run-repeated.ps1) from the repository root in PowerShell 7 with .NET SDK 10.0.116:

```powershell
$scratch = (New-Item -ItemType Directory -Path (Join-Path F:\Firmament\Studies ([guid]::NewGuid()))).FullName
pwsh -NoProfile -File docs/studies/wells/run-repeated.ps1 -Scratch $scratch -Suite fetch
```

The runner patches only a disposable archive of `d0ea590`, the same revision as the [shoring study](repeated-wells.md). Both arms use one Release binary, normal regrowth, one decision worker, no inputs and no shoring. All four baseline rows, including snapshot hashes, matched the earlier study. The comparison covers the first four years under those rules. Long-term safety under current rules remains untested.

[Raw results](fetch-well-poles.csv) combine `fetch/126-base.csv` and `fetch/126-fetch.csv` with one header. The `*-digs.csv` files identify each hole by seed, coordinates and dig hour. In each `fetch/<seed>-fetch.csv`, group by resident and `leftAt` and take the last row per departure. `cutAt` checks the felling record, `returnedAt` requires the same load back at the bed and `lined` matches that resident, tree and original hole to the lining incident as the load leaves their hands. Zero hours mean not observed.
