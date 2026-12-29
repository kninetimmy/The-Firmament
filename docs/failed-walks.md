# How often does the same walk fail twice?

A second route index would help only if it could avoid enough work to pay for maintaining it. We measured two older settlements with streets. The [earlier trace](engine-agy-clock.jsonl) included successful and unsuccessful searches together.

| One week · `frontier-101` | `65795824` | `2339` |
|---|---:|---:|
| Hours, inclusive | 12,014–12,181 | 14,530–14,697 |
| Living at start | 330 | 627 |
| Fresh searches | 33,100 | 14,044 |
| Cells examined | 3,180,982 | 983,549 |
| Failed searches | 739 | 269 |
| Failures examining at least 128 cells | 731 | 269 |
| Cells examined on failures | 318,182 | 248,139 |
| Time on failures | 119.85 ms | 71.96 ms |
| Instrumented week | 2,153.57 ms | 1,545.66 ms |
| New incidents matching the control | 45,258 | 57,595 |

## What could a cache reuse?

For a specific destination, compare the resident, start, target and reach with earlier failures in the same week. Then require the same personal trail, home, wrapping and `WalkMap` (including street and bridge observations where relevant). A matching key counts once for each retry after the first failure. This is a conservative measure of reuse with today's map identity. Different arrays can hold equivalent information.

| Specific destination | `65795824` | `2339` |
|---|---:|---:|
| Failed searches | 734 | 5 |
| Same trip as an earlier failure | 156 | 0 |
| Same trip and unchanged map | 3 | 0 |
| Time on those unchanged retries | 0.35 ms | 0 ms |

In the first town, successful destination searches alone took 927 ms. The three unchanged retries examined 926 cells between them. In both towns every fresh search for water or exploration succeeded.

## Two checks before walking

In a second trace, `HasKnownApproach` ruled out every failed destination search: 734 in one town, five in the other. A goal only a few cells away could trigger a scan of the whole trail because the existing check started at eight cells. The check now covers nearby goals on indexed trails too. It still accepts a known neighbor when the walker only needs to get within one step.

The remaining five and 264 failures were scouts looking for a bank near remembered fruit. A scout can search for different bushes from the same starting point. These counts do not imply identical questions. A suitable bank outside the vale has to be underfoot or on the scout's own trail. Test the bush and its four neighbors against those conditions first. If any qualify, the ordinary walk still chooses the route and resolves ties.

The two checks avoided all 1,008 failed queue searches and 566,321 visits to cells in these windows. The same journeys remain impossible. Successful searches examined exactly as many cells as before. Private state and all 102,853 new incidents matched the controls. No additional route index was needed.

As a separate check, run seed `2326` through hour 72 for every ruleset in numeric order, with regrowth on and then off. Compare one decision worker before with two, eight and sixteen after. All 618 pairs matched on private state, ordered journal, recent trail and published snapshot.

Short walks were checked independently against `Valley.Walk` on 256 generated trails. All 57,856 next steps and distances agreed, including 8,644 unreachable cases. Use `Random(1407)` and 32 trials for each combination of wrapping, street observations and a home in the vale (false before true). Start at `(12, 9)` in the vale, otherwise `(32766, 200)` with wrapping or `(700, 100)` without it. Give Ana her usual home in the vale or the starting cell elsewhere. Keep cells in an 11-by-11 square about the start where `Next(4) != 0`, in increasing x then y offset order, wrapping longitude where applicable. For street observations mark the first 24 trail cells as rubble. Test both reaches for every target less than eight steps away by Manhattan distance.

## Method

Use Release `b3e435a` with .NET 10.0.16 on Windows x64, server GC, two logical processors, an 8 GiB heap limit and tiered compilation disabled. Create a `World` from each seed with regrowth, `RuleSet.SettlementStreets` and `DecisionWorkers = 1`. Advance from founding through the hour before each window. Measure 168 calls to `Advance()` without saving or rendering.

