# Survival rules and learned sowing

Studies #108 and #106. These are 24 deterministic histories: three seeds (`19368018`, `9002`, `9008`) crossed with `frontier-108` through `frontier-115`, all at `d0ea590`. Every run starts from founding with regrowth, crops, boats and one decision worker; there is no save, observer, or outside input. One year is 672 hours; the comparison ends at H26,880.

## Survival: more moderate hunger, fewer hours at the cap (#108)

Across the three `109 → 115` pairs, starvation deaths fell **554 → 228** (21.9 → 8.1 per million living hours), while hungry hours rose **1,251,095 → 1,435,962** and the share rose **4.937% → 5.132%**. Every seed had more time at 40–79 and less at 80–99 and 100, both in raw hours and as a share of living hours. Pooled, the 40–79 band rose from 1,177,810 to 1,400,328 hours; 80–99 fell 30,315 → 17,964; 100 fell 42,970 → 17,670. Hours in `OutOfLeads` fell 42,284 → 17,621. The thresholds matter: on `19368018` at `115`, Ivo Cove was stranded from H611 and ate a shore pear at H620. His hunger fell from 100 to 40. He exited the stranded state, and H620 still counted as a hungry hour.

Living hours rose from 25.34 million to 27.98 million. At the original pooled hunger rate, that extra exposure would add about 130,379 hungry hours; the higher share accounts for the other 54,488. This is an arithmetic split, not a measure of who survived because of which intervention.

| Frontier | Starved: 19368018 / 9002 / 9008 | Hungry hours (share) | Hours at 100 | Water turns / return drinks | Orchards planted | Granary portions used / deposited |
|---|---:|---:|---:|---:|---:|---:|
| 108 | 88 / 181 / 83 | 1,318,041 (4.722%) | 27,489 | 0 / 0 | 556 | 3,284 / 17,174 (19.1%) |
| 109 | 96 / 269 / 189 | 1,251,095 (4.937%) | 42,970 | 0 / 0 | 415 | 3,861 / 18,475 (20.9%) |
| 110 | 96 / 269 / 189 | 1,251,095 (4.937%) | 42,970 | 0 / 0 | 415 | 3,861 / 18,475 (20.9%) |
| 111 | 117 / 197 / 114 | 1,335,386 (5.103%) | 34,259 | 533 / 531 | 201 | 4,136 / 13,676 (30.2%) |
| 112 | 92 / 261 / 125 | 1,423,970 (5.455%) | 37,950 | 602 / 599 | 198 | 3,080 / 12,148 (25.4%) |
| 113 | 89 / 53 / 95 | 1,359,916 (4.851%) | 25,569 | 659 / 656 | 230 | 3,267 / 11,156 (29.3%) |
| 114 | 82 / 58 / 95 | 1,358,737 (4.888%) | 18,566 | 636 / 635 | 229 | 3,210 / 11,002 (29.2%) |
| 115 | 80 / 53 / 95 | 1,435,962 (5.132%) | 17,670 | 672 / 670 | 202 | 4,438 / 10,052 (44.2%) |

`110` left the measured counts unchanged on all three seeds. `112` then had mixed effects on starvation: 117 → 92 on `19368018`, 197 → 261 on `9002`, and 114 → 125 on `9008`. On `9002`, `113` sharply reduced starvation: deaths fell 261 → 53 and cap hours fell 20,843 → 4,113 even as hungry hours rose 328,232 → 352,037. Under that rule parties budget meals, water and rest before departure and can release members early to look for food. Lio Pike's party left at H772, paused while members ate at H782, and disbanded at H859 with the recorded reason “to leave time to find a meal.” The step accounts for the largest pooled mortality change: 478 → 237. The totals do not tell us which households would have survived an otherwise identical trip. At `114`, pooled dependent deaths fell 54 → 42 while total deaths moved 237 → 235; on `9008` the counts were unchanged.

