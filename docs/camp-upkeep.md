# How much work does an old field need?

A harvested plot keeps the name of its last grower and the record of how its soil recovered. It can outlast the roof and the household. Every hour the simulation used to put every such plot on the same list as a camp with perishable food. Several passes walked that list, including the council's search for shelves to vote on.

The simulation now leaves a plot off this list when the only reason to visit it is soil that has fully recovered. A crop, clover, a depleted plot or any other work still gets a turn in founding order. The [fertility tests](../tests/Firmament.Tests/FertilityTests.cs) cover recovery at abandoned camps, a crop under a lost roof and clover at the first frost.

## How fast is a saved week?

**Both builds averaged 4.85 simulated hours per second.** The [eight runs](camp-upkeep.jsonl) include the four timings below and a separate test of garbage collection. The upkeep change removed 5,536,945 list entries over 168 hours (91.3%) and reduced allocations by about 353 MB per week. The first pair took 18.0% longer and the second took 16.4% less time. These timings show no consistent speed gain.

| Build | Upkeep entries | Pair 1 | Pair 2 | Mean week |
| --- | ---: | ---: | ---: | ---: |
| Unchanged | 6,064,365 | 33.052 s | 36.214 s | 34.633 s |
| Skip fully recovered soil | 527,420 | 39.013 s | 30.268 s | 34.640 s |

The changed build took 206.19 ms per hour on average, including 0.79 seconds per week spent waiting for the last checkpoint. Historical pace requires 41.67 ms per hour, or seven seconds per week. The preview kept running during these measurements.

## What changes in an older settlement?

At hour 327,306 a `frontier-134` preview on seed `14156383` had **253,663 camp records**. Applying both versions of [the upkeep test](../src/Firmament.Core/World.CampStores.cs) to that one public map gave 124,481 entries before and 5,123 after. The difference was 119,358 sites with fully recovered soil and no other upkeep due.

That 95.9% reduction applies to the list. Building the list still takes one pass over all camps. The map shows the end of the hour, while the simulation builds the list before work begins. Use the saved-week comparison to judge elapsed time.

## Why compare two and eight heaps?

In a separate profile on the unchanged build, the runtime paused for garbage collection for 4.82 seconds during a 36.89-second week. The live preview was configured for two garbage-collection heaps. Changing heap count can change how often the runtime pauses and how much memory the process uses.

Using the same simulation build and a 12 GiB heap limit, eight heaps shortened the week in both pairs, by 29.2% and 19.1%. The means below include the final checkpoint wait. Peak working set measures the whole process, including startup.

| Server GC heaps | Saved week | Time paused for collection | Mean peak working set |
| ---: | ---: | ---: | ---: |
| 2 | 41.66 s | 11.56 s | 4.05 GB |
| 8 | 31.47 s | 2.50 s | 6.58 GB |

This comparison used the older saved world with the preview's processor and memory limits. The desktop remained in use and other studies overlapped the series. Eight heaps used about 2.5 GB more memory at peak on average. The actual preview has a longer history and newer rules, so its memory headroom needs checking before changing the launch settings. This experiment leaves the defaults alone.

## Does anyone's history change?

All eight weeks reopened with three replayed hours and 14,333 living residents. The 170 compressed history rows, 1,485,636 new incidents in order, private state, recent trail and checkpoint digests matched across all eight runs and after each reopen.

The control and candidate matched across [all 816 comparisons](../TECHNICAL.md#compare-a-saved-town-with-and-without-map-readers) at hour 72: 136 rulesets, both regrowth settings, and two, eight and sixteen workers compared to a single worker. Each check covered private state, the ordered journal, the recent view and the full snapshot. The longer `frontier-101` headless snapshots also matched byte for byte on seeds `2339` at hour 1,344 and `65795824` at hour 672.

## Reproduce the saved week

Use the [audited development fixture](../TECHNICAL.md#check-the-saved-clock-after-agy) for the mature world only. The starting hour predates the roof-memory correction. Use the same prefix and current private-state reader on both builds.

- Run Windows x64, .NET 10.0.16 and server garbage collection. Each process gets a fresh copy of the same closed `frontier-81` save with 14,188 living residents. Start at hour 93,913 with zero replay. Warm up two hours. Time 93,916–94,083 with `Advance()`, `Recent()` and the living count from the published roster every hour. Include `Settle(null)` to finish the background checkpoint. Exclude startup and verification.
- For upkeep, build `09187aa` and the change with the same observer assets. Set `DOTNET_PROCESSOR_COUNT=8`, `DOTNET_GCHeapHardLimit=200000000` (hexadecimal, 8 GiB) and `DOTNET_TieredCompilation=0`. Sum the count of `campsToTend` and of `camps` after each measured hour. Read the list references once before the timer. Run control, change, change, control.
- For the separate heap comparison, use only the unchanged build. Set `DOTNET_PROCESSOR_COUNT=16` and `DOTNET_GCHeapHardLimit=300000000` (12 GiB) with normal tiering. Run `DOTNET_GCHeapCount` at 2, 8, 8 and 2. Verify the actual heap count and dynamic adaptation mode with `GC.GetConfigurationVariables()` and count collections by generation during the timed interval. Compare within each series.
- Compare the 170 `(hour, part, size, events)` rows in order, checkpoint digests, private state, recent trail and 1,485,636 new incidents. Close each copy, reopen from hour 94,080 and require the same final proofs after three hours of replay.