In a disposable build, label `Valley.Search` by caller. Count a cell each time the walk takes a valid entry from the queue, including the start. The same cell can count on many walks. Start the timer before renting the buffers and stop at successful return after course reconstruction or when the queue empties. Exclude recording the counters, returning the buffers, hits on a remembered path, arrivals at the start and pre-search rejections. The 128-cell threshold describes work, not distance.

Compare the final `DeepState.Read` and the ordered incidents since the start of the window with a separate build without counters. The [measurements](failed-walks.jsonl) include SHA-256 digests of both, using the default JSON serializer. Other studies ran concurrently. These are approximate costs within a trace; the runs cannot establish a speedup.

## Where the mature week goes

**Historical remains out of reach.** The updated clock took 31.10 seconds for a saved week, or 5.40 simulated hours per second against the target of 24. The baseline averaged 31.23 seconds. The first pair favored the change by 0.41 seconds, the second favored the baseline by 0.15 seconds. This comparison shows no consistent speedup in the mature world.

| Mean of two fresh processes | `b3e435a` | `230c301` |
|---|---:|---:|
| 168 hours including checkpoint completion | 31.23 s | 31.10 s |
| Ordinary hour, excluding the living count | 173.98 ms | 172.41 ms |
| Hour starting the checkpoint, excluding the living count | 188.90 ms | 268.00 ms |
| Remaining wait for the checkpoint | 0.84 s | 0.94 s |
| Allocated across threads | 20.96 GB | 20.95 GB |

[Saved clock runs](engine-route-clock.jsonl) in order: baseline, update, update, baseline. The four trials, two profiles and a separate pilot matched the [previous reference](engine-agy-clock.jsonl) for all 170 compressed history blocks, the checkpoint digest, private state, recent trail and 1,485,636 new incidents in order. Reopening reproduced those results. An active desktop can affect timings. The 38.45-second pilot overlapped builds and other studies and is excluded from the comparison.

The older `frontier-81` world at hour 93,913 has 14,188 living residents. It predates the newer settlement streets and scouting parties. Two newer towns suggested that failed searches might be costly. **The mature world made only 18 failed searches in 168 measured hours** (23,706 cells; 4.19 ms summed over workers). The 307,615 successful searches examined 20,679,063 cells and took 6.89 worker-seconds. Worker timers overlap, so these figures cannot be subtracted from elapsed time.

In a separate instrumented run of the update, the passes between the start of pairing for lessons and the end of arranging drying took 6.61 seconds in total. The three longest were arranging treks (1.49 s), pairing for lessons (1.12 s) and arranging drying (1.12 s). The subsequent individual decision passes took 5.32 s for parallel work and 5.76 s to finish in resident order. Trace the decisions still made serially before changing the worker count. Other work ran during profiling. These observations rank costs within a run.

### Reproduction

Follow [the saved clock procedure](../TECHNICAL.md#check-the-saved-clock-after-agy) for the mature world only. Use separate disposable copies of the same audited prefix, which predates the private roof-memory fix. Build the observer, then the Release host. Use Windows x64, .NET 10.0.16, server GC, eight logical processors, an 8 GiB heap limit and tiered compilation disabled. Start at 93,913 with no hours replayed. Warm up two hours. Time 93,916 through 94,083, including the `Recent()` view and living count each hour, then wait for the background checkpoint to finish. Reopen from 94,080 and require exactly three hours of replay. Startup and verification are outside the timer.

For the search profile, collect elapsed ticks and dequeue counts per thread inside `Valley.Search`, dividing successful calls from exhausted searches. For the separate timing of individual passes, record elapsed wall time at their boundaries in `World.AdvanceHour`. The remaining decisions include the resident-order loop that appends the workers' incidents. Both profiles include publication, saving, `Recent()` and materializing the public roster for the living count. Keep both profiles separate from the comparison.