The big orchard drop came with **`110 → 111`**: 98 → 20, 188 → 102 and 129 → 79, respectively. The return branch takes priority over the overland search for a bed or planting stop. The code clears the *planned* orchard stop when turning, not the planted patch. At that step, the three histories recorded 533 turns and 531 return drinks. At `110`, the older rules instead logged 94 cases of ending the caravan to retrace steps for water. Wren Briar (`19368018`, `111` and `115`) turned at H71 with three portions and water 45 steps back, ate fruit dried at H14 at H88, and drank at the original water at H119 with two portions left. At `109`, he drank at a different watering hole at H85 and still ate the same dried fruit at H88. The journal confirms the changed itinerary and retained food on the return, not that Wren would have died or lost that meal. `111` reduced starvation substantially on `9002` and `9008`, but increased it on `19368018`.

Granary use rose overall from 3,861 of 18,475 deposits (**20.9%**) to 4,438 of 10,052 (**44.2%**). The gain came from eaten founding rations (811 → 1,429); meals at the bin fell slightly (3,050 → 3,009). Neither count includes Wren's caravan food. The largest gain in the percentage came at `115`, with 1,979 recorded last-hour drying jobs; total starvation moved only 235 → 228 at that step. The change in stock matters: `9008` went from 560 of 1,871 portions to 148 of 350, improving the fraction while cutting the meals. On `9002` at `115`, Kira Briar took an hour at H273 to dry Gwen's portion picked at H250. Its deadline moved from H274 to H586. That entry proves the bin kept a portion longer; it does not establish who ate it.

## Learned sowing: the crop gap opened early, the largest death gap opened later (#106)

`109` requires a [personal discovery or lesson](../../../src/Firmament.Core/World.Sowing.cs) before someone can plant. The gate covers rows, fields and orchards, but does not bar someone from picking crops they did not plant.

The [ten archived pairs](../../sowing-discovery.md) already establish the wider result: 1,493 → 1,783 starvation deaths and 3.676% → 4.000% of person-hours hungry. `9002` and `9008` had the largest losses in year-40 population. Both **lost** raw hungry hours (by 22,731 and 23,563) because they lost even more living hours (by 1.56 million and 1.16 million). Their hunger rates increased. In the same archive, `9006` planted 114 fewer orchards but recorded 35 fewer starvation deaths, so orchard counts alone do not explain the survival changes.

| Seed and year | Rows sown | Direct row meals | Orchards planted | Starved | Population in largest meeting place |
|---|---:|---:|---:|---:|---:|
| 9002, 4 | 196 → 40 | 54 → 11 | 6 → 0 | 5 → 12 | 77 → 56 |
| 9002, 40 | 3,574 → 2,557 | 2,548 → 1,956 | 282 → 188 | 181 → 269 | 47 → 31 |
| 9008, 4 | 284 → 60 | 89 → 13 | 4 → 0 | 14 → 18 | 94 → 83 |
| 9008, 40 | 2,126 → 1,434 | 1,296 → 866 | 180 → 129 | 83 → 189 | 134 → 91 |

On `9002`, the first row moved from H39 to H148 and the first lesson came at H1641. By year 40 there were more group founding events (4 → 10), but fewer people assigned to meeting places (344 → 207), despite both histories still having 24 populated meeting places. Direct town-field meals also fell from 319 to 80. The death gap was only eight at year 16; 68 of the net 88 additional deaths accrued between years 16 and 25.

On `9008`, the first row moved from H19 to H340, after a discovery at H339; its first lesson came at H1017. The year-4 crop gap coincided with *fewer* raw hungry hours and four more starvation deaths. At year 16 starvation was 36 → 35, then the gap widened to +36 by year 25 and +106 by year 40. Both histories founded one town and ended with six populated meeting places, but the population assigned to those places fell from 279 to 175. The timing shows most additional deaths were not immediate. These comparisons cannot allocate the later deaths among the initial crop gap, later orchard supply and changes in settlement.

By H672 the direct row-meal count was already 17 → 1 on `9002` and 36 → 0 on `9008`. The [journal](journal.jsonl) pins down the early access gap. On `9002`, Nell Reed's H34 orchard bore fruit at H58 under `108`; Dara Cove ate at H85 from a row sown at H39. Under `109`, Ena Cove sowed at H148 using what she learned from the H147 sprout. The first direct row meal was Tavi Cove's at H387, from a different row. The first orchard waited until H3674, when Jori Briar planted using what he learned from a sprout at H2479. On `9008`, `108` had Vale Cove's orchard fruit at H51 and a direct row meal at H102. In `109`, Nell Reed sowed after the first sprout at H339, but the first direct row meal was Tavi Hill's at H742, after year one, and the first orchard waited until H4697. These are observations of access, not estimates from planting dates.

