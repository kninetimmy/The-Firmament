# Who has to wait for an earlier resident?

**Investigate caravan travel first.** In a mature week, 43,047 overland caravan decisions stopped their groups. That left another 95,737 decisions for the serial pass. This was the largest combined cost in the trace. A traveller can walk, dig a well, plant an orchard or reserve food through the [same decision](../src/Firmament.Core/World.Caravans.cs). Only some outcomes are private.

The eight-worker control took 25.47 seconds, including 0.89 seconds waiting for the checkpoint. Historical pace allows seven seconds. The one-worker control took 33.72 seconds. These are single observations on the same build. The [earlier 31.10-second mean](failed-walks.md#where-the-mature-week-goes) came from a different series. This study changes no simulation rules or worker settings in the application.

## How the queue forms

[Planning groups](../src/Firmament.Core/World.ParallelDecisions.cs) link nearby residents, children with carers, and some travellers with their home camps. Each worker follows birth order within a group. When a decision could affect shared resources, the worker stops. That resident and the rest of the group wait for the [ordered pass](../src/Firmament.Core/World.cs). That pass also puts the workers’ journal entries in order.

In 168 measured hours, workers finished 1,982,646 of 2,396,191 living residents’ turns. The remaining **413,545 turns (17.3%)** comprised 145,509 first stops and 268,036 later turns. There were no stops for nearby fire. The count is taken before births at the end of each hour.

| First choice that stopped a group | Stops | Later turns | Time on first turns | Time on later turns |
|---|---:|---:|---:|---:|
| Overland caravan | 43,047 | 95,737 | 1,120 ms | 1,268 ms |
| Other group travel | 8,600 | 53,867 | 77 ms | 449 ms |
| Seek cover | 44,808 | 44,065 | 175 ms | 360 ms |
| Pack surplus | 21,649 | 26,952 | 119 ms | 109 ms |
| Request a reserve meal | 10,279 | 13,200 | 30 ms | 42 ms |

These are the five most frequent stops in the second trace. Times cover whole `Decide` calls, including perception and any unsuccessful checks before the selected action. They measure work done in order. A final goal can carry over from a previous hour, so the goal alone cannot prove that the action was safe to move.

## Which decisions read earlier work?

- **A child follows an actual step.** Of 113,713 later calls to `Accompany`, 83,294 used a carer whose plan was also made in the ordered pass. The child needs that plan even if neither person consumes anything.
- **A camp can already be busy.** In 569 decisions a work check encountered a reservation added since the ordered pass began. Another check in [camp stocking](../src/Firmament.Core/World.CampStores.cs) found an earlier packer for the same base on 349 turns. These counters can overlap. One shared bed permits one worker. Meal requests also preserve insertion order because [allocation](../src/Firmament.Core/World.Reserves.cs) picks a starting position in the waiting list.
- **A successful check can go stale.** On 496 first stops the serial pass selected a different branch: 491 started with animal work and five with hunting. Of those, 430 ended on a path normally allowed on a worker. [Wild animals and browse](../src/Firmament.Core/World.Animals.cs) can be consumed elsewhere in the same region. The count shows a change of branch; it does not identify the precise resource lost on each turn.
- **A potentially shared action may finish privately.** Of 44,808 groups stopped by `SeekCover`, the first turn added a camp work reservation 6,447 times. Private shelter work does not enter that count. Of 43,047 caravan stops, 24,213 ended with `FollowedRoad`, 241 with `DugWell` and 117 with `PlantedOrchard`.

Of the later turns, 252,070 ended on a path workers can normally execute **given the right inputs**. Among these were 498 turns that encountered a newly reserved camp job. Moving the whole group ahead of its first shared decision would risk changing what those people saw.

The first trace spent 3.74 seconds in the ordered loop, including 3.25 seconds inside serial decisions and 0.24 seconds appending 584,744 batches of worker incidents. Of the later turns on worker-eligible paths, seeking cover took 824 ms, looking for food 321 ms and continuing a timber expedition 249 ms. The second trace took 4.73 seconds in the loop, including 4.24 seconds inside decisions. Timers, collection pauses and other machine activity affect these numbers. Neither trace measures a speedup.

**Next experiment:** identify caravan steps that read only stable inputs and change only the traveller. Keep wells, orchards, hunts, claims and changes to shared sites in order. Require the same replay checks before considering a change. Even removing the measured serial loop entirely would leave most of the gap to Historical pace.

## Reproduction and checks

Follow the [saved week procedure](failed-walks.md#reproduction) on `ba68096` with the same audited `frontier-81` prefix (seed 72486251, hour 93,913, 14,188 living). This older fixture predates the private roof-memory correction. Use a fresh disposable copy for each run. Build the observer before the Release host. Use Windows x64, .NET 10.0.16, server GC, eight logical processors, an 8 GiB heap limit and tiered compilation off. Warm up two hours; measure 93,916–94,083 including `Recent()`, the living count and checkpoint completion.

Run the ordinary control, two separately instrumented copies, then a control with only `DecisionWorkers` forced to one. Keep eight logical processors for the other passes. [Measurement rows](decision-order.jsonl) use milliseconds for decisions and seconds for the saved clock totals.

1. In the first trace, mark the first failed worker choice per group in `PlanGroups`. Record a fire stop separately. Time the ordered loop from just before `SummerThirst` through the wage checks. Time each serial `Decide` and worker `AddRange` separately with `Stopwatch.GetTimestamp`. Label each serial choice by its construction site in `World.Decisions.cs` or `World.Timber.cs`, keeping the `Independent` flag. Label arranged hours, following a carer, feeding and handing over food separately; these return before the flag check. Count a carer as earlier in the serial pass only if their serial call has already started.
2. In the second trace, carry the first declined choice’s label down the remaining linked list of that group. Group the times by this initial choice. Count new camp reservations by the change in `campWork.Count`. For positive `ContainsKey(index)` checks in shared camps, settlements, timber and animals, exclude keys already present at the start of the serial pass. Count at most one hit per turn. Count a positive same-base `packers.Any` in `CanStockCamp` the same way.
3. All four runs opened with zero replay. Each reproduced **1,485,636 new incidents in order**, the recent trail, [private state](../tests/Firmament.Tests/DeepState.cs), all 170 compressed history rows and the hour 94,080 checkpoint receipt. All four reopened with three hours of replay, 14,333 living residents and the same state and history. The private digest uses this build’s fields; compare it within this series.