## Read the counts

- Hunger is sampled among living residents at the end of the hour. The bands are 40–79, 80–99, and 100. Death is a separate outcome: [the clock](../../../src/Firmament.Core/World.Lifetimes.cs) records `Starved` after 72 hours in `OutOfLeads`, unless old age takes precedence. `strandedHours` counts that goal at the end of the hour; a resident at 100 hunger can still have a different goal. `strands` counts entries into the sampled goal, and `recovered` counts exits alive with hunger below 100; it need not have dropped below 40. `childStarved` uses the simulation's dependent-age test. Everyone else is counted as independent, including adolescents.
- `turns` and `drinks` count the caravan journal entries for turning back with a return plan and drinking at the end of that leg. A traveler can turn more than once. `returnMeals` counts eating packed fruit or setting aside its share while still on that leg. `oldTurns` counts ending the caravan to retrace the trail for water; it does not imply a completed return. `foodReturnGoals` counts new goals to retrieve food stored at home. `endedTreks` counts `AbandonedTrek` entries; founding parties disband under a different code.
- Granary use is `(meals + travellingMeals) / deposits`. `meals` are portions withdrawn and eaten at the bin. `travellingMeals` are portions from that bin recorded as eaten (including the adult's part when sharing) on a founding march. Caravan provisions for the water returns are separate. `driedForSpoilage` counts solo drying without a proposed founding journey. Plantings and first fruit are journal counts, not numbers of surviving orchards or orchard portions eaten.
- `rowMeals` and `fieldMeals` are direct crop meals; `storedRows` and `storedFields` are crop portions put away, which are neither meals nor total crop production. `towns`/`ports` count founding events; `occupiedRoofs` and the three `townHomes` fields count people or places at the census. A populated meeting place need not be a separately founded town.

## Repeat

From the repository root, use .NET 10, Python 3 and the system `git` and `tar`. The script builds an archived copy of the pinned source in a fresh subdirectory of the supplied scratch root, inserts [an after-hour probe](SurvivalProbe.cs) into the existing [`--sowing` census](../../../tests/TimberStudy/Food.cs), and runs up to three separate worlds. It never writes to the checkout being measured. Use `--jobs 1` to run serially. To repeat a single world after building, run the DLL in `$run/build/tests/TimberStudy/bin/Release/net10.0` with, for example, `--sowing frontier-111 --seed 19368018 --years 40`.

```powershell
$scratch = 'F:/Firmament/Studies/batch-d0ea590/food-data'
New-Item -ItemType Directory -Force $scratch | Out-Null
python -B docs/studies/survival-rules/run.py $scratch --jobs 3
# Set $run to the survival-* directory printed by run.py.
$output = New-Item -ItemType Directory (Join-Path $run 'verified')
python -B docs/studies/survival-rules/collect.py $run $output.FullName
```

[`census.csv`](census.csv) contains raw cumulative counts at years 1, 2, 4, 8, 12, 16, 25 and 40. [`journal.jsonl`](journal.jsonl) quotes selected entries from the real runs; each raw trial file also holds its first sampled entries for the other probes. The collector checks all 24 trials, population and food accounts, hunger bands, shared fields against the four [archived sowing runs](../../sowing-census.jsonl) for `9002`/`9008`, and the six published [109/115 endpoints](../../../TECHNICAL.md#water-provisions-and-the-journey-home). Two unmodified one-year controls (`9002`/`113` and `19368018`/`115`) also matched every original census field. The focused `9002`/`113` rerun for the founding-party trace reproduced all eight census points and the original excerpts. The seeds were selected for follow-up; these histories do not estimate an average effect across seeds. Comparing adjacent rules changes one capability at a time at founding, after which the households, weather exposure and food networks can diverge.
