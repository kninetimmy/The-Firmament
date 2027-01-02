# The Firmament · From the first hungry person to first contact

[Vision](README.md) · [Technical design](TECHNICAL.md) · [Working here](AGENTS.md)

**Current build:** [Alder Vale](TECHNICAL.md#run-alder-vale) supports [thirty founders](#thirty-founders), [recovery after interruption](#the-same-hour-twice), [the first expedition](#the-first-expedition), [learning by watching](#a-witnessed-crossing), [forgotten camps](#a-forgotten-camp), [seasons](#a-year-in-alder-vale), [investigating a decision](#the-last-four-hours), [three clock speeds](#one-summer-at-three-speeds), [four map scales](#the-forest-and-the-forager), [the first shelter](#the-missing-fork), [a planet with oceans](#the-eastern-spring), [the first migration](#three-people-and-one-pear), [food on dry banks](#the-dry-bank), [shared roofs](#the-shared-roof), [teaching](#the-hour-cora-stopped), [finite lives](#what-zev-remembered), [the timber trail](#the-timber-trail), [births and caregiving](#a-third-of-a-pear), [shared care](#one-step-from-iris), [adult food sharing](#the-last-pear), [food storage](#three-steps-from-home), [the first fire](#the-last-bough), [river journeys](#beyond-the-last-bed), [route teaching](#the-same-tree-twice), [carrying fire](#two-embers-at-the-ford), [shared camp food](#a-meal-under-joris-roof), [a new age after extinction](#the-stones-dina-left), [camp councils](#who-gets-the-last-pear), [camp births](#the-shared-cradle), [reclaimed homes](#the-beam-rae-left), [multi-day timber expeditions](#two-stops-and-a-new-home), [shared woodpiles](#the-pole-next-door), [timber regrowth](#the-fifth-harvest), [sharing a spare pole](#a-pole-for-jori), [choosing between food and water](#ari-at-the-pears), [comparing food memories](#bela-remembers-six), [trust](#the-second-request), [barter](#a-pole-for-a-meal), [customs and settlement records](#what-mina-took-with-her), [turning back for camp](#one-hour-to-spare), [seasonal blackberries](#four-berries-in-memory), [farming, herds and regional weather](#the-storm-at-aris-field), [council tallies](#the-marks-una-left), [aspirations, expeditions and boats](#beyond-the-founding-river), [overland migration and ocean settlements](#two-votes-across-the-sea), [a large coastal village](#the-first-hundred-and-the-first-250), [dated trade reports](#two-steps-to-market), [caregiver trade](#an-hour-before-the-offer), [paid work and apprenticeship](#a-wage-and-an-apprentice), [neighbor meals](#a-third-for-a-neighbor), [return visits to market](#a-return-to-market), [drying racks](#two-portions-on-one-pole), [pottery](#the-pear-and-the-goat), [pottery workshops](#the-potters-wage), [copper smelting](#the-bead-and-the-unfired-pot), [durable tools](#the-third-portion), [textiles](#one-more-step-in-the-snow), [construction materials](#the-pane-that-outlived-three-roofs), [irrigation](#the-last-measure-downstream), [crop selection](#three-generations-of-seed), [pack goats](#a-pear-for-the-pack-goat), [reclamation](#back-on-the-old-foundations), and [soil fertility](#the-year-of-the-clover). The numbers below are build order, not dates when the inhabitants must discover anything.

**Desktop finish line:** [open a local world](#the-desktop-observer), follow someone worth caring about, leave it alone overnight, and come back to a history you can investigate. The people can learn, forget, organize, disagree, die out, misinterpret a physical signal and propose a way to see farther. Every meaningful change leaves evidence. Nobody needs to pray successfully, buy a rover or answer the phone for the world to work.

**Current milestone:** [Technology and industry](#5--technology-and-industry). The [Phase 4 evidence](#phase-4-exit-evidence) follows the replacement of a founding generation, paid work and apprenticeship, including histories where the arrangement collapses. Different communities can make discoveries in different orders, pass them on or lose them.

**Next engineering work:** [The mature clock](docs/camp-upkeep.md). Travellers can now [plan private steps early](docs/decision-order.md). A camp can keep its farming history after the ground has fully recovered. Measure how much of an hour still goes to visiting old sites in a world with streets and territories. Keep private state, journal order and checkpoint recovery identical. Historical pace allows seven seconds per saved week.

**Simulation evidence:** [Ten techniques a neighbor can teach](docs/learned-trades.md) covers a first step in each of 5.15–5.24. A clay wrap can save a summer meal. A paddle wheel can turn a mill. An experiment with a loose lid still leaves the steam engine to invent. [What the claim is worth](TECHNICAL.md#what-the-claim-is-worth) follows a boundary vote to a meal supply, a failed crossing to the next crew decision, and an idle hull to the beach. The broader milestones below remain open.

## Tonight

**Build one observable causal loop: a hungry person goes somewhere for a reason.** An understandable five minutes is worth more than a thousand years of unexplained dots.

**Verified · `5c80a61` · seed `1407` · rules `valley-1`.** [Run the fixture and compare a replay](TECHNICAL.md#run-alder-vale). Four foragers share two finite patches. Watch Ana, then check Bram's trail.

| Hour | Observer evidence |
|---|---|
| 4 | Cora and Bram both claim the final currant portion. Only Cora eats. |
| 5 | Bram changes direction. The map shows an empty bank; Ana still remembers one portion. |
| 9 | Ana sees the empty bank and chooses the pear grove across the ford. |
| 21 | Ana eats. Her hunger falls from 60 to 0. |

All four simulation tests passed. In Chrome, selection, follow, pan, zoom and pause/resume left the complete state and event sequence identical to headless replay at hours 5, 9 and 21. Pause held through a clock interval. After the last tab closed, the host continued from hour 22 to 25 and still matched replay.

**Limit of the [first build](docs/alder-vale.png):** the food supply was finite. The [Genesis fixture](#the-first-week) now supports a comparison with regrowth.

### Acceptance criteria

1. **Establish the project.** Inspect the new repo and its instructions. Confirm C#/.NET 10, one local ASP.NET Core host and a TypeScript/PixiJS viewer, plus the initial build and test packages proposed in [the technical design](TECHNICAL.md). Adopt the repo's Git workflow. Work on a feature branch. Document the exact commands once they actually run.
2. **Create a disposable valley.** One reproducible seed, a small top-down grid, water or rock that blocks a path, cover, two recognizable food patches and a handful of visible foragers. Begin with a tiny fixture, not the permanent universe.
3. **Make one decision matter.** Hunger rises. A person perceives nearby food, remembers a patch, chooses a reachable target, travels, takes a finite portion, eats and recovers. If the patch is empty they learn that and reconsider. Two people cannot both eat the last portion.
4. **Watch it.** Serve one page from the local host. Draw original, readable placeholder shapes with distinct silhouettes. Pan, zoom, pause, resume and select a person. Show their goal, remembered evidence, outcome and a short event trail. No order-giving controls.
5. **Prove it.** Run the same fixture to the same tick headlessly and while selecting, following and zooming. Compare causal state and significant events. Exercise the last-portion conflict and a stale memory. Show the owner the resulting behavior in the browser.
6. **Leave a clean handoff.** Record the verified run, build, test, single-test, formatting, lint and type-check commands that exist, where to open the viewer, the demonstration seed, results and the next unfinished gate. Commit the coherent slice under the repo's instructions.

**Tonight is successful when:** pointing at a moving person and asking “Why is she going there?” produces a true, comprehensible answer, and watching does not change it. If time runs short, finish and verify the headless choice before expanding the interface.

**Deliberately later:** long-lived saves, polished art, government, model calls, sensor integration, an iPhone build, platform architecture and robotics. Don't make the first person's dinner depend on any of them.

## Performance as the world grows

**Slow the clock before simplifying a person.** Someone beyond the edge of the map still notices a missing meal, remembers who promised it and can act on that memory. A distant town can be drawn as one dot. Its residents still make their own decisions. Population, distance, device speed and observer attention must never reduce anyone's capabilities.

### First delivery: reopen a mature world

Start the benchmark suite with a small control and a disposable copy of a mature save. Record the build, hardware, seed, rules, last committed hour, population, journal length and checkpoint age. Measure time to the first usable, verified view, peak memory and time spent in each recovery phase. Show the current phase, elapsed time and verified progress against the total. Estimate time remaining only when there is enough evidence.

Investigate how to trust a [checkpoint and its journal](TECHNICAL.md#durable-time-and-the-right-to-get-things-wrong) without replaying the whole civilization on every open. Prove that a clean stop and an interruption both restore the same state, ordered history and next decisions as an uninterrupted run. Test damaged checkpoints and journal entries on copies. Preserve the original, reject unverifiable state and retain a full audit from founding. Never count an early loading screen as a successful open.

**[Recovery baseline](TECHNICAL.md#measure-verified-recovery) · `0f617c9`.** Median of three fresh Release hosts per save on Windows x64, Ryzen 7 5700X3D, 64 GiB RAM, .NET 10.0.16. The benchmark used `DOTNET_PROCESSOR_COUNT=2`, `DOTNET_GCHeapHardLimit=180000000` (hexadecimal, 6 GiB) and `DOTNET_GCConserveMemory=5`. A separate census was running and the large preview stayed loaded. Both saves had a checkpoint at the last committed hour.

| Seed and rules | Hour | Living | Ordered incidents | Time to first verified map | Peak resident memory |
|---|---:|---:|---:|---:|---:|
| 1422 · `frontier-48` | 48 | 30 | 659 | 1.14 s | 96.4 MiB |
| 2174 · `frontier-65` | 16,365 | 510 | 2,928,145 | 49.27 s | 1.47 GiB |

On 2174 the database check took 0.23 s, reading the checkpoint 0.36 s and comparing it with replay 0.18 s. Replay took 47.90 s, including 45.68 s advancing hours and 1.42 s matching incident batches. The map request and decoding took 0.28 s. Peak memory ranged from 1.45 to 1.98 GiB. The source file stayed byte-identical. To reach ten seconds, investigate how to verify earlier history without running every decision again.

A separate weekly save reopened at hour 170 after a clean stop and after an interruption with pending SQLite writes. Both matched the uninterrupted state and 2,369 ordered incidents. The next hour also matched in the weekly replay test. Damaged checkpoints, batches and totals failed verification.

**[Authenticated cache experiment](TECHNICAL.md#test-a-local-recovery-cache) · `8b44de6`.** Can we keep the readable accounts from a successful audit and skip decisions we have already checked? Three paired trials per save used the same hardware and runtime limits as the baseline. Each process encoded and decoded the first map update locally. These timings exclude HTTP and browser drawing. Normal host startup still runs the full audit.

| Seed and committed hour | Full audit | Cached open | Create cache | Extra disk space | Peak memory, audit → cache |
|---|---:|---:|---:|---:|---:|
| 1422 · 170, checkpoint 168 | 821 ms | 605 ms | 84 ms | 440 KB | 70.4 → 62.8 MiB |
| 2174 · 16,365, checkpoint 16,365 | 50.19 s | 7.54 s | 3.93 s | 488 MB | 1.43 → 1.60 GiB |

Medians above. All three cached opens of 2174 took 7.51–7.83 s. Every trial matched the clock, complete state and ordered history on open, then matched state and new incidents after one hour and one day. The same checks passed for a suspended second age on 1427 and a weekly `frontier-70` save on 2573. The original files stayed unchanged.

The first cache needed 488 MB beyond the 203 MB mature save, and even a suspension invalidated it.

**[Reopen after later saves](TECHNICAL.md#test-a-local-recovery-cache) · `a31df9e`.** The experiment now verifies earlier records, reads the current clock and replays just the hours added since the audit. Standard incident labels come from their numeric action codes. Custom labels and full accounts remain in the cache.

| Seed | Cached → committed hour | Hours replayed | Full audit | Cached open | Create cache | Extra disk |
|---|---|---:|---:|---:|---:|---:|
| 1422 | 170 → 338 | 168 | 912 ms | 1,012 ms | 95 ms | 375 KB |
| 2174 | 16,365 → 16,389 | 24 | 48.94 s | 9.17 s | 3.61 s | 413 MB |

Medians of three paired headless trials under the same limits. Each copy recorded two new clock inputs. The small world crossed a weekly checkpoint and was quicker to audit from founding. On 2174 cached opens took 9.07–9.25 s. Median peak memory rose from 1.40 to 1.68 GiB. Decoding the snapshot took 5.03 s; checking saved history and replaying new hours took 2.53 s. All 2,934,599 incidents, the suspended clock and the following day matched. The original save stayed byte-identical.

A clock change alone required zero simulated hours. On `frontier-70`, a cache from hour 166 matched full audits before, at and after checkpoint 168. The study still reads the entire old journal. Normal host startup and the save formats are unchanged.

**[Opt-in host recovery](TECHNICAL.md#opt-in-to-cached-recovery) · `04977f5`.** On a closed copy of 2174, the first `--recovery-cache` open audited 16,365 hours and built a 413 MB snapshot in 56.68 s total. After four more saved hours, three fresh hosts reached a decoded `/api/map` response in 8.61, 8.57 and 8.71 s. Median peak resident memory was 1.67 GiB. A separate full audit at hour 16,369 took 51.69 s. These times include HTTP on loopback and exclude browser drawing. Hardware and runtime limits matched the baseline.

All three hosts replayed exactly four hours. The map contents and person 0’s journal matched the full audit, with 510 living residents and 2,929,490 incidents recorded. The original file stayed byte-identical. On a separate weekly control, recovery matched headless replay after an abrupt stop with pending SQLite writes. A lost key or damaged cache caused a full audit. A damaged journal stopped startup without changing the save.

The cache is optional. Worlds in formats 1 to 4 still audit from founding by default. [New worlds](#e2--write-the-checkpoint-behind-the-clock) open from a checkpoint. A cache refresh adds work to the first opt-in open after another 168 simulated hours. The ten-second result covers this four-hour replay on 2174; larger worlds and longer intervals still need measurements.

#### E1.5 · Storage and recovery

**The map appeared in 29 seconds. The first hour took another 11 minutes.** On seed `72486251` (`frontier-81`), the host reopened the suspended world at hour 93,913 with 14,188 living residents and 219,219,703 incidents. The [headless study](TECHNICAL.md#measure-storage-and-resume-costs) used disposable copies and build `105f627` with counters. Three cached opens reached the decoded map in 29.13–34.61 seconds. The median was 29.43 seconds, including 16.13 seconds decoding the cached state. Median peak resident memory through the map was 2.03 GB.

The host verified the cache and earlier SQLite records without decoding an archived incident page. When the clock resumed, the first boat-material and fishing lookups each rebuilt a record of past withdrawals from the entire journal.

| Hour 93,914 | Incidents examined | Pages decoded | Elapsed |
|---|---:|---:|---:|
| Boat materials | 219,219,852 | 53,520 | 331.93 s |
| Fishing | 219,220,082 | 53,520 | 328.67 s |

The two scans accounted for **99.82% of the 661.81-second first hour**. Each expanded 4.03 GB of incident blocks into 32.09 GB of data, one page at a time. Another page served the new batch. The next 25 saved hours had a median of 540 ms. This was one continuation. At hour 93,939 the clock, state, recent trails and all 244,721 new incidents in order matched the earlier profile. The [saved-week benchmark](#a-saved-week-with-14188-living-residents) excludes the first two hours as warm-up, so its average misses this delay.

**Disk footprint.** The 1.97 GB SQLite file contained 1.76 GB of compressed history and a 138 MB checkpoint at hour 93,912. The optional cache added 5.37 GB. Keep the first map, first resumed hour and ordinary hours separate in E1.6. Test whether retaining the last verified withdrawal at each site avoids both scans without changing the next catch.

**A smaller save still needs room to reopen.** At year ten on seed `1422` (`frontier-48`), format 4 reduced the weekly SQLite file from 7.11 to 1.83 MB compared with format 3. Both contained the same 98,243 incidents. A full audit also used 1.42 MB for the temporary journal and 2.47 MB for historical replay at the first map. The optional recovery cache took another 2.27 MB to keep.

| Format 4, weekly checkpoints | Incidents | SQLite | Cache file | Audit to map | Cache to map |
|---|---:|---:|---:|---:|---:|
| Year 1 | 9,584 | 0.21 MB | 0.43 MB | 1.45 s | 0.87 s |
| Year 5 | 49,408 | 0.93 MB | 0.99 MB | 2.45 s | 0.92 s |
| Year 10 | 98,243 | 1.83 MB | 2.27 MB | 3.79 s | 0.89 s |

Times are medians of three fresh processes per path. The table uses a paused clock with a cache at the committed hour. In a separate comparison at year ten, a suspended world took 0.91 seconds to reopen with a current cache and 1.97 seconds with a cache one week behind. All 18 audit and cache pairs matched at open and through the next 48 hours.

### The engine study

Rust is the leading candidate for a future simulation engine. Keep C# as the reference through the decision at E4. Use the cheapest experiment that can answer each question. See the [E1.6 rankings by workload](#e16--rank-engine-costs-by-workload).

| Stage | Work | Evidence before proceeding |
|---|---|---|
| E1 · Measure | E1.1 builds repeatable test worlds. E1.2–E1.5 measure CPU time, memory, population and history growth, [storage and recovery](#e15--storage-and-recovery). | E1.6 ranks the costs of an ordinary hour, a checkpoint and a historical visit separately. Name the workload and the limits of each measurement. |
| E2 · Improve C# | Test the leading costs one at a time. Candidates include separating living residents from historical identities, sharing unchanged snapshot data, scheduling predictable events and dividing independent work across cores. | Rerun the same cases after each change. Match decisions, causal state and ordered incidents, including after reopening a real save and with different worker counts. |
| E3 · Try Rust | Compare one expensive workload in the original C#, improved C# and Rust using equivalent algorithms and inputs. Measure native work and the cost of transferring data separately. | Show the effect on the whole saved hour. If promising, reproduce an early headless ruleset and find the first differing decision, if any. |
| E4 · Decide | Compare retaining C#, moving a measured workload to Rust and building a Rust engine alongside C#. | Weigh throughput, memory, portability, maintenance and the work of preserving existing worlds. A migration needs a separate decision and a reversible handoff. |

**First E3 trials · `a7e99b5`.** Camp observations, food searches and routing matched the C# reference across 52 runs from a mature save. After warm-up, the routing trial with 14,188 residents averaged 297.43 ms per saved hour with improved C# and 296.84 ms with Rust. The 0.2% difference was within run-to-run variation. The 24-hour windows excluded weekly checkpoints and browser rendering. Keep C# for the desktop release. Revisit E3 when profiling identifies a new bottleneck; require a repeatable reduction in time per saved hour and matching replay before adopting Rust at E4.

#### E1.1 · Start with the workload

For a population question, [place the residents directly](TECHNICAL.md#measure-population-scale) and let the usual rules run. For a question about age, hold the living population steady and vary one cost: former residents, remembered routes, abandoned plots or journal volume. Generate only the records needed for that test. A large clock reading alone creates none of those costs.

Use a [naturally developed week](#a-saved-week-with-14188-living-residents) when a decision depends on accumulated experience, a synthetic result disagrees with a real world, or the claim concerns saving, recovery or replay. Require a longer run only when the missing history could change the answer. Any future policy for consolidating ancient records must first prove exact continuation on a copy. The current audit from founding stays in place.

**First-day evidence · `2326`, `frontier-81`.** Two measured runs per layout started with 25,000 residents. On dispersed banks three children arrived at hour 23; the day ended with 25,003 people and 155,419 incidents. On crowded banks it ended with 25,000 people and 143,080 incidents. Each layout reproduced its own warm-up snapshot and ordered journal. These tests cover the first 24 hours in memory. They establish no sustained population limit or saved-clock speed.

**The same day with more former residents.** The [population study](TECHNICAL.md#measure-population-scale) held 1,000 living people and 625 adjacent pairs of homes fixed on `2326`, `frontier-81`. Each former resident added a record and a bare plot. After excluding just those records and plots from the comparison, the starting state, final state and all 7,319 incidents in order matched the control. Nobody was born during this day.

| Former residents | Median time for 24 hours | Median simulation thread allocations |
|---:|---:|---:|
| 0 | 49.0 ms | 63.6 MB |
| 10,000 | 150.9 ms | 168.8 MB |
| 100,000 | 932.4 ms | 1,115.9 MB |

Three Release runs per case after warm-up, largest first, two logical processors, tiered compilation off and a 6 GiB managed heap limit. The day took about 19 times as long with 100,000 former residents. These figures cover `World.Advance` only. The study generated no old journal or accumulated memories.

#### E1.2 · CPU cost of a simulation day

**Retaining former residents makes many hourly jobs more expensive.** The [CPU study](TECHNICAL.md#profile-one-simulation-day) split each hour into 41 intervals at `3e562fc`. On the same 1,000-person day, travel planning and assigning work together accounted for about one third of the extra simulation-thread cycles when the world retained 100,000 former residents and their plots.

| Share of the added cycles | Smaller case first | Larger case first |
|---|---:|---:|
| Plan treks and caravans | 16.8% | 17.6% |
| Assign work from drying through construction | 16.0% | 15.6% |
| Check roofs for weathering | 7.9% | 8.1% |
| Decide individual actions | 6.5% | 5.9% |
| Arrange sea crossings | 5.6% | 5.0% |

The same five operations led in both orders. The nearby-person index illustrates why: both days rebuilt it 21 times. Each rebuild visited 1,000 records in the control and 101,000 in the larger case. In a separate measurement, rebuilding took 0.9% and 9.0% of the respective days' cycles. Those costs already count toward the operations that requested the index. Weathering also checks every personal plot, even a bare site with no roof.

**A larger living population has a different cost.** With 25,000 living residents and no former residents, the individual decision loop took 53.4% of the day's cycles. Applying arrivals took 12.3% and revealing food patches took 7.9%. This is a separate workload. All four cases matched their unmodified snapshots and ordered journals, including the three births in the larger living population.

#### E1.3 · Temporary allocations and retained memory

**Even a person who died years ago cost 224 bytes an hour in four job searches.** At `0134b55`, the compiler allocated objects to hold variables for later searches before checking who could sail or work. [Four loops](TECHNICAL.md#measure-allocations-and-retained-memory) spent 104 bytes per person on crossings and 40 each on drying fruit, building racks and staffing pottery workshops. With 100,000 former residents that adds **537.6 MB per day**, 51% of the extra allocations. All three 1,000-person cases produced the same 7,319 incidents.

**Keeping the history has a separate cost.** The extra 100,000 people and bare plots added 69.31 MB to the managed heap at the start. After collection, the heap grew by 8.22 MB over the simulated day, compared with 2.51 MB in the control. Those figures cover the whole world, including new incidents. The 25,000-person living population added 56.34 MB during its day. These synthetic worlds have no long journal or generations of memories.

**Check against the saved week.** At `33bf0d1`, searches capture their inputs only when someone qualifies. With 1,000 living and 100,000 former residents, daily allocations fell from 1,115.95 to 572.97 MB. With 25,000 living and no former residents they fell from 1,613.99 to 1,479.59 MB. Net heap growth was unchanged in all four cases. All 12 measured days matched their reference snapshots and ordered journals. The [mature week](#a-saved-week-with-14188-living-residents) had only 2,663 former residents at the start, so the saving there was much smaller.

#### E1.4 · Population and history growth

**Four times as many people took seven times as long.** On seed `2326` with `frontier-81`, the same headless build advanced a dispersed population of 25,000 through its first day in 2.60 seconds. With 100,000 it took 18.42 seconds. Eighteen children arrived that day. All three runs agreed on the final state and the order of all 769,617 incidents.

| Living at the start | Median day | Allocated during the day | Fruit patches at hour 24 |
|---:|---:|---:|---:|
| 127 founders | 6.5 ms | 8.44 MB | 32 |
| 1,000 | 47.1 ms | 58.21 MB | 32 |
| 2,000 | 105.7 ms | 115.69 MB | 36 |
| 5,000 | 330.1 ms | 287.96 MB | 76 |
| 10,000 | 863.2 ms | 586.01 MB | 579 |
| 25,000 | 2,597.5 ms | 1,479.59 MB | 1,610 |
| 100,000 | 18,420.4 ms | 7,714.34 MB | 20,178 |

The [scaling study](TECHNICAL.md#separate-population-growth-from-history) used `105f627`. All 135 measured days matched their own reference histories. The table shows three Release runs per row after warm-up, largest synthetic population first. Doubling from 5,000 to 10,000 took 2.61 times as long, compared with 2.42 in the other order. The larger populations occupy different ground and find different food. These are first days in memory. The [saved week](#a-saved-week-with-14188-living-residents) remains the test of Historical speed.

**Finding one wild patch makes the engine copy the entire patch list.** At 100,000 residents, 20,114 wild discoveries copied 202,801,335 patch references. Appending those patches allocated 1.62 GB and took 0.28 seconds in the instrumented day. Individual decisions took 10.77 seconds, including collection pauses. Profile the decision loop first when investigating elapsed time on this workload.

**Holding 1,000 living residents fixed** let us vary one cost at a time:

- **Former residents.** With 0, 10,000 and 100,000 former residents and their bare plots, the day took 46.7, 131 and 735 ms. The same 7,319 incidents occurred in the same order.
- **Abandoned frames.** With 10,000 former residents, 79 people looked for a home. Adding 1,000 distant frames produced 79,000 candidate checks and 5.06 MB of temporary allocations inside the search. Nobody claimed a frame. The engine allocated two objects for each candidate before checking the distance.
- **Journal.** Adding 100,000 copies of founding incidents retained another 34.58 MB at the start. At hours 6 and 22 the first boat-material and fishing lookups each read the whole journal. The scans grew from 1,882 and 5,671 records to 101,882 and 105,671. Together those hours took 7.00 ms with no copies and 16.32 ms with 100,000. Other hours varied enough to obscure the trend in whole-day timing.
- **Personal knowledge.** Giving each of the 873 added residents 1,024 familiar cells instead of one raised the median day from 47.56 to 53.98 ms. Water sightings fell from 2,022 to 61. On fixed routes, giving each coastal founder 23 remembered trees instead of one changed food-seeking incidents from 54 to 70. Median time went from 48.62 to 48.48 ms. Knowledge changes the decisions being measured.

**Next · E1.5.** Measure storage and recovery separately. Check how much of the journal the host reads on opening and on the first resource lookup after resuming a mature save.

### A benchmark for every new capability

Extend the existing [population](TECHNICAL.md#measure-population-scale), [save](TECHNICAL.md#measure-save-growth) and [live map](TECHNICAL.md#measure-the-live-map) checks. Keep a small repeatable comparison for everyday changes and longer runs for release evidence. Vary one pressure at a time where possible:

- **People and places:** compare sparse and crowded settlements, travel between regions and growing populations. Keep synthetic load tests separate from naturally developed worlds.
- **Time and history:** compare young and old worlds with similar living populations. Include deaths, abandoned sites, remembered routes and a growing journal. Measure the cost of one more year.
- **New capabilities:** measure both idle and busy cases. For metallurgy, vary the number of working furnaces and ore deliveries at a similar population. Track whether another idle settlement slows every resident's hour.
- **Observation:** compare a closed viewer, one viewer and multiple viewers at different zoom levels. Measure host work, transfer size, client processing and drawing separately.

For each new capability, identify what wakes it up, whose decisions it affects and what must survive a restart. Aim to make work grow with the people, places and events involved. Record the cost of doubling the workload alongside the feature's milestone evidence. Investigate unexpected growth before building more features on the same mechanism.

For each optimization, hold the starting state, rules and recorded inputs fixed. Compare causal state and ordered events with the reference build, including after reopening and with different observers. A different decision about the last pear fails the comparison. For intentional rule changes, keep the earlier replay and add a case for the new behavior.

### Order of investigation

| Order | Work | Evidence to look for |
|---|---|---|
| 1 | Verified recovery and progress | Separate the cost of opening the checkpoint from reading older history and replaying recent hours. |
| 2 | Memory and historical archives | Keep active memories available to decisions. Retrieve older records by person, place and date. Measure resident memory and storage growth independently. |
| 3 | Snapshots and saving | Reuse unchanged data. Measure ordinary hours and checkpoint stalls separately, preserving hourly durability and visible write failures. |
| 4 | Decisions and local searches | Profile individual and shared decisions. Test whether adding distant residents increases the cost of finding a nearby teacher or a meal. |
| 5 | Predictable events | Schedule growth, decay and other known deadlines where equivalent. Prove that an earlier storm, fire or interruption still changes the right hour. |
| 6 | Observer and network | Send the detail each view needs. Bound caches and queued updates. A slow tablet must never hold up a decision or lose journal history. |
| 7 | Deterministic parallel work | Test independent work across cores only where profiling justifies it. Vary worker count and preserve the winner and order of contested actions. |
| 8 | Endurance | Run unattended through many generations, reopen, investigate an old event and continue. Track missed deadlines, memory growth and recovery over time. |

**Use targets to choose the next experiment.** Start with the founding group and 1,000, 5,000 and 10,000 people. Explore 25,000 and 100,000 or more as evidence permits. Publish the supported range with its hardware, world age and active features. Keep workload sizes configurable and use the same rules at every size.

Initial goals to test: a verified open under 10 seconds, 24 saved simulation hours per second including checkpoints, checkpoint interruptions under 100 ms, and 60 frames per second on desktop and iPad. Investigate memory below 4 GB at 5,000 residents and 16 GB at 25,000. Work toward a 1,000-year unattended run with the history still inspectable. These are proposals; record results and revise them as the civilization grows.

### A saved week in a mature settlement

**`8576214` → `7116db2`.** The simulation reuses a route to water while the trail and known sources stay the same. It lists former residents whose plots still have a beam once per round of home claims, then checks occupancy at each person's turn. The save writer emits coordinates directly. The observer changes were outside this timing.

| Median of three Release runs per build | Before | After |
|---|---:|---:|
| Mean per saved hour including the checkpoint | 75.53 ms | 67.17 ms |
| Mean for the other 167 hours | 63.17 ms | 57.96 ms |
| Hour 60,144, including the weekly checkpoint | 2.26 s | 1.61 s |

The local fixture on seed `2326` (`frontier-68`) started at hour 60,042 with 1,876 living residents. It retained recent incidents and earlier river withdrawals. After two warm-up hours, it timed 168 hours through 60,212 on the recovery baseline machine with two logical processors and tiered compilation disabled. The preview and census stayed loaded. The four reference snapshots matched, including all 162,851 new incidents. The checkpoint and all 170 saved batches matched byte for byte across builds. Historical speed still needs 41.67 ms per saved hour.

**Full journal, checkpoint every hour.** The [saved clock study](TECHNICAL.md#measure-the-saved-clock) used closed copies of `2174` (`frontier-65`) from hour 16,365. One run per build averaged 260.70 → 209.62 ms per hour over hours 16,368–16,535. The clock thread allocated 5.01 → 3.46 GB over the week. Both builds reopened from founding with 513 living and 2,973,943 incidents. The complete snapshot digests matched across builds and the source stayed byte-identical.

The [scale study](TECHNICAL.md#measure-population-scale) matched all ten final snapshot digests across builds, including the synthetic 10,000-person day and the coastal village's first pot.

### A saved week with 14,188 living residents

**`eef2896` → `ab99d45`.** A timber seeker can follow the rest of a known walk until a discovery changes the trail. People looking for a spare pole or somebody to stay behind now check residents on their own cell and the four adjacent cells in person order. Earlier commitments still count.

| Seed `72486251`, `frontier-81` | Before | After |
|---|---:|---:|
| Mean per saved hour, including the checkpoint | 1,090.73 ms | 718.78 ms |
| Mean for the other 167 hours | 945.92 ms | 618.19 ms |
| Hour 94,080, including the weekly checkpoint | 25.27 s | 17.52 s |
| Clock thread allocations per hour | 696 MB | 519 MB |

One Release run per build on the recovery baseline machine, two logical processors, tiered compilation off, 6 GiB heap. The baseline shared the machine with other measurements. Treat the timings as indicative, especially the single checkpoint. Historical speed allows seven seconds for this entire week.

The local study resumed copies of the audited format 4 save at hour 93,913 with the host archive enabled. After two warm-up hours it timed 168 advances, saves and recent journal updates, excluding startup, network and drawing. Both builds replayed the extension from the verified starting point. The final state, clock, all 1,485,671 new incidents in order and the recent trails matched across builds. The smaller [saved clock controls](TECHNICAL.md#measure-the-saved-clock) on `1422` and `2174` also matched from founding.

**GPU assessment.** A separate profile of 24 simulated hours from the same starting state averaged 646 ms per simulated hour after the changes. Decisions took 236 ms, including searches; preparing the observer snapshot took 144 ms and allocated 288 MB. Walking searches across the whole hour took 87 ms. Regional updates, fruit growth, fields, herds, spoilage and fire together took 8.6 ms. These timings include nested calls.

Keep the CPU path. Even removing those environmental updates entirely would save about 1.3% before transfer and synchronization costs. Walks depend on individual trails, and decisions can depend on a guardian's planned step or an earlier claim. No GPU trial was run. Reconsider one when a large independent batch dominates.

**Observer snapshots · `937e344` → `81542db`.** At hour 93,913 the walking trails accounted for 208 MB of a 287.5 MB snapshot. The live map sends a step count. A snapshot now copies the coordinates only when a reader asks for them. Restoring a world still makes an independent copy immediately.

Snapshot allocations fell to 82.5 MB (71% less). The initial map and the next update for a different resident were byte-identical across builds. Repeating the saved week above gave 316 MB allocated per hour and 648 ms per saved hour, including a 17.28 s checkpoint. These are single runs. The clock, final state, ordered incidents and recent histories matched the earlier week. Full saves and requests for complete trails still pay the copying cost.

**Weekly checkpoint · `40b3b1e` → `85aaed1`.** At hour 94,080 the host saved the world and made a separate replay shortcut for browsing history. On the same disposable week, this hour took **17.54 → 11.74 s**. Mean time fell from 648 to 610 ms per saved hour. One Release run per build, two logical processors and a 6 GiB heap. Weeks without a shortcut have a different cost.

| Durable checkpoint at hour 94,080 | Before | After |
|---|---:|---:|
| JSON and staging | 3.96 s | 3.53 s |
| Brotli compression | 2.37 s | 2.39 s |
| SQLite replacement, inserts and commit | 1.04 s | 1.02 s |
| Total | 7.37 s | 6.95 s |

The host writes the numeric fields of each food sighting directly. Both files use that writer and the existing coordinate writer. For large replay shortcuts, one worker encodes JSON while the clock thread compresses and writes it in order. The shortcut took 3.85 s at hour 94,080. The clock waits for both jobs before advancing. The durable checkpoint alone still takes almost the entire seven-second budget for Historical speed over a week.

The two closed SQLite files were byte-identical, including 242 checkpoint blocks and 94,084 hourly journal rows. Both replays from the audited starting point matched the final state, clock, 1,485,671 new incidents in order and recent histories.

**Walking searches · `88cfe2f` → `fe0b1b5`.** A walking search now records the first route to each cell in one table. The next search on that thread can reuse the cleared table and queue. The clock thread allocated **309.5 → 296.4 MB per saved hour** in both comparisons of the same week. Each resident still searches only familiar ground.

The first pair averaged 734.71 → 619.35 ms per saved hour. With the builds run in reverse order, the averages were 619.02 → 612.05 ms and the checkpoint hour took 11.89 → 12.08 s. The baseline varied too much to estimate a reliable speedup. All four saves were byte-identical. Both builds replayed the first pair from hour 93,913 with matching state, clock and ordered incidents. Historical speed still requires 41.67 ms per saved hour.

**Crew and work searches · `fc24794` → `33bf0d1`.** The clock thread allocated **296.45 → 292.64 MB per saved hour** on the same headless week. Both builds replayed from hour 93,913 with matching state, clock, 1,485,671 new incidents in order and recent trails. The closed databases were byte-identical. The small control on `1422` also matched from founding.

| Saved clock | Before | After |
|---|---:|---:|
| Mean per hour, including the checkpoint | 679.60 ms | 667.34 ms |
| Mean for the other 167 hours | 580.93 ms | 597.87 ms |
| Hour 94,080, including the weekly checkpoint | 17.16 s | 12.27 s |

One run per build. The baseline shared the machine with other checks. The shorter checkpoint outweighed slower ordinary hours, so this comparison cannot establish a speedup. The week still took 112.11 seconds against a seven-second budget. Even the 167 ordinary hours took nearly 100 seconds.

### E1.6 · Rank engine costs by workload

**Two journal scans caused the longest wait. Individual decisions led the ordinary hour.** On the [14,188-resident save](#a-saved-week-with-14188-living-residents), the first boat material and fishing lookups took eleven minutes. The [saved week](TECHNICAL.md#measure-the-saved-clock) excludes that delay in its two warm-up hours. At `33bf0d1`, the 167 ordinary hours took 99.84 of the week's 112.11 seconds (89%). Historical speed allows seven seconds for the entire week.

The mature studies started from hour 93,913 on `72486251`, `frontier-81`. Each row ranks elapsed time within one headless workload. The builds and sample lengths differ.

| Workload | Largest measured costs, in descending order | Scope |
|---|---|---|
| Ordinary saved hour | Individual decisions 275 ms, observer snapshot 80 ms, camp visits 71 ms, saving 43 ms | Means over 24 hours at `88cfe2f`, before the walking and crew changes. Walking searches took 90 ms across the hour and overlap other work. |
| Checkpoint hour | Durable save 6.95 s, replay shortcut 3.85 s. Within the save: JSON and staging 3.53 s, compression 2.39 s, SQLite 1.02 s. | Hour 94,080 took 11.74 s in one run at `85aaed1` and wrote both snapshots. Other weeks can skip the shortcut. |
| First verified map | Decode cached state 16.13 s, check cache 6.08 s, check earlier history 3.19 s | Medians of three [cached opens](https://github.com/kninetimmy/The-Firmament/blob/3637bedad9ff3ede1730f6aff9a8be3c9dc9bf6b/docs/engine-recovery.jsonl) at `105f627`: 29.43 s to the decoded map, with no hours to replay. |
| First saved hour after that map | Rebuild boat material records 331.93 s, fishing records 328.67 s | One continuation at `105f627`. Each scan decoded 53,520 pages. Together they took 99.82% of 661.81 s. The next 25 hours had a median of 540 ms. |

**What scales.** On the [synthetic first day with 100,000 living residents](https://github.com/kninetimmy/The-Firmament/blob/80372c85609d585d17062725c042c3f9d7a13b09/docs/engine-scaling.jsonl) at `105f627`, median time over three runs was 10.77 s for decisions, 1.20 s for revealing patches and 1.07 s for arrivals. Appending patches allocated 1.62 GB but took only 0.28 s within discovery. With 1,000 living and 100,000 former residents, [travel and work planning](#e12--cpu-cost-of-a-simulation-day) led the added CPU cycles. Neither synthetic day includes saving. Track [allocation and retained memory](#e13--temporary-allocations-and-retained-memory) separately: the clock allocated 3.81 MB less per saved hour on the mature week, but timing varied too much to establish a speedup.

**Visiting a past hour.** A full audit built shortcuts every 336 hours on the [ten-year control](TECHNICAL.md#measure-a-historical-visit). A cached reopen restored the present without those shortcuts. With the live clock paused at 6,720, even going back one hour then required replay from founding.

| Visit on `1422`, `frontier-48` | Replay starts at | Leading costs | Total | Thread allocations |
|---|---:|---|---:|---:|
| Hour 6,384 after audit | 6,384 | Setup 71 ms, recent trails 18 ms, journal check 7 ms | 103 ms | 36.6 MB |
| Hour 6,385 after audit | 6,384 | Setup 68 ms, recent trails 17 ms, replay and checks 7 ms | 108 ms | 36.9 MB |
| Hour 6,719 after audit | 6,384 | Replay and checks 340 ms, setup 71 ms, recent trails 19 ms | 439 ms | 195.3 MB |
| Hour 6,384 after cached open | 0 | Replay and checks 1,141 ms, setup 57 ms, recent trails 18 ms | 1,223 ms | 909.2 MB |
| Hour 6,385 after cached open | 0 | Replay and checks 1,142 ms, setup 57 ms, recent trails 19 ms | 1,227 ms | 909.4 MB |
| Hour 6,719 after cached open | 0 | Replay and checks 1,224 ms, setup 53 ms, recent trails 18 ms | 1,299 ms | 953.5 MB |

Medians of three visits per case after warm-up at `105f627`, through local JSON decoding. Setup includes creating a private world and restoring any shortcut. [All 18 visits](docs/engine-visits.jsonl) matched uninterrupted play, including the full ordered journal and the observer response. The mature world still needs a visit timed with a large shortcut on disk and one without a shortcut. The control excludes live clock contention, network and drawing.

### E2 · Resume without scanning the journal twice

**The first catch came in the same hour. The observer waited eleven minutes less.** The recovery cache now carries the last withdrawal hour at each site, separately for fish and boat materials. A resident who cuts reeds for a cloak or takes driftwood for casks still leaves less for the next boat builder.

| Same [mature starting point](#e16--rank-engine-costs-by-workload) | `105f627` | `53355e2` |
|---|---:|---:|
| Verified map on the run that resumed | 29.13 s | 29.23 s |
| First saved hour, 93,914 | 661.81 s | 1.19 s |
| Combined wait | 690.94 s | 30.42 s |
| Incident pages decoded in that hour | 107,041 | 1 |
| Clock thread allocations in that hour | 294.33 GB | 0.59 GB |

One [headless continuation per build](TECHNICAL.md#check-the-first-saved-hour-after-a-cached-open) on `72486251`, `frontier-81`. Three cached opens at `53355e2` took 29.05–29.79 s to the first map. None decoded a page of incidents. The one page on resume served the new batch. The cache grew by 954,384 bytes. The comparison uses an earlier audited export; preparing the fixture and creating the cache are outside the timers.

At hour 93,914 resident 3,015 caught a fish and resident 10,420 finished a boat. The clock, state, recent trails and all 244,721 new incidents through 93,939 matched the earlier run. A separate saved week reproduced all 1,485,671 new incidents and the closed database digest after replay. It averaged 601 ms per saved hour including an 11.65 s checkpoint. The week excludes the first two hours. This result establishes no sustained speedup against the 41.67 ms target.

**A roof remembered.** On `2326`, `frontier-81`, a private snapshot at hour 64 lost a resident's last sighting of the roof at home. Two hours later the resident adopted a new camp instead of walking back. Recovery and replay now preserve that memory. The next 48 hours matched uninterrupted play, including every incident in order.

### E2 · The first walk after a discovery

A resident who discovers one more cell gets a new trail. For trails longer than 32 cells, the first search builds a set of familiar cells. Later searches reuse it until the trail changes. On the [14,188-resident week](TECHNICAL.md#profile-a-saved-week-of-decisions), building those sets took longer than searching for routes.

| `9ba49e6` · 167 ordinary hours | Mean ms/hour | MB allocated/hour |
|---|---:|---:|
| Individual decisions | 232.49 | 121.49 |
| Camp visits | 64.82 | 21.55 |
| Observer snapshot | 61.59 | 82.70 |
| Durable save | 29.79 | 3.35 |
| Walking across all callers | 68.52 | 44.35 |
| ↳ Build the trail index | 40.59 | 42.88 |
| ↳ Search from the current cell | 25.58 | 1.46 |

Walking overlaps the other work. The [profile](docs/engine-decisions.jsonl) counted 52,239 index builds covering 127,101,704 cells. The clock, final state, recent trails, all 1,485,671 new incidents in order and the closed database matched the earlier week. Hour 94,080 took 11.55 s, including 6.75 s saving and 3.99 s recording a replay shortcut.

**Size the set from the known trail.** At `92736ed` the set takes its initial capacity from the trail array. The same 52,239 builds averaged 18.85 ms and 16.80 MB per ordinary hour. The order in which a walker tries the four directions stays the same.

| Saved week without profiling | `9ba49e6` | `92736ed` |
|---|---:|---:|
| Mean ms/hour · original build first | 603.44 | 590.85 |
| Mean ms/hour · changed build first | 609.18 | 597.18 |
| Clock thread MB/hour · both pairs | 292.64 | 266.53 |

Both pairs saved about 12 ms and 26.1 MB of allocations per hour on this world. All four databases matched byte for byte. Reopening the first changed copy reproduced all 170 advances from the audited starting hour.

### E2 · Camp visits and distant memories

At hour 63 on `2326`, `frontier-68`, Kira Pike can still see the camp she saw an hour ago. She updates it, remembers another as it was at hour 60 and forgets the one she last saw at hour 15. Only the camp in view can tell her whether its roof still stands.

Across 167 ordinary hours in the [mature week](TECHNICAL.md#measure-camp-visits), residents kept 29,082,725 distant sightings. Sorting each sighting with its camp's founding index lets the simulation keep the original date without looking up the camp again. Only the current cell and its four neighbors need a fresh comparison.

| Same week | `486926a` | `d3d9a2f` |
|---|---:|---:|
| Camp visits · ms per ordinary hour, profiled | 67.90 | 55.64 |
| Of which sorting | 2.02 | 6.28 |
| Camp visits · MB allocated per ordinary hour, profiled | 21.55 | 15.89 |
| Saved clock · ms/hour, original build first | 590.51 | 578.38 |
| Saved clock · ms/hour, changed build first | 591.25 | 570.42 |

Sorting grew more expensive. Reading and updating sightings together fell from 51.68 to 35.02 ms per ordinary hour. Across [both comparisons](docs/engine-camps.jsonl) the clock allocated an average of 5.67 MB less per saved hour. All four databases matched byte for byte. Reopening the first changed copy reproduced the running clock, state and all 1,485,671 new incidents in order.

### E2 · One capture for two records

When a weekly checkpoint coincides with a disk replay shortcut, both writers need the same people, camps and trails. They keep different records. A historical visit needs the roof a resident remembers. A full audit reconstructs that memory from the journal.

The disk writer finishes first. The clock now reuses its capture, attaches the journal after paging and publishes only after the save commits. In-memory replay points keep a private copy so an observer editing a trail cannot change a later visit.

| Hour 94,080 on the [same mature week](TECHNICAL.md#compare-checkpoint-and-replay-work) | `afe173a` | `6eb25c0` |
|---|---:|---:|
| World captures | 2 | 1 |
| Walking trails copied | 34,020 | 17,010 |
| Process allocations during the hour, profiled | 980.23 MB | 687.91 MB |
| Checkpoint hour, original build first | 11.569 s | 11.469 s |
| Checkpoint hour, changed build first | 11.391 s | 11.378 s |

The second capture and its trail copies accounted for about 292 MB. The [two comparisons](docs/engine-checkpoints.jsonl) saved 100 ms and 13 ms at the checkpoint. Ordinary hours also varied, so the whole week's timing difference cannot be attributed to this change. All four databases matched byte for byte. A visit to the checkpoint matched the published state, including private roof sightings. Reopening the first changed copy reproduced all 170 advances and 1,485,671 new incidents in order.

### E2 · Encode the next checkpoint block while writing this one

A durable checkpoint compresses 4 MiB at a time. In the first trial the encoder paused after just 1 MiB, the threshold used for streaming replay shortcuts. Allowing the encoder to prepare one whole block cut the pause at hour 94,080 by **2.74–3.18 seconds**. The clock still checks available space and writes SQLite rows in order.

| [Saved week](TECHNICAL.md#measure-checkpoint-encoding) · 14,188 living at the start | `bde973b` | `c4e71b9` |
|---|---:|---:|
| Checkpoint hour · original build first | 12.002 s | 8.819 s |
| Checkpoint hour · changed build first | 11.561 s | 8.823 s |
| Ordinary hours · mean across both runs | 519.90 ms | 519.97 ms |
| All saved hours · mean across both runs | 586.93 ms | 569.38 ms |

In the [separate profiles](docs/engine-encoding.jsonl), writing the 242 state blocks took 6.34 s sequentially, 6.04 s with the replay queue and 3.62 s with one block of space. The historical visit matched, including private roof sightings. All four timed databases matched byte for byte. The first changed copy replayed 170 advances with all 1,485,671 new incidents in order.

### E2 · Copy long food memories when someone reads them

After warm-up, 16,858 people had 5,185,579 sightings of food patches between them. The live map shows one selected person's account. Preparing the roster still copied every person's list each hour, even when nobody was watching.

The simulation replaces a list when a sighting changes. A snapshot can therefore hold the old list privately and make an editable copy on first read. Short lists of up to 16 sightings still copy immediately, as does any list entering the world from a restore. A full checkpoint still reads every memory.

| [Saved week](TECHNICAL.md#profile-ordinary-snapshots) · 14,188 living at the start | `8c273b2` | `d3bdc9b` |
|---|---:|---:|
| Snapshot allocations per ordinary hour · profiled | 82.70 MB | 43.00 MB |
| Of which, people | 54.72 MB | 15.02 MB |
| Ordinary hour · mean across both runs | 518.60 ms | 462.42 ms |
| Checkpoint hour · mean across both runs | 8.99 s | 8.83 s |
| Saved hour · original build first | 566.75 ms | 512.57 ms |
| Saved hour · changed build first | 571.31 ms | 511.92 ms |

The week took **86.06 seconds**, down from 95.60 seconds. Both orders improved. All four timed databases matched byte for byte. Reopening the first changed copy reproduced all 170 advances, 1,485,671 new incidents in order, recent trails and private roof sightings. These headless runs exclude map requests and drawing.

### E2 · Copy only the camps a reader needs

At hour 93,915 the map listed 75,331 camps. Over the next 168 hours it reported 473 new camps and 156,262 edits, about 930 edits per update. The clock used to copy every camp, including the posts under every roof, before it knew whether anyone would ask for the map.

The clock now keeps that hour's camp references. The simulation replaces a camp when it changes. The map compares the old and new rows and gives readers editable copies of additions and edits. A request for the full snapshot still gets an independent directory.

| [Mature week](TECHNICAL.md#compare-camp-snapshots-with-and-without-a-map-reader) | `2eff12a` | `c6cac58` |
|---|---:|---:|
| Camp allocations per ordinary hour · profiled | 23.90 MB | 0.60 MB |
| Whole snapshot per ordinary hour · profiled | 43.00 MB | 19.71 MB |
| Map update alone per ordinary hour · both pairs | 41.56 MB | 27.63 MB |
| Clock allocations per saved hour · no reader | 219.92 MB | 196.62 MB |
| Clock and map allocations per saved hour · one reader | 261.43 MB | 224.29 MB |
| Clock alone per saved hour · original build first | 515.58 ms | 476.71 ms |
| Clock alone per saved hour · changed build first | 515.82 ms | 525.74 ms |
| Clock and map per saved hour · original build first | 587.63 ms | 534.15 ms |
| Clock and map per saved hour · changed build first | 593.47 ms | 675.80 ms |

Allocations fell in both orders. **The timing comparisons disagree.** With and without a reader, the changed build finished sooner when run second and later when run first. The second changed run with a reader spent 12.33 seconds at the checkpoint and its ordinary clock hours also ran longer. These measurements establish no reliable speedup.

The initial full map and all 168 updates matched byte for byte across the four runs with a reader. All ten closed databases matched the reference. Reopening the first changed copy without a reader reproduced 170 advances, all 1,485,671 new incidents in order, recent trails and private roof sightings.

### E2 · Let the runtime learn the workload

The earlier studies disabled tiered compilation for repeatable comparisons. With normal .NET 10 settings, the runtime learns which paths the residents take most often and recompiles frequently used code. This is dynamic profile-guided optimization (PGO). The host already uses these defaults unless the launcher overrides them.

| [Same build and saved week](TECHNICAL.md#compare-runtime-settings) · median of six runs | Tiering off | Tiering alone | Tiering and PGO |
|---|---:|---:|---:|
| Prepare the audited copy and clock | 34.70 s | 28.63 s | 26.82 s |
| First warm-up hour | 1.18 s | 1.33 s | 1.75 s |
| Second warm-up hour | 0.46 s | 0.80 s | 0.96 s |
| Ordinary hour | 426.67 ms | 416.31 ms | 393.83 ms |
| Checkpoint hour | 8.88 s | 8.01 s | 8.20 s |
| All saved hours · mean per run | 477.11 ms | 461.51 ms | 440.76 ms |
| Peak process working set | 3.74 GB | 4.06 GB | 4.26 GB |

The normal settings finished the timed week sooner in all six orders. The median reduction within each group of three was **7.83%** against tiering off and **4.62%** against tiering alone. The first two advances took longer and the process used more memory. The default checkpoint alone still exceeds the seven seconds allowed for an entire week at Historical speed.

All 18 closed databases matched the reference. Reopening one copy per setting reproduced 170 advances and all 1,485,671 new incidents in order. Keep the old settings for comparisons with earlier engine work and report the normal settings separately when estimating how fast a running world advances.

### E2 · The hour before the harvest

A resident can see a fruit patch underfoot and one on each of four neighboring cells. Even if nothing changed, the resident remembers the hour of the last visit. The journal stays quiet about most of those checks.

| [167 ordinary hours](TECHNICAL.md#count-sightings-and-stocked-camps) · `a95d6a9` | Mean ms/hour | MB allocated/hour |
|---|---:|---:|
| Resident decisions, including perception | 185.63 | 95.55 |
| Camp visits, including new sightings | 56.40 | 16.00 |
| Spoilage at camps | 1.93 | 0.93 |

Of 2,381,862 observations, 309,788 covered more than one food patch. Updating the person's array once per patch copied 87,217,660 references into intermediate arrays. Batching each person's simultaneous sightings could avoid about 5.13 MB of allocations per hour, including the intermediate person records. This estimate leaves every sighting and its date intact.

Only 3.68% of the 12,618,686 camp inspections found stock or a pot. Collecting those sites during roof wear would save a second scan, but even removing the entire spoilage pass would save about 0.45% of an ordinary hour. Keep the simpler scan.

### E2 · Look up the neighbors

A parent looking for a nearby plot used to pay for the whole population. Index homes, people, fruit and camps by cell, keep the care index through births and group vacant frames by address when someone needs a bed.

| [Mature week](docs/engine-local-lookups.jsonl) · two runs each | `7155afd` | `9a6bf0b` |
|---|---:|---:|
| Ordinary hour | 290.44 ms | 220.40 ms |
| Checkpoint hour | 8.07 s | 7.71 s |
| Saved week | 55.98, 57.17 s | 44.18, 44.85 s |
| Allocated per hour, including the checkpoint | 173.48 MB | 139.24 MB |

The week took 21% less time. The order was original, candidate, candidate, original. Each run started at H93913 on `frontier-81`, warmed up for two hours and timed 168. All four matched the [reference](docs/engine-review.jsonl) for the closed database, final state and new incidents, recent trail and remembered roofs. The last two runs also reopened. These timings include a cached roof check. [PR #120](https://github.com/kninetimmy/The-Firmament/pull/120) subsequently restored the calculation from the current parts and fixed camp indexing on replay. The table measures the earlier pair of builds.

### E2 · Write the checkpoint behind the clock

The weekly checkpoint used to stop the clock while the host encoded the whole world twice: once for the save and once as a shortcut for browsing history. The clock now holds that hour's references for a moment and carries on. A background worker writes one smaller file that serves recovery, historical visits and the audit. Every hour still commits to SQLite before anyone sees it. New worlds use this [save format](TECHNICAL.md#checkpoints-in-the-background) by default.

| Mature week on `72486251` · mean of three alternating runs | `391f5a2` | `360342a` |
|---|---:|---:|
| 168 saved hours, including background work left at the end | 51.30 s | 42.67 s |
| Checkpoint hour | 10.05 s | 0.28 s |
| Ordinary hour | 247.0 ms | 253.3 ms |
| CPU for the week | 95.0 s | 81.0 s |
| Peak working set | 4.11 GB | 4.24 GB |

The week took 16.8% less time. Ordinary hours took 2.5% longer. Eight logical processors, an 8 GiB heap limit, tiered compilation off. Both arms started at hour 93,913 from the same audited world with 14,188 living residents. The first arm is `391f5a2` plus the code needed to load that start. A cold process reached its first map in 7.83 seconds (median of three) with nothing to replay. After a kill during the checkpoint, replaying 170 hours took 47.2 seconds.

A small world gains more, because the old default wrote its full state every hour. On seed `2473` with `frontier-81`, 3,000 hours took 40.8 → 13.3 seconds and reopening took 8.3 → 1.3 seconds, with identical output.

**Nobody's history changed.** Every run matched private state and all 1,485,671 new incidents in order, including after reopening and after the kill. All 83 rulesets resumed from a checkpoint and matched uninterrupted play. On an overloaded PC, 400 process kills across eight worlds lost no committed hour and all eight audits passed. [Results](docs/engine-background.jsonl).

**Limits.** An update that changes either compiled module ID still requires an audit from founding. That took 71 to 78 minutes at this age in the earlier study. The move to [separate revision stamps](TECHNICAL.md#check-checkpoint-compatibility-across-published-builds) requires one such audit; later documentation or viewer-only updates no longer require one just because the Git revision changed. A [visit to a stored hour](#visiting-a-saved-week) originally took 75 seconds, nearly all of it finding old entries for people who died long ago. A real power cut, a truly full drive and Windows startup before sign-in were not tested. Historical speed allows seven seconds for this week; ordinary hours now account for almost all of it.

#### Visiting a saved week

Each checkpoint carries the last six incidents for every resident. To visit a later hour the host reads that list and the incidents since the checkpoint. A resident who died eighty years ago still gets the same six entries. The full journal remains available.

| Visit on `72486251` | [Earlier study](docs/engine-background.jsonl) | [Checkpoint trail](docs/engine-checkpoint-visits.jsonl) |
|---|---:|---:|
| H94080, at a checkpoint | 74.85 s | 2.29 s |
| H94083, three hours later | 76.79 s | 3.06 s |
| H94079, 166 hours after the preceding checkpoint | 111.62 s | 39.12 s |

Each [timed visit](TECHNICAL.md#measure-a-checkpoint-visit) matched uninterrupted play on state, new incidents in order and recent trails. In the slowest case, replay itself took 37.24 seconds. A separate cancellation scheduled for 200 ms returned at 257 ms. These are single headless measurements on different builds, excluding HTTP and display time. The test suite shared the machine during part of the new study.

With the default 4 GB budget, the host gives priority to weekly checkpoints from the last simulated year. A [retention test](tests/Firmament.Tests/BackgroundCheckpointTests.Visits.cs) modeled 560 weeks with room for 75 equal-sized files. The last four weeks each had a checkpoint. The longest gap farther back was eight weeks. Real checkpoint sizes vary. Closing the journal cancels a visit without stopping the live clock.

#### Independent decisions

Two people up to two steps apart can reach the same tree. Group them together, keep dependents with their carers, and link travellers who can reserve food back home. Workers can plan walks, lessons and rest together. At the first action that might change shared stock, the rest of that group waits for the ordinary turn in resident order. A region with no wild goats need not put every hungry traveller in the same queue. Actual withdrawals still happen one at a time.

| Mature week · two alternating runs per setting | One decision worker | Eight decision workers |
|---|---:|---:|
| Saved week, including unfinished checkpoint work | 42.12, 42.02 s | 36.52, 33.18 s |
| Mean ordinary hour | 242.4 ms | 199.9 ms |
| Mean CPU time for the week | 81.75 s | 91.73 s |

The week took 17.2% less elapsed time on average and used 12.2% more CPU time. Historical speed still asks for seven seconds. These [measurements](docs/engine-decisions-parallel.jsonl) cover one machine and one week on `frontier-81`. All four runs matched `912614b` on private state, the recent trail and 1,485,636 ordered incidents, including warm-up. The earlier background checkpoint study used a different build.

#### How many residents can the clock support?

**Use Observation for the mature settlement.** Starting with 14,188 living residents on `72486251`, the saved week took **42.97 and 33.42 seconds** at `f32dbe1`. Both runs beat Observation's 70 seconds. Historical allows seven. The population rose to 14,333 by H94083.

The [two fresh trials](docs/engine-capacity.jsonl) at each size used dispersed households on `2326`, `frontier-96`. Each trial includes 48 simulated hours and a completed checkpoint. The table gives the largest starting population that met the total time budget in **both** trials. Individual hours can still run late.

| Pace | Budget for 48 hours | Largest tested population within budget twice | Elapsed time | Next sample |
|---|---:|---:|---:|---|
| Historical | 2 s | 3,500 | 1.995 / 1.523 s | 5,000 missed twice |
| Observation | 20 s | 40,000 | 19.22 / 15.14 s | 50,000 missed once |
| Intimate | 120 s | 100,000 | 54.80 / 46.10 s | Largest tested |
| Geological | Uncapped | No fixed limit by pace | 0.88 / 1.04 h/s at 100,000 | 3.91 / 5.03 h/s in the mature week |

The first 3,500-person trial had less than five milliseconds to spare. At 2,500 both trials left at least 0.42 seconds to spare. Prefer that margin when planning a fresh Historical run. These are short, headless measurements on one PC. The [procedure](TECHNICAL.md#measure-capacity-at-each-pace) distinguishes them from the older, more experienced population on `frontier-81`.

**Where the week went.** A separate profile spent 11.76 seconds deciding what individuals would do, 6.97 arranging shared work and 5.07 updating the world and preparing for decisions. Even removing the entire individual decision phase would leave the week over budget. The two uninstrumented runs took 313 and 292 ms for the checkpoint hour, with 1.17 and 0.97 seconds of unfinished saving after the week. Their slowest hours took 584 and 473 ms.

Across 2,396,345 resident-hours, the clock used 43.0 and 37.7 microseconds of CPU time per resident-hour. Even eight fully occupied logical processors have only 23.4 microseconds per resident-hour at Historical pace. More parallel work alone cannot close that gap on this configuration. The next experiment should measure which decisions residents repeat while the evidence they consult stays unchanged.

Both builds and their reopens agreed on private state. All 1,485,636 new incidents in order and the recent trails matched the [earlier saved week](docs/engine-decisions-parallel.jsonl). The first timing shared the machine with the settlement census. The difference between runs does not establish a regression.

#### When a resident makes the same decision

Residents made 2,396,191 plans in the timed week. Of those, 1,825,199 kept the previous goal. Only 41,637 also stayed on the same cell and kept the same fruit-memory array. A fresh sighting can change the date even when the fruit count stays the same. Hunger and conditions at home can change too. The engine still asks everyone what to do each hour.

The [two profiles](docs/engine-clock.jsonl) counted 194,503 decisions tried twice. A parallel group reached an action that might affect its neighbors and left it for the ordinary turn in resident order. Both profiles produced the same counts.

Several smaller searches can share evidence safely. The survey checks a whole view once from a given cell, while each resident still inspects the current fruit. A traveler checks a familiar shore against the indexed part of the trail and any steps since. A camp worker looks up the specific food patch, and a timber seeker checks the same stem once per decision. Workshop passes share a list of candidates and check their current assignments before spending the hour.

The host keeps the new hour's incidents long enough to write them to SQLite and answer the next journal request. A [three-page test](TECHNICAL.md#check-repeated-decisions-and-journal-reads) counted two archive reads before the change and zero afterward. A reader who skips an hour still gets the full recent trail.

| Mature week, no concurrent builds or tests | `88b5efc` | `1832301` |
|---|---:|---:|
| Elapsed, including the last checkpoint write | 33.94 s | 31.64 s |
| Process CPU | 92.84 s | 86.13 s |
| Mean ordinary hour | 195.20 ms | 180.92 ms |
| 95th percentile ordinary hour | 325.04 ms | 356.26 ms |
| Checkpoint hour | 213.09 ms | 185.39 ms |
| Outstanding save work at week end | 1.06 s | 1.17 s |

The isolated pair took 6.8% less wall time on the new build. That leaves **4.5 times** the seven-second Historical budget. This is one pair on one machine. Other work overlapped the first three pairs, so use those for correctness and allocation comparisons. All eight trials wrote the same 170 compressed history blocks and checkpoint digests. The private state, recent trail and 1,485,636 new incidents matched after reopening. Allocations fell from 25.04 to 24.43 GB per week.

#### What the second decision costs

When a worker reaches a shared decision, it leaves that resident and the rest of the group for their turns in birth order. Two distant herders can draw on the same last patch of browse. The later herder needs to know what the first one took.

In [two profiles](docs/engine-retries.jsonl) of the same week on `17c7207`, the workers finished 1,867,209 decisions. They stopped at 194,503 others. Each stop had exactly one retry. The 334,479 turns behind those stops were selected only once.

| Time spent selecting, including perception | First week | Repeat |
|---|---:|---:|
| Discarded attempts, summed across workers | 2.05 s | 1.73 s |
| Second selections, in resident order | 0.73 s | 0.80 s |
| Of which, looking again at local conditions | 0.42 s | 0.57 s |

Execution took a further 0.86–0.87 seconds on the retried turns. Each set of discarded attempts allocated 771 MB. The worker timers overlap and can count the same garbage collection pause several times. Even a discarded attempt can warm a route lookup. These durations measure work inside the two passes. Adding them would overstate the time available to save.

The whole week still took 32.21–33.03 seconds in two uninstrumented controls. The work before the decision groups formed took about nine seconds in each profile. Even instantaneous decisions would leave more than the seven seconds allowed for Historical pace.

A larger terrain cache reduced misses from 10.75 million to 1.23 million in 20.82 million lookups. The two experiments gave mixed timings. Starting with the larger table took 34.35 seconds against 33.03 seconds. Growing it after a large survey took 30.97 seconds against 32.21 seconds, with scratch files removed on the same drive during that trial. One run per variant leaves the effect on the clock uncertain.

#### Resting at home

A resident at home can finish a quiet hour without waiting for everyone else. A possible builder still waits: gathering a bough changes what the next person can use. So does anyone beside a live fire. In a [three-person replay](tests/Firmament.Tests/ParallelDecisionTests.cs), a sailor founded a port at hour 43. The hearth back home still looked up fuel by the sailor's plot number. Letting a neighbor decide early lost the `Tended` incident. Keeping that turn in order restored it.

The [saved week](docs/engine-resident-clock.jsonl) needed **145,509 retries, down 25.2%**. The simulation also updates needs and fruit sightings in one resident copy, keeps more terrain samples on large rosters and copies independent portions of the roster in parallel for the observer. The recent journal reserves space for up to six incidents per person.

| Two runs per build, reversing the order | `17c7207` | `12e17fa` |
|---|---:|---:|
| Saved week, including checkpoint completion | 31.92 / 31.96 s | 28.21 / 28.82 s |
| Mean process CPU time | 88.73 s | 84.78 s |
| Mean allocated over the week | 24.43 GB | 23.11 GB |
| Mean peak working set | 4.04 GB | 4.60 GB |

The changes together cut mean elapsed time **10.7%**, with a higher peak working set. The controls and candidates matched on all 170 compressed history blocks, checkpoint digests, private state, recent trail and 1,485,636 ordered incidents, including after reopening. Short comparisons also matched under all 98 rulesets with regrowth both on and off.

**Historical remains open.** The mean week took 28.52 seconds against seven. A [separate profile](TECHNICAL.md#check-the-resident-clock) spent 7.39 seconds before decision groups formed. Even completely overlapping journal encoding and compression with trimming and observation could have saved only 1.07 seconds at those measured costs. The next measurement should split the work before decisions, starting with the hourly passes over shelters, camps and crops.

#### Two discoveries in one hour

People still see fruit in the order they find it. The survey reserves a patch number as soon as someone sees a tree and adds all the new trees to the roster together. At hour one on `2326`, resident 116 saw patch 23 and resident 124 saw patch 24. The second discovery [supplied a caravan that same hour](tests/Firmament.Tests/CoastalFounderTests.cs).

On [100,000 dispersed founders](TECHNICAL.md#compare-large-settlements) under `frontier-101`, the first day allocated **6.06 GB → 4.42 GB** on the simulation thread with the fruit changes alone, then **4.04 GB** with the combined changes. All three snapshots matched, including 842,492 ordered incidents. These are cumulative allocations, measured over one day in memory. The saved clock starts timing after the first two hours.

The living roster keeps birth order. A former resident still has a history and can leave a claim on a plot. At a meeting place, a birth under the shared roof triggers a new headcount. A private birth joins the next count. [The distinction changes whether a second family finds a portion to spare](tests/Firmament.Tests/HouseholdStreetTests.cs).

Roof wear waits until a covering can expire. Storms can still strip it early. Camps with work due share a single list in founding order, including abandoned plots whose soil can recover. Walkers reuse street observations while choosing the next step in the same order as before.

| [Saved clock](docs/engine-population-clock.jsonl) · mean of two runs per build | `dba1964` | `eca042a` | Less elapsed time |
|---|---:|---:|---:|
| Mature week, 14,188 living at open · `frontier-81` | 37.35 s | 35.75 s | 4.3% |
| Fresh 48 hours, 25,000 living · `frontier-101` | 12.83 s | 12.16 s | 5.3% |
| Fresh 48 hours, 1,000 living and 100,000 former residents · `frontier-101` | 7.28 s | 5.74 s | 21.1% |

The [paired runs](TECHNICAL.md#compare-large-settlements) reversed build order and included checkpoint completion. Peak working set rose from 4.26 to 4.38 GB on the mature week and from 0.99 to 1.17 GB with 100,000 former residents. At 100,000 **living** residents the first control shared the machine with other work (89.26 s versus 60.40 s). The reverse comparison took 62.50 s on the reference and 59.12 s on the candidate. The difference between controls makes a single speedup estimate unreliable.

The mature week reached **4.70 simulated hours per second**. Historical pace still requires 24. Compare against the control in this table; the earlier 28.52-second result came from a different build and run. All four mature copies matched on 170 compressed history blocks, checkpoint digests, private state, recent trails and 1,485,636 ordered incidents through reopening. The short checks matched across 103 rulesets with regrowth on and off.

#### One hour, four readers

At hour 168 on seed `2326`, two neighbors saw the same six portions at patch 13. At patch 11, one saw two portions and another saw one. They can share a [dated observation](tests/Firmament.Tests/ObservationAllocationTests.cs) in memory only when the evidence agrees. Each still decides what changed from their own point of view.

The [saved town study](TECHNICAL.md#compare-a-saved-town-with-and-without-map-readers) used `frontier-101` on `65795824`. At hour 4,357 the town had 336 living residents and 900,603 incidents. In a separately instrumented week, planning and individual decisions took 1,006 ms and street surveys took 65 ms of 1,919 ms. The checkpoint at hour 4,368 left 159 hours to replay. Both builds reopened at hour 4,527 with the same private state, recent trails and all 933,097 incidents in order.

These twelve proposals cover phases 2 and 3 of the AGY plan. The numbers are ranks in the December 2026 simulation optimization report on `dba1964`.

| Proposals | What changed | Limit |
|---|---|---|
| Memory and wording (9, 1) | Reuse identical sightings, keep the original explanation on a continuing walk, and describe departure only when the resident leaves. | Saved incidents retain the full original wording. |
| Observer and journal (4, 11, 8) | Read the selected person's six entries and global news from a committed hour. Copy editable rosters on demand and send only changed shelter rows. Prepare up to four journal pages in parallel and write them in order. | A failed save falls back to the published hour. The clock still waits for durable storage. |
| Personal maps and movement (10, 23, 20) | Pack coordinates in each traveler's private lookup. Reject long walks with no known approach. Keep parent links only when a caller needs the whole route. | The saved trail, bridge restrictions and tie order stay intact. A known but disconnected approach still requires a search. |
| Decisions and processors (2, 13, 16, 22) | Reuse group buffers, dispatch occupied groups, and use living IDs for witnesses. Reuse stable inputs for the hour and return already arranged actions directly. | Every resident still perceives the hour. A sailor's new plot can change [a neighbor's fire decision](tests/Firmament.Tests/ParallelDecisionTests.cs) back home. Shared decisions retain resident order. |

[Saved clock measurements](docs/engine-memory-decisions.jsonl) · `3244432` → `13c4dc7`. Two runs per build in opposite orders, including checkpoint completion. Each pair below uses the same rules and starting state.

| Workload | Elapsed | Allocated across threads | Peak working set |
|---|---:|---:|---:|
| 14,188 living at open · 168 hours · `frontier-81` | 35.90 → 34.31 s | 22.86 → 22.24 GB | 4.14 → 4.16 GB |
| 25,000 founders · 48 hours · `frontier-101` | 12.26 → 11.53 s | 6.11 → 6.02 GB | 0.83 → 0.87 GB |
| 1,000 living, 100,000 former · 48 hours | 6.10 → 4.94 s | 4.37 → 3.98 GB | 1.13 → 0.99 GB |
| 10,000 founders · 24 hours unattended | 2.11 → 1.99 s | 1.03 → 0.86 GB | 0.36 → 0.32 GB |
| 10,000 founders · 24 hours with four map readers | 2.62 → 2.36 s | 1.76 → 1.70 GB | 0.39 → 0.40 GB |
| 1,000 living, 100,000 former · 24 hours unattended | 3.21 → 2.22 s | 2.22 → 0.83 GB | 0.93 → 0.44 GB |

The 48-hour runs and the mature week requested the full recent journal and counted the living every hour. The 24-hour trials followed the [live map protocol](TECHNICAL.md#compare-a-saved-town-with-and-without-map-readers). Preparing 96 updates for four map readers took 559 → 406 ms, excluding transport and drawing. All eight mature runs matched on 170 compressed history blocks, the checkpoint receipt, private state, recent trails and 1,485,636 new incidents through reopening.

The large settlement reached **4.90 simulated hours per second**. Historical requires 24. The table uses the repeat after tests and builds finished. The first batch overlapped the test suite and other development work and showed the opposite result on the large world (37.67 → 40.10 seconds). Both batches are in the data. Allocated bytes measure cumulative work; peak working set measures resident memory.

#### A door along a familiar walk

Someone walking past a house can follow the outside wall. Someone starting inside needs the door. Both can know the same trail and remember the same building. [The next step can still differ](tests/Firmament.Tests/RouteObservationTests.cs).

The clock can reuse the rest of a long walk while the remembered streets, bridges, address and access still agree. A new well can change a water route. A fresh search and a remembered walk agreed on 31,579 queries across 400 generated trails. The test included changes of starting point and whether the walker was outside.

With the same information for an entire journey, 80 walks home took a median **752 → 16 ms** for 12,720 steps. This deliberately favors reuse. A survey that reveals a changed street forces another search.

Two older `frontier-101` towns grew from founding. In the separately timed [profiles](docs/engine-agy-clock.jsonl), the cost of a choice includes seeing the hour, checking existing commitments, choosing and carrying out the action. The street survey only updates what each person can see. The walk itself belongs to the decision.

| Seed · starting hour | Living at open | Decisions over a week | Street surveys | Incidents after reopening |
|---|---:|---:|---:|---:|
| `65795824` · 12,011 | 330 | 1,827 ms | 63 ms | 2,664,804 |
| `2339` · 14,527 | 627 | 1,114 ms | 120 ms | 4,246,031 |

The smaller town spent longer deciding. Both were below the threshold for parallel decisions. In a separate trace of the smaller town, 26,425 searches for a destination examined 2,754,228 cells. The traveller can use only personal knowledge, even if another resident already knows a shortcut. Both builds produced the same private state, recent trail and complete journal in each town, including after 85 and 81 hours of replay respectively.

**[Saved clock comparison](TECHNICAL.md#check-the-saved-clock-after-agy) · `f30ecdb` → `31fe287`.** Two fresh processes per build, with the order reversed on the repeat. Each time includes the wait for the last checkpoint. The earlier trials shared the machine with development work and are kept separately in the data.

| Workload | Mean elapsed | Less time | Allocated | Peak working set |
|---|---:|---:|---:|---:|
| 14,188 living · 168 hours · `frontier-81` | 34.05 → 31.19 s | 8.4% | 22.24 → 20.96 GB | 4.20 → 4.15 GB |
| 25,000 founders · 48 hours · `frontier-101` | 11.39 → 10.68 s | 6.2% | 6.02 → 5.52 GB | 0.87 → 0.84 GB |
| 1,000 living, 100,000 former · 48 hours · `frontier-101` | 4.71 → 4.36 s | 7.3% | 3.98 → 3.73 GB | 0.99 → 1.03 GB |

The mature world reached **5.39 simulated hours per second**. Historical requires 24. The remaining checkpoint wait fell from 1.51 to 0.81 seconds, although the hour that started the checkpoint took longer (250 → 314 ms). Ordinary hours averaged 188 → 174 ms. All four trials matched the 170 compressed history blocks, checkpoint digests, private state, recent trail and 1,485,636 new incidents through reopening.

**What changed from the AGY proposals.** A yearly survey schedules roof wear in plot order. Early repairs and storms still count. Teachers look up eligible pupils near them. A child still notices the fruit before following a caregiver. The clock resolves that turn directly and keeps a continuing goal's wording. A shared action still waits for earlier residents. The journal writes numeric facts directly. The checkpoint writer uses one traversal to produce the file and its replay receipt. The independent replay encoder checks the same evidence as before.

The clock still checks space before starting the next hour. Starting decisions while the previous write could fail would break that guarantee. The resident records and saved formats stay intact. A full split of resident data into separate arrays and speculative reservations for shared work remain unproven.

**Long trails.** In another week on `65795824`, starting at hour 2,000, only one of 19,119 successful searches traversed three or more 32-by-32 areas. The longest personal trail had 406 cells. One resident accounted for 55% of the search visits outside the starting, destination and remembered street areas. That resident made 206 unsuccessful searches. A hierarchy of shortcuts needs evidence from longer trails.

**[A fruit tree one step too far](docs/failed-walks.md).** A nearby tree can be completely cut off from the land its visitor knows. The clock now checks for a familiar approach even on a short walk. A scout looking for a bank by a remembered bush first checks whether any of the five possible sites could qualify. In two weeks in different towns these checks avoided 1,008 failed searches and 566,321 visits to cells. The same people took the same steps. Private state and all 102,853 new incidents matched.

**Larger populations.** On a synthetic settlement of about 14,370 living people, grouping camp observations by 8-by-8 squares won 23 of 48 paired hours. With sorting and returning the notices to birth order, the median paired cost rose 5.1%. The ordinary order stays. Terrain lookups missed the cache 3.38% of the time. Generating every cell in the 239 affected 32-by-32 areas would have sampled 244,736 cells for 22,466 distinct misses. No GPU code ran.

**One million founders.** Two builds reached hour four with 1,000,000 living residents and the same 1,724,200 ordered incidents, private state and recent trail. Both finished a checkpoint. On `31fe287` the last two hours took 17.45 seconds plus 9.22 seconds to finish the checkpoint. This was one short synthetic run with other work on the machine. It says little about an old world with long memories, descendants and centuries of records.

### What stays in memory

The `frontier-68` preview on seed 2496 occupied 30.45 GiB of resident memory at hour 76,205. Its journal already held 58,607,276 incidents at hour 72,501. An offline allocation check on .NET 10 x64 measured 136 bytes per incident and 48 per immutable list node. Those objects alone account for about 10.04 GiB at the earlier count, before text and optional details.

The incident text is a large uncertainty. Applying a short replay's estimate of 146 bytes of distinct strings per incident to the earlier count brings the estimate to 18 GiB. The live heap was never sampled. Replay snapshots share journal structure and copy personal trails, sightings and other state. Measure those separately before changing retention. Any proposed archive must reproduce old wording, order and decisions when the observer returns.

## How to move through the plan

For each milestone, choose one new thing the inhabitants can do. Give it a physical or social cost. Show the observer why it happened. Construct a case where it fails. Verify both paths without waiting for a lucky live event. Extend the permanent save contract once persistence exists.

Keep a short record alongside the milestone when it passes: commit, seed or fixture, rules version, observation, verification and known limits. A scene described in the README is inspiration. Its exact occurrence is never a required assertion. Expand this plan into issues only as the work approaches.

### 0 · The laws of nature

**Question:** Can a day unfold the same way when no one is looking?

- Establish stable identities, seeded terrain, fixed time, ordered actions, scarce resources, a headless runner and the first read-only view. Tonight spans this and the first small part of Genesis.
- Separate visual animation from causal movement. Define the chosen time units, input ordering and canonical state comparison.
- **Exit:** two equal runs agree through a contested resource. Changing the seed changes a meaningful starting condition. Pausing suspends ticks. The host continues when the viewer disconnects.

### 1 · Genesis

**Question:** Can a founding group live in a world that owes it nothing?

- Expand to 30–60 viable foragers. Add hunger, water, rest, local hazards, seasons, regrowth, personal memory, individual differences and the ability to learn by watching.
- Establish world, region, town and person zoom thresholds, even while an empty town layer has little to show. Keep the palette legible at the owner's 4K resolution and at ordinary desktop sizes.
- Add the first durable checkpoint, ordered input journal and inspectable history. Give the observer follow, search, pace controls and a way back to significant events.
- **Exit:** show survival and failure under different documented conditions. A person can seek a patch that has since been exhausted and change course on arrival. An interruption and restore reach the same future as an uninterrupted run. No one has to point out lunch.

#### The first week

**Verified · `0501d26` · seed `1407` · rules `valley-2`.** [Run the two conditions](TECHNICAL.md#a-week-in-the-valley). Watch Cora. At hour 7 she leaves her route home for water, drinks at hour 9 and sleeps at cover from hour 24 through 26. The currants return at hour 24. Her last sighting still says **empty**.

At [hour 44](docs/cora-at-hour-44.png) she checks the bank again in **both** runs. The walk is the same because her evidence is the same. At hour 47 she eats in the renewing valley. With `--no-regrowth`, she records another empty bank and heads for the pears.

All four founders ate, drank and rested during the first 168 hours with regrowth. None of their three needs reached 100. At hour 800 the valley had provided 66 meals; in the control the four had consumed all 41 initial portions and become too hungry to travel.

Nine simulation tests passed. Chrome showed the three meters and Cora's decisions; the complete state and event history matched headless replay at hours 7, 9, 24, 26, 44 and 47.

#### Thirty founders

**Verified · `cb25265` · seed `1407` · rules `valley-3`.** [Run the comparison](TECHNICAL.md#thirty-founders). At [hour 1](docs/thirty-founders.png) Cora and Finn remember the same stocks and face the same three-step walk to the bank or four-step walk to Hill pears. Finn takes the last currants at hour 4. Cora walks the extra step and eats at hour 5. At hour 27 Jori heads for Low orchard in both runs. He remembers six portions. With regrowth there are six; without it there is one.

| Condition | Evidence through hour 800 |
|---|---|
| Five renewing patches | 517 meals. Peak hunger 57, thirst 67, fatigue 69. All 30 ate, drank and rested. |
| Same 24 starting portions, no regrowth | Bram ate the last portion at hour 45. By hour 145 all 30 were too hungry to walk. |

Sixteen tests passed, including 800 hours of needs checks on seeds `1407`, `1408` and `1409`. Chrome matched the complete headless state and event trail at hours 0, 1, 4 and 5 on `1407`. Two headless runs matched at hour 800 for each condition.

#### The same hour twice

**Verified · `035b8c2` · seed `1407` · rules `valley-3` · save format `1`.** [Save and resume](TECHNICAL.md#save-and-resume). We terminated a disposable host at hour 94 while paused and at hour 95 while running. The boot command restored both the hour and the clock setting each time. At hour 96 **Save & exit** in Chrome shut down the host. The boot command left it off. A manual launch restored the same state and all 926 incidents.

All 29 tests passed, including interrupted and uninterrupted futures, a failed transaction, a second writer and rejected saves. The Windows task was checked with `-WhatIf`. Registration and an actual reboot before sign-in remain unverified.

**[Separate backup](TECHNICAL.md#restore-a-separate-backup) · `8dc805e` · seed `1430` · rules `frontier-19`.** We copied a closed save to a separate folder and restored it under a fresh name. The world ID and clock journal matched. `--boot` held hour 1,024 and all 11,442 incidents. After resuming, the complete state and all 13,187 incidents matched uninterrupted replay at hour 1,158. **Save & exit** kept it off at the next boot command. The host rejected a truncated copy without changing it. The original and backup stayed byte-identical.

#### The first expedition

**Verified · `8065690` · rules `frontier-1` · save format `1`.** [Run both trips](TECHNICAL.md#beyond-alder-vale). On seed `1407`, Vale wins the last pear at [hour 188](docs/frontier.png). Cai scouts east at 189, enters pine forest at 198 and [eats at 199](docs/cai-at-hour-199.png). The remaining portion survives a restart. At 216 the tree has two again. Ivo discovers it independently at 217.

On `1413` with regrowth disabled, Yara enters hot badlands at hour 55. Thirst rises by four per hour instead of two. At 62 Yara turns back along known ground and reaches water to drink at 76.

All 34 tests passed. Chrome unloaded and revisited the home region without changing the simulation. Reopening hour 199 matched headless state and all 1,889 incidents. Across 800 hours with regrowth, the counts too hungry to walk at the end were `1407`: 0, `1408`: 2, `1409`: 1 and `1413`: 2. Reaching 100 hunger stops travel; it does not model death.

#### A witnessed crossing

**Verified · `3aa7017` · seed `1407` · rules `frontier-2` · no regrowth.** [Compare Dina and Wren](TECHNICAL.md#a-witnessed-crossing). Dina saw Yara walk south at hour 52, then kept going for water. Wren missed the crossing. At hour 72 Dina found Bend pears empty and turned south. Removing just the observation sent her east. She found no meal before turning back for water at 81.

All 36 tests passed. Chrome at hour 72 matched the headless state and 685 incidents after reopening. A `frontier-1` snapshot restored at hour 51 matched its original replay at 150.

#### A forgotten camp

**Verified · `0b0bcfa` · seed `1407` · rules `frontier-3` · save format `1`.** [Visit the stone ring](TECHNICAL.md#a-forgotten-camp). Cai cleared a bed in the pines at hour 200. Ivo reused it at 218. By 268 nobody remembered it. At 290 only the stones remained.

[Dina found the ring at hour 516](docs/dina-at-hour-516.png). She knew Cai was her parent. She had no idea who cleared the ground. At 519 she cleared it again. The observer's ledger still credits Cai.

All 39 tests passed. After reopening, unloading the region and locating the ring again, Chrome matched the full headless state and history at hours 290 and 516. All 12 seeds from `1407` through `1418` restored at hour 950. Two had no camps. Older `frontier-1` and `frontier-2` snapshots matched their original futures.

**Limit:** the fixture starts with two adult generations. Camps demonstrate reuse, decay and rediscovery. Births, deaths and village migration are still ahead.

#### A year in Alder Vale

**Verified · `fecafe6` · seed `1407` · rules `frontier-4` · save format `1`.** [Run the seasonal comparison](TECHNICAL.md#a-year-in-alder-vale). Pia headed for Low orchard in both runs. At [hour 172](docs/pia-at-hour-172.png) summer heat pushed her thirst to 49 and she turned for water. In the fixed climate it was 44 and she kept walking toward the pears.

Finn checked the currants at hour 523. In a comparison starting from the same hour-503 autumn state, he ate under ordinary regrowth. In winter the bank was still empty. Only when he saw that did he turn toward Hill pears.

All 42 tests passed. Chrome matched headless replay at hours 167, 168, 172 and 523, including a live season change after reopening. At hour 1,344 the counts too hungry to travel were `1407`: 5, `1408`: 1, `1409`: 7, `1410`: 5, `1411`: 4 and `1412`: 7. These are snapshots of hunger, not deaths.

#### The last four hours

**Verified · `acdf9c2` · seed `1407` · rules `frontier-4`.** [Find the five stranded foragers](docs/stranded-foragers.png) at hour 1,344 and [revisit Dina's trip](TECHNICAL.md#investigate-a-decision). She saw an empty Bend pears at 247. At [hour 250](docs/dina-at-hour-250.png) hunger was 96 and summer thirst reached 48. She turned for water, drank at 253 and was too hungry to take another step at 254.

All 47 tests passed. After reopening the save, the journal returned Dina's 73 incidents out of 11,454. Chrome revisited hours 250 and 0, then returned to the same paused state. On a second visit the host advanced to 1,345 while the viewer stayed at 250. The complete live state and history still matched headless replay.

#### One summer at three speeds

**Verified · `fc98193` · seed `1407` · rules `frontier-4`.** [Change pace](TECHNICAL.md#change-pace) while following Pia. We paused at hour 167 on Intimate and resumed on Observation. [At hour 172](docs/observation-pace.png) Pia still turned for water at thirst 49. Chrome held that page of her journal while the live clock reached 177 on Historical.

All 51 tests passed. Each pace matched headless replay on both sides of the summer boundary. The live run matched the complete state and ordered history at hours 167, 172, 251 and 258. Reopening restored hour 258 and all 2,477 incidents.

**Geological pace.** [Geological · Max](TECHNICAL.md#change-pace) removes the timer wait and shows measured hours per second. In a browser trial on the same seasonal seed, a disposable format 4 world matched headless replay at hour 2,530. After resuming at Geological pace and choosing **Save & exit**, the reopened world matched the complete state and all 20,961 ordered incidents at hour 2,545. The trial used an isolated save directory.

#### The forest and the forager

**Verified · `22dc3bd` · seed `1407` · rules `frontier-3`.** [Follow Dina through four scales](TECHNICAL.md#map-scales). At hour 516 the [World view](docs/map-scales.png) showed 30 foragers. Region counted the same 30 and two stone rings. Town showed the wild pears beside the stones. At Person scale Dina was still scouting. She had found a ruin, not a meal.

All 52 tests passed. Chrome at 1440 × 900 and 3840 × 2160 loaded the full survey in 16 terrain requests. A distant square with 17 of 64 samples forested opened at the same coordinates in cool pine forest. Both rings disappeared at hour 0 and returned at 516. After resuming, the world and all 4,802 incidents at 517 matched headless replay.

#### Genesis exit at Low orchard

**Verified · `63520a3` · seed `1407` · rules `frontier-4` · save format `1`.** [Compare the two seasonal runs](TECHNICAL.md#genesis-exit-check). At the start of the second spring, 26 of 30 could still travel with regrowth. All 26 ate, drank and rested during winter. Hunger stopped Dara, Bela, Dina and Esme. The fixture models loss of mobility, not death.

| Condition | Meals through hour 672 | Evidence |
|---|---:|---|
| Seasonal regrowth | 392 | Kira ate at the currant bank at 648. Dara reached it empty at 652 and became too hungry to walk at 669. |
| Same seed, no regrowth | 34 | The five home patches supplied 24 portions and five wild trees supplied ten. Una ate the last at 141. All 30 were stranded by 202 and still in the same places at 672. |

Ana took the last portion at Low orchard at 624. One hour later Dara and Kira stood together beside it. [Dara remembered four portions. Kira remembered one.](docs/low-orchard.png) We terminated the running host there. The boot command restored hour 625, both memories and all 5,709 incidents. At 626 both saw the empty orchard. Dara turned east toward Pear grove. Kira turned west toward Hill pears.

All 20 season and save tests passed. The recovered world matched uninterrupted headless replay at hours 625, 626 and 672, including all 6,091 incidents at 672. The trial exercised a process interruption; the [Windows reboot check](#the-same-hour-twice) remains open.

### 2 · The first settlement

**Question:** Can a place and a practice outlive their founders?

- Add age, kinship, caregiving, births, deaths, exchange, repeated gathering places, shared work and durable traces of use. Let a practical method spread through observation or teaching.
- Introduce fire, simple tools, shelter and storage as attainable practices with distinct prerequisites. Test the gap between finding something and reliably reproducing it.
- Introduce physical decay, extinction handling and **Begin a New Age**. Exercise the transition on a small fixture before attempting a thousand-year run.
- **Exit:** follow a method across generations, demonstrate its loss when transmission fails, and show a settlement arising from behavior. In an extinction fixture, age the same landscape 1,000 years, retain a surviving ruin and its original record, and establish distant founders who know nothing about it. A retry cannot create two new ages.

#### The missing fork

**Verified · `ca81044` · seed `1429` · rules `frontier-5` · save format `1`.** [Follow Zev](TECHNICAL.md#the-first-shelter). On his way to water at hour 35 he watched Yara, his parent, lean a leafy bough on a beam between two tree forks. His own bed had only one fork.

| Hour | Zev's journal |
|---|---|
| 51 | Stood a post in the northwest corner opposite the northeast fork. |
| 53 | Raised a beam between them. The bed was still open. |
| 54 | Left for Pear grove. |
| 60 | [Laid the roof](docs/zev-shelter.png). One bough remained. |

Starting one step farther away, Zev came within sight too late to learn. In a second comparison, removing only the observation left his bed unbuilt at 60. On seed `1407`, Oren learned the method but ran out of wood after two posts. He recovered eight fatigue the next hour. On `1414`, Dina resumed work after reopening with a gathered bough at 40, laid her roof at 77 and recovered twelve fatigue at 78.

All 59 tests passed. Chrome showed the lesson, beam and roof at 35, 53 and 60. At 71 the live state and all 755 incidents matched headless replay.

#### The eastern spring

**Verified · `c2302f2` · seed `1429` · rules `frontier-6` · save format `1`.** [Explore the planet](TECHNICAL.md#the-planet). The [observer's map](docs/planet.png) joins east to west. Vale knows considerably less of it.

With no regrowth Vale found a spring at `(30, 11)` at hour 69. At [hour 72](docs/vale-spring.png) Vale drank there and thirst fell from 48 to zero. Under `frontier-5` with the same seed and no regrowth, Vale turned for the familiar river at 74, walked 18 steps and drank at 92. Both the terrain and travel costs can differ between rules.

All 64 tests passed, including reopening the world at 69. In Chrome, panning east took the observer from `32,723` to `−32,684` without advancing the paused clock. After resuming, the complete state and all 851 incidents at hour 84 matched headless replay.

#### Three people and one pear

**Verified · `7de855b` · seed `1430` · rules `frontier-7` · save format `1`.** [Compare the two journeys](TECHNICAL.md#the-first-migration). Vale ate at the wild pears at hour 355. Under the planet rules, Vale camped and started home at 357. With migration, the same bed at `(35, 8)` became a base. Water was three steps away along a known trail. The walk home was 22.

| Hour | Evidence |
|---|---|
| 371–375 | Vale drank at the spring and returned to the camp. |
| 545, 579 | Una and then Wren adopted the same bed. [Three people counted on one remaining pear.](docs/wren-at-579.png) |
| 591–592 | Vale ate the last pear. Vale and Wren gave up the camp. [Una was coming back from water, remembering one portion at 588.](docs/una-at-592.png) |
| 595 | Una saw the empty tree and turned for home. |

Ivo passed up another camp at 613 because no known fresh water was close enough. On `1429` the foragers drank at springs but made no camps through hour 672. A difficult seed can still defeat expansion.

All 68 tests passed. A checkpoint reopened at 592 preserved Una's outdated sighting. Chrome revisited the camp decisions at 545, 579, 592 and 595. The live state and all 5,973 incidents at 611 matched headless replay.

#### The dry bank

**Verified · `2f45946` · seeds `1419`–`1434` · rules `frontier-8` · save format `1`.** [Compare the banks](TECHNICAL.md#the-dry-bank). Through hour 672, the sixteen groups found 33 wild trees instead of 27, ate 218 wild meals instead of 184 and cleared 34 distinct camps instead of 31. Five histories changed.

On `1425` Dina drank beside a tree at hour 232, ate at 233 and adopted the bank at `(17, 20)` at 234. On `1426` Zev reached across the valley boundary for a pear at 245. He was still standing inside the valley, so he walked home. On `1429` the springs remained good for drinking and nobody found a wild pear.

#### The shared roof

**Verified · `e7dde0d` · seed `1427` · rules `frontier-9` · save format `1`.** [Follow Rae](TECHNICAL.md#the-shared-roof). Rae cleared a bed at `(17, 19)` at hour 354. Yara moved in at 588. The site had four boughs and no tree forks.

| Hour | What changed |
|---|---|
| 590–596 | Yara set two posts, raised a beam and covered it. Rae watched the last step and learned the method. |
| 622–623 | Rae ate the last pear. Under the riverbank rules both residents gave up the bed. With Yara's roof they stayed. |
| 674 | [Rae started the eleven-step walk back](docs/rae-at-674.png) after eating at Bend pears. The tree beside camp had fruit again. Rae still remembered it empty at 662. |
| 680–686 | Rae stopped for water, reached the bed at 685 and recovered twelve fatigue in the first hour under the roof. |

On `1709` Yara set a post at 551 and raised a beam at 559. Sela gathered the last bough and laid the roof at 561. Yara came back from the spring for it at 595. On `1430` Wren got as far as the beam at 591. The pear ran out, the residents left and by 686 the frame was gone. One unused bough remained.

All 73 tests passed. Chrome revisited 594, 596 and 674 in the reopened world. The state and all 6,494 incidents at 686 matched headless replay.

#### The hour Cora stopped

**Verified · `493d443` · seed `1408` · rules `frontier-10` · save format `1`.** [Compare the lesson](TECHNICAL.md#a-deliberate-lesson). At hour 36 Cora had just drunk beside Finn's roof. At 37 they each spent an hour tracing the beam to its supports. Cora finished a roof of her own at 59. Without deliberate teaching she walked home at 37 and still had no roof at 59. Raising only Finn's thirst before the meeting sent him for water instead.

On `1429`, Dara taught Ena at 37. Ena put up a roof at 62 and taught her adult child Finn at 193. Finn finished his roof at 209. Kinship alone conveyed nothing.

#### What Zev remembered

**Verified · `dea8d3f` · seed `1488` · rules `frontier-11` · save format `1`.** [Read both lives](TECHNICAL.md#a-lifetime-in-the-valley). Yara finished a roof at hour 35. Her adult child Zev was one step away when she showed him how it stood at 203. He put up his own at 343.

At 376 Yara was too hungry to walk. [She died at 448](docs/yara-448.png). At 470 [Zev spent an hour teaching Bela](docs/zev-470.png) at his own roof. Yara's last entry was already in the journal.

On `1429` Pia died of old age at 72 in hour 541. In the separate run without regrowth, the last person who knew how to build a roof was Bram. He died at 217. Cai lived until 220. There were still roofs in the valley.

All 78 tests passed. Chrome followed Zev and Yara back to 203, revisited Yara's last living hour and returned to 470. The reopened state and all 4,651 incidents matched headless replay.

**The quiet valley:** through day 450 on seed `1427` under `frontier-9`, six people adopted three sites. The last adoption was at hour 697. On days 351–450, 24 people ate 1,249 meals without a single scouting trip. Only Sela and Zev ate wild fruit. The other six people were too hungry to walk. With `frontier-11`, 15 were still alive at day 450 and nobody scouted in those last 100 days either.

#### The timber trail

**Verified · `e44c561` · seed `1430` · rules `frontier-12` · save format `1`.** [Follow Ari](TECHNICAL.md#the-timber-trail). By hour 79 both boughs at home had gone into posts. The gap between them remained open.

| Hour | What Ari did |
|---|---|
| 107–157 | Went looking for wood, found fresh water and ate a wild pear. [Adopted a bed at `(30, 7)`](docs/migration-journal.png). Water was two known steps away. Home was nine. |
| 161–177 | Ran out of boughs at the new bed too. Discovered a wedge at a split stem, cut the tree at `(32, 7)` and carried the pole back for a beam. |
| 181–191 | Cut a second tree at `(31, 5)`, stopped for water and [finished the roof](docs/ari-timber.png). The original bed was still open. |
| 863–903 | The leafy covering wore out. The beam stayed up. Ari brought back a third stem and replaced the roof at the same camp. |

Under the lifetime rules, Ari still had two posts at home and no camp at 192. On `1442` Rae and Una reached the same stem at 1027. Only Rae brought a load away.

**At day 450:** on `1427` the number of distinct sites adopted rose from two to seventeen. Six people still had a base away from home. On `1488` ten people moved at least once and only one still lived away. On `1429` nobody cut a tree and no camp had a resident at day 450. [Compare all four seeds](TECHNICAL.md#the-day-450-comparison).

All 82 tests passed. Chrome revisited Ari's move, discovery, second cut and roof at 157, 172, 181 and 191. The reopened state and all 5,842 incidents at 575 matched headless replay.

#### A third of a pear

**Verified · `f0cb45a` · seed `1430` · rules `frontier-13` · save format `1`.** [Find Kit in the journal](TECHNICAL.md#families-and-care). The founders now wear plain wraps (`259a49c`). A newborn travels bundled beside their parent. The wraps give nobody a tailoring lesson.

| Hour | Bela and Kit |
|---|---|
| 366 | Kit was born under Bela's roof. Kit knew no food patches, trails or building methods. |
| 450–451 | Two people claimed the two remaining portions at Pear grove. Bela won one, kept two thirds and [spent the next hour feeding Kit](docs/kit-451.png). Kit's hunger fell from 28 to 8. The grove was empty. |
| 3,054 | After 44 shared meals, [Kit practiced with Bela](docs/kit-3054.png) at a camp at `(19, 18)`. In a comparison with only Bela's thirst raised from 44 to 46 the previous hour, they went for water and missed the lesson. |
| 8,448–8,495 | At twelve, Kit gathered a first independent meal and finished a roof on a separate plot. |

On the same seed, Zev died at 724. Iris received no further meals and died of hunger at 892. By day 450, nine of the ten people born during the run were alive. Eight of those nine were foraging independently.

All 87 tests passed. Chrome saw the roster grow from 30 to 31 at Fen's birth. The reopened world matched headless replay through hour 3,054, including all 28,209 incidents. Rewinding to hour 29 showed only the original thirty.

**Limit of `frontier-13`:** only the parent can provide care.

#### One step from Iris

**Verified · `22c7576` · seed `1430` · rules `frontier-14` · save format `1`.** [Revisit the river](TECHNICAL.md#shared-care). Both family fixtures recorded the same first 7,587 incidents. Zev died at hour 724. At 747 his mother Yara stopped for water one step from her grandchild Iris.

| Hour | What changed with shared care |
|---|---|
| 748 | [Yara spent an hour picking up Iris](docs/yara-748.png). The family record still names Zev as the parent. |
| 749–754 | Yara set out for Pear grove because Iris was hungry. She took one of four portions at 753 and spent the next hour sharing it. [Iris's hunger fell from 78 to 58](docs/iris-754.png). |
| 3,833 | After 54 meals from Yara, Iris saw her finish a roof at `(18, 18)`. In a comparison with just that observation removed, they spent hour 3,838 practicing together. |
| 8,344–8,381 | At twelve, Iris set out on her own. She ate at Bend pears at 8,358 and finished a roof of her own at 8,381. |

Raising only Yara's hunger from 10 to 79 at 747 sent her looking for food instead. Iris died at 892. On seed `1415`, Ivo took Mina in at 875. She had been too weak to walk since 813. He had ten hours to find food. Mina died at 885.

All 91 tests passed. In Chrome we followed the family links at 748, found the meal at 754 and went back to 724, before Iris had a new caregiver. The reopened world matched the full headless state and all 35,968 incidents at 3,833.

**Limit:** one adult can care for one dependent at a time. A child must be within reach.

#### The last pear

**Verified · `7414f81` · seed `1430` · rules `frontier-15` · save format `1`.** [Read both accounts](TECHNICAL.md#sharing-the-last-portion). The first 3,676 incidents matched the shared care run. Bela and Zev both reached for the last portion at Pear grove.

| Hour | Who ate |
|---|---|
| 350 | [Bela kept two thirds](docs/bela-350.png). Her hunger fell from 44 to 4 instead of zero. The grove was empty. Zev was still hungry. |
| 351 | Both stayed at the tree. [Zev received the remaining third](docs/zev-351.png). His hunger fell from 43 to 23. |
| 494–495 | Zev won the last portion. Sela was beside him, but his child Iris needed the share. He fed Iris the following hour. |
| 503–504 | Three people claimed one portion. Una shared with Quin. Mara could reach the tree from the other side, but she couldn't reach Una. |

Moving only Bela to the opposite side of the tree at 349 left her the winner and Zev without a share. So did raising only Bela's hunger from 43 to 79. Four pairs of adults shared food by 900. Zev was still travelling with Iris then. Several meals changed, so his survival cannot be attributed to that first pear alone.

All 95 tests passed. Chrome followed both accounts at 350 and 351, then Zev and Iris at 494 and 495. The reopened world matched the full headless state and all 9,181 incidents at 900. The previous `frontier-14` world still matched at 3,833.

#### Three steps from home

**Verified · `3b6bdf1` · seed `1430` · rules `frontier-16` · save format `1`.** [Follow the fruit](TECHNICAL.md#food-under-shelter). The first 426 incidents matched the food-sharing run through hour 38. Then Mara stayed at Low orchard for an extra hour.

| Hour | What became of the surplus |
|---|---|
| 39–48 | Mara took one of three remaining portions, stopped for water and [put the fruit under her roof](docs/mara-48.png). |
| 65 | Dina ate first. Wren had spent an hour gathering but left the last pear on the tree. |
| 78 | Mara ate at home. Her hunger fell from 40 to 0. Without storage she began a five-step walk that hour and ate at 83. |
| 90–94 | Bram headed home after drinking. He still had three steps to walk when [the pears he put away at 49 spoiled](docs/bram-94.png). He turned back toward Hill pears. |
| 435–436 | Zev ate two thirds of the portion he stored at 399 and fed the rest to Iris the following hour. |
| 749 | Ana's roof gave way. The fruit she stored at 725 spoiled early. |

At 900, 62 portions had made it under a roof. People ate 39, including four meals shared with children. Another 22 spoiled. Ena had the last one. Rae was carrying the next one home.

All 100 tests passed. Chrome followed Mara's picking and storage links, her meal, Bram's loss and Zev's reserved share. The reopened world matched the complete headless state and all 9,638 incidents at 900. The earlier `frontier-15` run still matched all 9,181 incidents at the same hour.

**Limit:** each adult can save one portion at their own home. Neighbours cannot take it and shared camps have no stores yet.

#### The last bough

**Verified · `5a27493` · seed `1429` · rules `frontier-17` · save format `1`.** [Follow the fire](TECHNICAL.md#the-first-fire). Lightning struck beside Kira's sleeping place. She slept through it.

| Hour | What happened at (6, 9) |
|---|---|
| 37–38 | The fallen limb caught fire. Nobody had noticed. All 434 personal incidents still matched the food-storage run. |
| 39–40 | Kira saw the smaller twigs catch. [She spent an hour adding a bough](docs/kira-fire.png). The fire would now last until 45 instead of 41. |
| 42–47 | Jori saw the flame on the way to water. Kira added wood twice more, using the last of the three boughs available for shelter. |
| 49–53 | Kira left for water. The fire went out. Without the fire, all three boughs were still there at 54. |

Raising only Kira's thirst from 28 to 46 at hour 39 sent her for water instead. The flame went out at 41 with three boughs left. On seed `1430`, nobody even saw the fire. It burned from 26 to 30 beside Wren's plot.

All 103 tests passed. Chrome followed the strike, both witnesses, Kira's first hour tending the flame and the cold ashes. The reopened world matched headless replay through all 605 incidents at hour 54. The [open-front shelters](docs/mara-mina.png) on `frontier-16` also matched replay through 9,772 incidents at 912.

**Limit:** a single natural ignition. People can keep the flame alive locally. They cannot yet carry it elsewhere or start another.

#### Beyond the last bed

**Verified · `a8ca328` · seed `1429` · rules `frontier-18` · save format `1`.** [Trace the two journeys](TECHNICAL.md#river-journeys). Dara took the Hill pears stored at 69 out from under her roof at 91. She ate them at 102. At 114 she [rested on the north bank](docs/dara-114.png). At 116 she ate wild fruit there. With one portion left and water beside the bed, she adopted the camp at 117, sixteen steps from home.

Pia took a meal south at 101, rested at four stone rings and turned back at 151. She had walked 35 bank cells without taking a base on that journey.

At hour 2,247, the first-fire run had seven adoptions at three distinct sites. The same seed with provisions had sixteen adoptions at six sites. Of 26 expeditions, six ended in a claim for fruit and twenty turned back. The extra sites were still in the same dry region.

All 106 tests passed. Chrome followed Dara from her stop back to departure and storage, then revisited her adoption and Pia's turn. The reopened world matched the full replay and all 1,725 incidents at 151.

**Limit:** one carried portion and at most 40 cells of riverbank per trip. Temporary camps mark a place to rest; they do not guarantee a meal.

#### The same tree twice

**Verified · `f71abb5` · seed `1430` · rules `frontier-19` · save format `1`.** [Follow the two reports](TECHNICAL.md#teaching-a-river-route). The first 11,428 incidents matched the river-journey run through hour 1,023.

| Hour | What the student knew |
|---|---|
| 1,024 | [Mara taught her parent Lio](docs/lio-1024.png) the route she walked on the journey that began at 57. Lio knew where to start. The tree was still missing from his sightings. |
| 1,115–1,153 | Lio took his own portion from Low orchard, ate it at 1,134 and followed 28 bank cells to the wild pears at `(14, -10)`. He saw one portion. |
| 1,357–1,552 | Ena taught Finn a different route to that tree. He set out at 1,507, followed 33 bank cells and [found it empty](docs/finn-1552.png). |

Raising only Lio's thirst to 47 before the lesson sent him for water. On seed `1429`, four adults learned a route but none had set out on the strength of those directions by 2,247.

All 108 tests passed. Chrome followed Lio's account back to Mara's departure, checked his sighting and revisited Finn's arrival. The reopened world matched the headless state and all 18,127 incidents at 1,552. The earlier `frontier-18` run still matched at 151.

**Limit:** an adult can learn one route before a first expedition. Only a traveler who personally walked the route can teach it.

#### Two embers at the ford

**Verified · `8138e3e` · seed `1453` · rules `frontier-20` · save format `1`.** [Follow the two carriers](TECHNICAL.md#carrying-fire). Mara had kept a fallen limb burning at `(12, 10)` since lightning struck at hour 4. Lio took a glowing stick at 18. Hale took another at 19. Each cost the fire an hour.

| Hour | Where the heat went |
|---|---|
| 20 | [Hale headed home. Lio turned for Low orchard.](docs/hale-20.png) His hunger had reached 40. |
| 22 | The original fire went out. Both sticks were still hot. |
| 24–25 | Hale reached home at 24 and spent the next hour lighting one of three boughs. Lio ate at the orchard. |
| 26–29 | Lio's stick went cold. Bram and Gwen saw Hale's fire. It went out at 29 with a bough still available. |

Raising only Hale's thirst to 46 at hour 20 sent Hale for water instead. The second ember cooled at 27. On `1417`, Yara carried fire away from Zev's bed. His fire went out at 37. He took an ember from hers at 38 and lit a new fire at the original site at 43.

All 113 tests passed, including a controlled return to an adopted camp using its own wood. We reopened `1453` with both embers in hand at 20. Chrome followed the carriers, rewound to the pickup and returned to 33. The complete state and all 401 incidents matched headless replay. A copy of the earlier `frontier-19` save still matched at 1,024.

**Limit:** there is still only one lightning strike. Once every flame and ember is cold, nobody can start over.

#### A meal under Jori's roof

**Verified · `ae3d174` · seed `1427` · rules `frontier-21` · save format `1`.** [Visit the shared bed](TECHNICAL.md#shared-camp-food) at `(10, -9)`. Jori adopted it at hour 197. Gwen moved in six hours later.

| Hour | What changed |
|---|---|
| 228 | Jori laid a bough across the beam. The bed had a roof. |
| 232 | Gwen picked one of the three portions at the tree one step north. She left it under the roof for any resident. |
| 236 | [Jori ate Gwen's portion](docs/jori-236.png). Hunger fell from 40 to zero. Both pears on the tree were still there. |

In a comparison at hour 231, the tree had two portions and Jori was too hungry to walk away. Jori ate one before Gwen could stock the camp. She left the other on the tree. On `1430`, Mara's roof gave way at 769 and the food she put away at 733 spoiled early.

Across all camps on `1427`, 14 portions went under roofs by hour 236. Residents ate nine, three spoiled and two remained. All 117 tests passed. We reopened at 232, followed the deposit, meal and a loss in Chrome, and matched all 2,720 incidents and the full state at 236. The screenshot shows the combined view with on-demand fruit labels.

**Limit:** one portion per roofed camp. Residents have to be there to draw from it. Nobody knows the contents of a distant store.

#### The stones Dina left

**Verified · `3c6ec08` · seed `1427` · rules `frontier-22` · save format `1`.** [Run the extinction fixture](TECHNICAL.md#begin-a-new-age) with regrowth off. Dina cleared a sleeping place at `(17, 19)` at hour 98. Its last use was at 235. [Dina was the last to die](docs/age-ended-368.png), at 368.

The observer chose **Begin a New Age**. At hour 672,368, [Aster and 29 others](docs/aster-672368.png) settled by fresh water at `(-29933, -6334)`. They knew how to reach water. None knew how to roof a bed or where to find the two stone rings. The observer could still read who cleared each one and how often it was used.

All 120 tests passed. The hour before founding matched 671,999 ordinary empty hours. In Chrome the transition took about half a second. A duplicate request returned `409`. Reopening preserved the world ID and all 1,307 incidents. We also forced a failed commit, retried from the old hour and recovered the original paused world from the archived checkpoint.

**Limit:** the survey samples the planet. It can miss a suitable site. This proves continuity across an empty millennium, not survival through an inhabited one.

#### The shared cradle

**Verified · `636e1f1` · seed `1427` · `frontier-25`.** [Visit the family](TECHNICAL.md#camp-births-and-reclaimed-homes). Dina's own bed was open. At hour 581 she was fed, rested and standing under the roof at her adopted camp `(23, 21)`. The council rules required her private roof. With camp families, [Kit was born there](docs/kit-581.png).

The adjoining plot at `(22, 21)` had no roof. Kit started with no food sightings or shelter lesson. At 665 Dina shared a third of a portion and Kit's hunger fell from 28 to 8. The reopened save matched the full headless state and all 7,173 incidents. Chrome followed Kit back to the birth and returned to the meal.

#### The beam Rae left

**Verified · `e647a71` · seed `1430` · `frontier-26`.** [Follow the repair](TECHNICAL.md#camp-births-and-reclaimed-homes). At hour 625 Quin welcomed Uma under the camp roof at `(17, 18)`. At 675, back in the valley, Rae raised a beam at `(18, 3)`. Rae died at 3518.

| Hour | What Uma did |
|---|---|
| 8690 | Moved into Rae's empty frame. The original beam remained in place. |
| 8711 | Gathered the last bough on that plot. No loose wood remained. |
| 8712 | [Covered the old beam](docs/uma-8712.png). Rae still had credit for the beam; Uma had credit for the new roof. |

All 129 tests passed. Restoring hour 8711 reproduced the repair. In Chrome the observer followed the claim to Rae’s last hour at phone width. The paused state matched headless replay through all 100,291 incidents at hour 8780.

Fen had a different problem. At 8587 Fen reclaimed Gwen's bed without knowing how to make a roof. At 8604 Fen studied the beam to see how the supports worked. The claim alone taught nothing.

#### Kira's former plot

**Verified · `a353cd1` · seed `2573` · `frontier-70`.** [Follow two families](TECHNICAL.md#reserving-an-abandoned-plot). Kira Brook died at H719. Her empty plot still had four loose branches. At H983 Nell Brook knew a two-step walk to it. Under `frontier-69` she found no room for a child. Under `frontier-70` she reserved the site for Alba 5. All four branches transferred once. At H1848 Nell Pike welcomed Mina 6 and reserved Gwen Reed's former plot next door.

By the end of day 1,200, seven children had received abandoned plots. Starting with the same 203 founders, births rose from 333 to 373 and deaths from hunger rose from 123 to 129. One resident died of old age in each run. That left 412 people under the earlier rules and 446 under the new ones. The two histories diverged after the first reservation; the difference in population includes everything that followed.

#### Two stops and a new home

**Verified · `bd15d88` · seed `1430` · `frontier-27`.** [Follow Rae's expedition](TECHNICAL.md#timber-expeditions). Rae went out to replace the roof at `(17, 18)`. The roof went up seven cells south.

| Hour | What Rae did |
|---|---|
| 1118 | Picked one spare portion of wild pears for the road. |
| 1123–1133 | Marked `(20, 19)`, rested beside fresh water at `(17, 19)` and walked back to the mark. |
| 1141–1154 | Ate the packed fruit one hour before it spoiled. Rested at a second riverbank and resumed the search. |
| 1161–1162 | Won a meal at a new grove. Three portions remained. With fresh water beside the bed, Rae left the old camp and adopted `(17, 25)`. |
| 1163–1200 | Used the two loose boughs for posts, then set out twice from the new bed. The first pole became the beam. The second covered it. |

On `1425`, Ena rested by water too. At 533 the food ran out and the search ended. Ena kept the previous base. Iris resumed the search 299 times by hour 27,300 without cutting a tree.

All 132 tests passed. In Chrome at phone width, the journal led from Rae's first stop back to the packed meal. The reopened world at hour 1200 matched headless replay, including all 13,557 incidents.

#### The pole next door

**Verified · `e11b5b6` · seed `1430` · `frontier-28`.** [Follow the two poles](TECHNICAL.md#shared-woodpiles). At hour 458 Mina was born under the shared roof at `(13, -10)`. Mara taught Mina how to support a roof. At independence Mina had a separate plot one step north.

| Hour | What the neighbors did |
|---|---|
| 1394 | Ena used a pole Mara had delivered at 268 to replace the common covering before it wore out. The beam and the camp's elected office survived. |
| 8664 | The same site fell to ruin. Cora's stored pole was lost. |
| 8969–8973 | Mara adopted the site again and covered the bed. |
| 9200, 9307 | Mara brought back two poles, from `(20, -12)` and `(22, -12)`. |
| 9407 | Mina used the spare on the roof at `(13, -9)`. One pole stayed in the woodpile. |
| 9621 | Mara used the reserved pole on the shared roof. Mina's covering was still in place. |

**How long did people stay?** Run seeds `1421`–`1430` for 50 years (33,600 hours) under each rule, starting with 30 founders, regrowth on, no interventions or new ages. Count a site once per threshold if the camp stayed usable with at least one living resident continuously naming it as their base. A resident could be away gathering supplies. A handoff counted; an empty hour or a ruin broke the run.

| Across ten matched worlds | Expeditions (`frontier-27`) | Woodpiles (`frontier-28`) |
|---|---:|---:|
| Living at year 50 | 120 | 125 |
| Sites held for at least one year | 535 | 321 |
| Sites held for at least ten years | 6 | 32 |
| Sites held for at least twenty years | 1 | 0 |

The longest run with woodpiles was 12,820 hours (19.1 years) on `1428`. More camps lasted a decade, but none made a full twenty years in this comparison.

Of 1,098 poles deposited, 871 went into shared roofs, five into four neighboring households, 219 were lost to ruin and three remained in stock. In 90 renewals the builder used another resident's pole. Each deposit traced to a cut, and each pole had exactly one use, loss or remaining place in stock.

#### The fifth harvest

**Verified · `ecbaa9f` · seed `1425` · `frontier-29` · save format `1`.** [Visit Kit's home](TECHNICAL.md#returning-timber). A straight stem grows back five years after each cut. Nobody gets a message when it's ready.

| Hour | What happened at `(29, 8)` and under Kit's roof |
|---|---|
| 746, 4170 | Wren cut the first two stems. |
| 8387, 12348 | Ari and then Fen cut a stem at the same spot. |
| 15708 | Five years after Fen's cut, a new stem was ready. |
| 16269 | Kit cut the fifth stem. |
| 16276–16277 | Kit delivered the pole to `(24, 7)` and covered the beam the following hour. |
| 16504 | Roan was born under Kit's roof. |

With [finite timber](#the-pole-next-door), Kit had an uncovered beam and no child at the same hour. The two histories had already diverged by then: Kit lived at a different address.

All 137 tests passed. Reopening the saved world at hour 16504 matched the complete headless state and all 157,521 incidents. In Chrome, the journal led from Kit's cut to Fen's and back to the site at the hour of regrowth. Returning to the paused world left its state intact. A `frontier-28` save from `663bb37` also reopened with all 41,263 incidents intact at hour 3834.

We replayed five worlds that died out under `--settlements`, with 30 founders each, fruit regrowth on, no interventions or new ages and the same birth rules. Each run stopped at extinction or year 200. A repeat harvest is a cut at a site already cut at least once.

| Seed | Births, finite → renewing timber | Repeat harvests | Outcome with regrowth |
|---|---:|---:|---|
| 1424 | 0 → 0 | 6 | Extinct at H36073 |
| 1425 | 4 → 15 | 115 | 5 alive at year 200 |
| 1426 | 3 → 3 | 2 | Extinct at H54416 |
| 1428 | 6 → 50 | 815 | 15 alive at year 200 |
| 1429 | 4 → 4 | 0 | Extinct at H54408 |

On `1425` the residents harvested 121 poles from just six sites. On `1429` nobody ever cut a stem, so there was nothing to regrow. The three extinctions occurred at exactly the same hours as before. This comparison covers only the five previous losses. It tells us neither how the other five worlds would fare nor how long the two surviving populations will last.

#### A forest for the grandchildren

**Measured · `f299034` · `frontier-28` → `frontier-29`.** [Repeat the ten pairs](TECHNICAL.md#timber-across-generations). Each world began with 30 founders and renewing food. Only timber renewal changed. Nobody intervened or began a new age.

At year 50, counting heads alone would have argued against regrowth. Two fewer people were alive. Yet 68 sites had already stayed occupied for a decade, compared with 32 under finite timber.

| Across ten worlds | Finite timber | Five-year regrowth |
|---|---:|---:|
| Living at years 25 / 50 / 100 / 200 | 198 / 125 / 194 / 221 | 196 / 123 / 259 / 1,013 |
| Worlds inhabited at year 200 | 5 | 7 |
| Born / reached 20 / became parents | 533 / 484 / 320 | 1,584 / 1,178 / 990 |
| Sites held for at least 1 / 10 / 20 years | 1,176 / 112 / 15 | 1,021 / 259 / 106 |
| Living roofers at year 200 | 176 | 934 |
| Of those, learned from another person | 141 | 922 |
| Deaths from hunger over 200 years | 48 | 205 |

Each arrow below compares the same seed. The first three counts are at year 200. The last counts distinct sites with a continuous 20-year stay at any time. A resident may travel and another resident may take over. A ruin or an hour without a resident breaks the run.

| Seed | Living | Know roofing | Learned it from someone | Sites held 20 years |
|---|---:|---:|---:|---:|
| 1421 | 89 → 321 | 71 → 298 | 59 → 292 | 6 → 25 |
| 1422 | 30 → 159 | 23 → 144 | 21 → 143 | 3 → 22 |
| 1423 | 49 → 152 | 36 → 140 | 25 → 138 | 1 → 14 |
| 1424 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 |
| 1425 | 0 → 5 | 0 → 5 | 0 → 4 | 0 → 1 |
| 1426 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 |
| 1427 | 41 → 115 | 37 → 107 | 28 → 107 | 0 → 18 |
| 1428 | 0 → 15 | 0 → 14 | 0 → 13 | 1 → 3 |
| 1429 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 |
| 1430 | 12 → 246 | 9 → 226 | 8 → 225 | 4 → 23 |

At `(14, 18)` on `1421`, residents kept a camp going for 47,590 hours, nearly 71 years. On `1428` the finite-timber world spent its last 8,657 inhabited hours without anyone who knew how to roof a shelter. With regrowth, 14 of the 15 people still alive at year 200 knew how. Thirteen had learned from another person.

The three remaining losses were `1424`, `1426` and `1429`. Regrowth also left `1425` with just five residents and no birth in the final 18 years. More people died of hunger across the renewing worlds; these counts do not adjust for how many people lived or how long they lived. Survival to the cutoff does not establish a stable population.

#### A pole for Jori

**Verified · `8e2b549` · seed `1427` · `frontier-30`.** [Follow the handoff](TECHNICAL.md#sharing-a-spare-pole). At hour 207 Gwen and Jori stood one step from Dara's camp. Both had gone looking for timber for the same uncovered beam. Gwen was still carrying food.

| Hour | What happened |
|---|---|
| 208 | Jori asked for a pole. Dara handed over the one stored at 183 and kept the one stored at 137. Neither walked that hour. |
| 209–210 | Jori detoured for a drink, still carrying the pole. |
| 213–214 | Jori delivered it to `(10, -9)` and covered the shared beam. |

Under `frontier-29`, the beam was still bare at 214. On `1422` at hour 784, Esme passed Wren's camp with just one pole left in its woodpile. Wren needed it that very hour to renew the roof.

Reopening at 214 matched the headless world and all 2,585 incidents. The migration journal led back to the handoff and returned to the paused hour. This shows one earlier repair. The effect on long-term survival is unknown.

#### Ari at the pears

**Verified · `b6217b6` · seed `1427` · `frontier-31`.** [Revisit the choice](TECHNICAL.md#food-or-water). At hour 18 Ari saw five portions at Bend pears. Hunger was 43, thirst 48. The river was seven steps away. From the bank it would take five steps to get back within reach of the pears.

| Rules | First meal after the choice | Drink | Both needs met by |
|---|---|---|---|
| `--pole-sharing` | H32 at Pear grove | H25, thirst 62 | H32 |
| `--food-and-water` | H18 at Bend pears | H26, thirst 64 | H26 |

Ari got a meal fourteen hours sooner for the price of waiting one more hour for water. In a separate in-memory replay, changing only Ari's thirst at the decision from 83 to 84 reversed the choice. Going straight to water would bring thirst to 98. Stopping for a meal would bring it to 100.

**What could go wrong?** On `1425` at hour 153, Wren chose the last portion at Pear grove. Dina won it. Both the decision and the empty-handed outcome are in Wren's history. On `1422` at hour 188, Cora passed four portions in the summer heat and reached water at thirst 97.

Reopening Ari's world at hour 26 matched all 292 incidents and the full headless state. The new rule also changed later encounters: on `1427`, Yara handed Jori a pole at hour 211. [Dara's handoff](#a-pole-for-jori) belongs to `frontier-30`.

#### Bela remembers six

**Verified · `13b03cd` · seed `1427` · `frontier-31`.** [Compare food memories](TECHNICAL.md#compare-food-memories). At hour 20 Bela set out on the four-step walk to Pear grove, remembering eight portions there and six at Bend pears. At hour 25 Bela saw six at the grove.

At hour 64 both patches looked equally good from memory. [Bela chose the three-step walk to Bend pears](docs/bela-at-hour-64.png) and ate at 67. In a separate replay of the decision, changing only the remembered six at the grove back to eight sent Bela toward the grove. The actual stocks at 64 were two at the grove and five at the bend.

A new count can leave a choice intact. At hour 45 Cora chose Hill pears with either four or five portions in mind. Both comparisons left the paused world and its 697 incidents unchanged. These are tests of a single decision; the alternative walks end at the first step.

#### A meal, a pole and 200 years

**Measured · `1b05fa5` · `frontier-29` → `frontier-31`.** [Repeat the comparison](TECHNICAL.md#survival-with-pole-sharing-and-meal-decisions) · [All 20 censuses](docs/decision-census.jsonl). Ten matched seeds started with 30 founders each, renewing fruit and timber, no interventions and no new ages. Only the second group could share spare poles and weigh a meal against the walk to water. The controls reproduced the timber study's population, roofing and settlement counts.

| Across ten worlds | Timber regrowth | Both decisions |
|---|---:|---:|
| Living at years 25 / 50 / 100 / 200 | 196 / 123 / 259 / 1,013 | 202 / 122 / 263 / 1,005 |
| Worlds inhabited at year 200 | 7 | 6 |
| Born / reached 20 / became parents | 1,584 / 1,178 / 990 | 1,561 / 1,169 / 976 |
| Deaths from hunger | 205 | 170 |
| Sites held for at least 1 / 10 / 20 years | 1,021 / 259 / 106 | 1,031 / 227 / 72 |
| Living roofers / learned from another person at year 200 | 934 / 922 | 918 / 905 |

| Seed | Living at 200 | Sites held 20 years | Hunger deaths | Last death H or still inhabited |
|---|---:|---:|---:|---|
| 1421 | 321 → 214 | 25 → 14 | 36 → 8 | alive → alive |
| 1422 | 159 → 217 | 22 → 20 | 7 → 5 | alive → alive |
| 1423 | 152 → 87 | 14 → 10 | 63 → 19 | alive → alive |
| 1424 | 0 → 0 | 0 → 0 | 8 → 9 | 36073 → 36073 |
| 1425 | 5 → 0 | 1 → 0 | 4 → 5 | alive → 103200 |
| 1426 | 0 → 0 | 0 → 0 | 7 → 6 | 54416 → 54837 |
| 1427 | 115 → 181 | 18 → 16 | 6 → 35 | alive → alive |
| 1428 | 15 → 24 | 3 → 2 | 7 → 6 | alive → alive |
| 1429 | 0 → 0 | 0 → 0 | 7 → 9 | 54408 → 54989 |
| 1430 | 246 → 282 | 23 → 10 | 60 → 68 | alive → alive |

On `1425` six people were alive at year 100, one more than in the control. The last birth had already happened at H54816. The last resident died at H103200. In the control, five lived to the cutoff, though nobody had been born in 18 years.

Four worlds finished with more people, three with fewer and three unchanged. All seven seeds with a generation-long settlement in the control had fewer such sites under the combined rules. Hunger deaths are raw counts; exposure varies with population. These ten pairs cannot separate the two decisions or establish a general survival effect.

#### One hour to spare

**Verified · `5e7ae43` · seed `1421` · `frontier-34` → `frontier-35`.** [Follow Cora](TECHNICAL.md#turning-back-for-camp). At hour 1626 Cora set out from `(10, -5)` for a spare pole. Nobody else was there. Without another use the bed would fall to ruin at 1674.

The first 16,153 incidents matched. At 1644 Cora counted 15 steps home and allowed time for food and water. She broke off the search, stopped twice to drink, ate at Hill pears and slept under her roof at 1673. Under the previous rules she kept searching until 1652 and found the stone ring at 1677.

We ran two matched pairs for 50 years with 30 founders, renewing fruit and timber, and no interventions. The third column counts breaks in continuous occupancy where the camp fell to ruin and the last use was the start of a spare-pole trip. A site can suffer several breaks. The last two columns count distinct sites.

| Seed | Spare-pole trips | Breaks after departure | Sites held 10 years | Sites held 20 years |
|---|---:|---:|---:|---:|
| 1421 | 368 → 381 | 17 → 6 | 9 → 13 | 5 → 4 |
| 1430 | 508 → 567 | 28 → 10 | 9 → 15 | 5 → 8 |

Mara still lost her camp at `(13, -8)` at hour 3403 in both runs. Two seeds give us individual histories and mixed results for generation-long stays.

#### Four berries in memory

**Verified · `4167c24` · `frontier-36`.** [Follow Mara](TECHNICAL.md#seasonal-blackberries) on seed `1422`. At hour 179 she saw four portions on the bush at `(14, 23)`. That winter, at hour 610, Kira picked the last portion and saved a third for Mina.

At 622 Mara could reach a pear. She walked two steps for the four portions she remembered instead. At 624 she saw the bare bush and turned toward `(13, 22)`. There she found one portion, took an hour to drink and ate at 627.

On seed `1423`, Yara picked the last portion at `(14, 19)` at 131. Under `frontier-35` the wild pear tree replaced it at 144. Under `frontier-36` the bush stayed empty until summer began at 168. Reopening the save at 167 reproduced the next 60 hours and every incident.

#### The storm at Ari's field

**Verified · `fce7154` through `b390e83`.** [Inspect the field and world survey](TECHNICAL.md#fields-herds-and-weather). On `1422` under `frontier-40`, [Ari](docs/ari-field-312.png) caught a goat at `(31, 7)` at hour 242. At 260 she saw a whole crop spoil. She sowed at 289, tended at 293 and fed the goat at 303. At 312 she took shelter. The plants ripened at 313.

At 312 the [regional survey](docs/regional-survey-312.png) counted 12,445 wild goats and 5,979 wild horses. Under `frontier-39` a distant region starting at `(16384, -16384)` went from 51 goats and 25 horses to 60 and 29 by that hour. The same history unfolded with and without observation. On `102860` an impact at hour 24 emptied a distant region. Nobody in the valley reported it.

Other histories show the costs. Under `frontier-37`, Finn left a row untended on `1421` and lost it at 480. Mara saw frost take hers at 504 and kept her spare food the next autumn. Under `frontier-38` on `1407`, two hunters stalking the same goat at 62 got one meal between them. On `1452` under `frontier-39`, a hurricane stripped the roof at `(17, 26)` at 456. The fruit spoiled before Dina could use the pole stored at 244 to replace the covering that same hour.

**A different lunch.** On `1421`, Mara saw both portions of her first crop spoil at 170. At 254 under `frontier-39` she ate stored food. With `frontier-40` she harvested a portion and left the reserve intact. Dara was away when her own crop spoiled and did not learn that lesson.

| Ten paired worlds, ten years each | Weather | Learn from spoilage |
|---|---:|---:|
| Rows planted | 963 | 1,053 |
| Portions eaten from fields | 191 | 916 |
| People alive at year ten | 281 | 279 |

The [ten pairs](docs/harvest-census.jsonl) show much more use of cultivated food. They do not establish a survival benefit. Every run began with 30 founders. No individual world reached the combined population shown here.

#### Ten valleys

**Measured · `97710d4` · `frontier-22` · regrowth on.** [Run the cohort](TECHNICAL.md#population-across-generations). All ten worlds died out within 122 years. The population fell from 300 to 167 at year 25, 52 at year 50 and two at year 100. At year 200 there was nobody left.

| Seed | Living at 25/50/100 | Born / reached 20 / became parents | Last birth H | Deaths: hunger / age | Extinction H | First base H | Migrants | Last roofer died H | Busiest camp / all deposits | Spoiled |
|---|---|---|---|---|---|---|---|---|---|---|
| 1421 | 15/2/0 | 2/2/0 | 7171 | 5/27 | 56227 | 91 | 21 | 56227 | 583/3176 | 668 |
| 1422 | 20/7/0 | 4/4/0 | 1171 | 1/33 | 56047 | 116 | 27 | 56047 | 633/4071 | 922 |
| 1423 | 14/7/1 | 5/5/1 | 29496 | 7/28 | 81912 | 119 | 18 | 59064 | 398/2979 | 674 |
| 1424 | 13/2/0 | 0/0/0 | — | 7/23 | 36073 | 117 | 8 | 36073 | 40/127 | 25 |
| 1425 | 16/4/0 | 1/1/0 | 230 | 5/26 | 51974 | 121 | 12 | 51974 | 45/135 | 34 |
| 1426 | 16/2/0 | 1/1/0 | 229 | 5/26 | 52645 | 149 | 13 | 35034 | 63/202 | 38 |
| 1427 | 16/3/0 | 2/2/0 | 408 | 3/29 | 52056 | 117 | 20 | 52056 | 332/3570 | 866 |
| 1428 | 20/9/0 | 5/5/0 | 1632 | 4/31 | 56923 | 122 | 20 | 56923 | 219/695 | 152 |
| 1429 | 12/3/0 | 4/3/0 | 641 | 10/24 | 51713 | 117 | 11 | 51713 | 23/54 | 9 |
| 1430 | 25/13/1 | 9/9/1 | 18491 | 0/39 | 68891 | 93 | 30 | 61780 | 552/3159 | 673 |

**Replacement failed.** Of 33 people born after founding, 32 reached 20. Only two had children. Hunger accounted for 47 deaths and old age for 286. On `1430` every death was from age. Food grew back, but a family day requires a covered private home, enough food and water, no dependent and a free neighbouring plot. A shared camp roof does not qualify.

Through year 60 on `1430`, Kit's last home roof went up at hour 8497. It lost its covering 672 hours later. Kit turned 20 at 13800. Of the first eight children, only Tess had a home roof at any point from age 20 to 40. Tess roofed the bed at 17951 and had Alba at 18491. This explains a specific missed opportunity; the cohort does not isolate each requirement's effect.

Camps received 18,168 portions; 4,061 spoiled. Between eight and thirty people per world adopted a base. On `1423` the last roofer died 22,848 hours before the last resident. These are ten fixed histories, not a forecast for other rules.

#### Housing and population

[Repeat the comparison](TECHNICAL.md#population-across-generations) on seeds `1421`–`1430`. Each world starts with 30 founders, regrowth on and no external inputs. Each run lasts 200 years (134,400 hours), with no new age after extinction. Use the same seed in each column. The control includes reserves and council votes, which the earlier [ten valleys](#ten-valleys) did not.

**Councils alone (`frontier-24`).** Two worlds had no births. Of the 28 children born in the others, 27 reached age 20 and none had children. The last death across all ten worlds came at hour 56,923, during year 85.

**Camp families (`frontier-25`).** Five of ten worlds still had residents at year 200. Across all ten there were 276 births, 191 under camp roofs. Of the 245 who reached age 20, 155 became parents. At years 25, 50, 100 and 200, the combined populations were 178, 86, 79 and 116. The control counts were 156, 45, 0 and 0.

Only the first two data columns below are the council control. “Parents” counts children born after founding who went on to have children. H is the hour of the last death; “alive” means the run stopped with at least one living resident.

| Seed | Control births | Control end H | Camp rules: born / reached 20 / parents | Born at camp | Living at 25/50/100/200 | End H |
|---|---|---|---|---|---|---|
| 1421 | 0 | 33411 | 80/68/50 | 58 | 18/11/22/40 | alive |
| 1422 | 4 | 56047 | 65/57/42 | 47 | 25/18/17/33 | alive |
| 1423 | 3 | 56394 | 39/36/22 | 33 | 16/9/14/16 | alive |
| 1424 | 0 | 36073 | 0/0/0 | 0 | 12/2/0/0 | 36073 |
| 1425 | 1 | 51974 | 2/2/0 | 1 | 17/5/0/0 | 56860 |
| 1426 | 1 | 52645 | 2/2/0 | 1 | 15/3/0/0 | 53064 |
| 1427 | 3 | 52992 | 41/35/23 | 29 | 20/10/14/18 | alive |
| 1428 | 5 | 56923 | 6/5/0 | 1 | 17/8/0/0 | 56912 |
| 1429 | 4 | 51713 | 5/4/0 | 1 | 13/4/0/0 | 51713 |
| 1430 | 7 | 56808 | 36/36/18 | 20 | 25/16/12/9 | alive |

On `1421` the control had no births. With camp families there were 80 births and 40 people alive at year 200. On `1424` neither run produced a birth. Every world that died out under the camp rules had at most one camp birth. Survival to the cutoff is no guarantee of replacement: `1430` still had nine residents, but its last birth was over 22 years earlier.

**Reclaimed homes (`frontier-26`).** The same five worlds survived, with 121 people at year 200 instead of 116. There were 289 births, 196 at camp. Of the 263 who reached 20, 168 became parents. Residents made 44 claims, one directly from a parent. They replaced 11 coverings on reclaimed frames. The repair count measures work, not distinct houses.

| Seed | Born / reached 20 / parents | Born at camp | Claims / from parent / repairs | Living at 25/50/100/200 | End H | Change at 200 vs camp families |
|---|---|---|---|---|---|---|
| 1421 | 80/72/53 | 64 | 7/1/1 | 18/11/22/40 | alive | 0 |
| 1422 | 64/55/39 | 46 | 6/0/1 | 23/15/17/34 | alive | 1 |
| 1423 | 42/39/27 | 31 | 10/0/4 | 17/12/14/16 | alive | 0 |
| 1424 | 0/0/0 | 0 | 0/0/0 | 12/2/0/0 | 36073 | 0 |
| 1425 | 2/2/0 | 1 | 0/0/0 | 17/5/0/0 | 56860 | 0 |
| 1426 | 2/2/0 | 1 | 1/0/0 | 15/3/0/0 | 53064 | 0 |
| 1427 | 36/34/20 | 20 | 6/0/3 | 21/11/13/14 | alive | -4 |
| 1428 | 6/5/0 | 1 | 2/0/0 | 17/8/0/0 | 56912 | 0 |
| 1429 | 5/4/0 | 1 | 1/0/0 | 13/4/0/0 | 51713 | 0 |
| 1430 | 52/50/29 | 31 | 11/0/2 | 27/18/17/17 | alive | 8 |

Two worlds finished with more people, one with fewer and seven with the same number. On `1430`, the population at year 200 rose from nine to seventeen. The last birth moved from hour 119,142 to 131,413. On `1427` the population fell from eighteen to fourteen. All five extinctions occurred at exactly the same hours as with camp families alone.

**What changed survival?** In these ten matched histories, allowing births under shared roofs took survival from zero worlds to five. Reclaiming homes changed who lived where and how many people remained, but saved no additional world. The five losses all had zero or one camp birth, and nobody born in those worlds became a parent. A useful next comparison is to follow the failed family days in those five worlds and identify the first unmet condition.

**Later voyages:** solo paddlers can now [bring cargo back](#beyond-the-founding-river). Crewed voyages and passing on sailing directions remain ahead. An island community could forget its place of origin and rediscover it. A voyage returning from the opposite direction could be evidence for a round world. Neither the voyage nor the conclusion is guaranteed.

### 3 · Early civilization

**Question:** Can people create an institution powerful enough to make a terrible decision?

- Give groups stores, obligations and resource disputes. Let them adopt rules, select representatives, fund work, trade, split or fail. Add cultural memory, faith, notation and writing as these become possible.
- Build the first inspectable civic artifact from actual causes: a decision, who supported it, what it cost, what changed and who recorded it. Follow a family and a public building through time.
- Add the switch between physical truth and a person's or group's knowledge. Reveal only what that group has learned, including inaccuracies.
- **Exit:** a council can reject a useful proposal for an understandable reason. Its records match the real allocation. Two groups can disagree. A practice can survive a change of leadership or die with an institution. None of this requires generated prose.

#### The marks Una left

**Verified · `5bfb2be`, `2435477` · seed `1508` · `frontier-41`.** [Follow the tally](TECHNICAL.md#council-tallies) at `(12, -17)`. Una and Rae voted to share at hour 273. Una spent the next hour cutting two marks for sharing. The roof failed at 847. Una lost her office. The stick survived.

At 964 Rae stood for keeper. Under `frontier-40` she wanted first claim on the portion she had stored at 961. The vote tied and she refused Una at 970. Under `frontier-41` both voters read the tally and backed sharing. Rae marked the new count at 965. She handed Una the portion at 970. Una fed a third to Iris at 971.

The same valley kept a different rule at `(10, -10)`. Ena and Jori followed a tally that favored the contributor. At 959 Jori asked for the last portion and went away hungry.

On `1425`, Tavi left at 567. The tally disappeared with the camp at 617. Clearing the bed again at 633 did nothing for the records department.

Reopening the save at 963 reproduced the election and its aftermath. Chrome followed the vote back to Una's tally at widths of 390 and 1,280 pixels. The paused world and all 13,793 incidents at 971 matched headless replay.

#### The second request

**Verified · `5f1dd2f` · `frontier-32`.** On `1406`, Cora refused Dara the last stored portion at hour 320. At 361 Dara remembered and ate from the tree instead. With `frontier-31` Dara spent the hour asking and was refused again. On `1405`, Quin shared food with Rae at 208. At 367 Rae offered Quin a third and handed it over at 368.

#### A pole for a meal

**Verified · `8e33085` · `frontier-33`.** On `1427`, Gwen picked trail food at hour 204 and [traded it to Yara](docs/traded-pole-209.png) at 209. Yara kept one pole. Gwen carried the other home, delivered it at 215 and covered the roof at 216. The fruit spoiled on Yara's shelf at 228. On `1421`, Dara kept the only pole at 208. Jori kept the meal. Both lost an hour.

#### What Mina took with her

**Verified · `26211e6` · `frontier-34`.** On `1430`, the vote at `(11, 20)` tied at hour 5861. The contributor kept first claim. Mara spent the next hour teaching that rule to Mina. At 12554 Mina voted for the same practice at `(13, -10)`. Mara voted that way too, because the tree was low. Mina still remembered the lesson when Mara died at 34876.

On `1422`, Dara taught Kit to share the last portion at 3204, following a vote at 776. Kit retained the practice when Dara died at 34690. These histories demonstrate the survival of two different customs. They do not measure how often a custom spreads.

**[Settlement inspector](TECHNICAL.md#camp-life) · `fe4dc57`.** [Mina's settlement](docs/camp-vote-12554.png) had two residents, a keeper, one portion and two poles at 12554. Reopening the save matched all 140,995 incidents. Chrome at 320, 390 and 1,280 pixels followed the lesson and the earlier vote. At 390 and 1,280 pixels we also opened a settlement from the map, inspected both sides of Gwen's trade and revisited Dara's refusal.

#### Gwen at the bank

**Verified · `c1fd9fe` · seed `1427` · `frontier-31`.** [Switch the fruit map](TECHNICAL.md#fruit-on-the-map) at hour 56. [Gwen remembers one portion](docs/gwen-memory-56.png) at Redcurrant bank from hour 52. [The bank is empty](docs/gwen-actual-56.png). Hale, Gwen's adult child, ate the last portion at 55. Gwen sets out for the bank anyway.

At hour 59 Gwen sees the empty bank and turns toward Low orchard. Bend pears held four portions at 56 but never appeared on Gwen's map. In Chrome at widths of 320, 390 and 1,280 pixels, switching views, changing people and revisiting the walk left the paused state and all 614 incidents intact.

#### Who gets the last pear?

**Verified · `f9ea552` and `4586644` · save format `1`.** [Compare the two rules](TECHNICAL.md#the-last-portion-and-the-vote) on seed `1427` at `(10, -9)`.

| Hour | Camp reserve · `frontier-23` | Elected keeper · `frontier-24` |
|---|---|---|
| 232 | Gwen stocked one portion. | Gwen stocked the same portion. |
| 233 | Gwen put away a second portion. | Gwen and Jori spent the hour voting. Both backed sharing. [Gwen became keeper](docs/keeper-233.png). |
| 264 | Gwen stocked a portion due to spoil at 288. | Same deposit and expiry. |
| 276 | Jori asked for the last portion. Gwen was present and had first claim. Jori's hunger reached 40. | [Gwen applied the vote](docs/council-276.png). Jori ate the portion. Hunger fell to zero. |
| 282 | Gwen ate the stored portion. | Gwen ate from the tree. |

**A motion can fail.** On `1406`, Cora had put away the only portion. The tree had one left. She expected to need her share before it spoiled. At hour 313 she voted to protect it and Dara voted to share. The tie kept contributor priority. At 320 Dara asked and Cora refused. The portion was still on the shelf.

**The office can change hands.** On `1422`, Dara became keeper at `(10, -6)` at 486. The roof failed at 794, ending the agreement. By 816 the residents had elected Jori. Both meetings backed sharing.

All 126 tests passed. We reopened the council world at 276 and matched the complete state and all 3,191 incidents to a headless run. Chrome followed the ruling to the vote and the original deposit. The journal also fit a 390-pixel viewport. The observer keeps this record; the residents have no written minutes.

#### Beyond the founding river

**[Follow the travellers](TECHNICAL.md#families-on-the-move) · `042398f`, `ee080fc` · seed `1422` · `frontier-46`.** At H33 [Yara learned from Zev](docs/yara-lesson-33.png). The lesson links to Zev’s work at H25. [Una launched a boat](docs/una-launch-55.png) at H55. Finn caught a fish at H64 and ate it on his own bank four hours later.

Rae and Vale packed two portions at H196, leaving one on the tree. At H231 they both adopted the bed at `(14, 22)`. At H232 Una set off because she remembered two other people and no food at her bed at H76. On [the regional map at H240](docs/waterways-240.png) five camps had residents, three had none and three were ruins.

There are two ways to start exploring after the founders die. On `1421` with `--aspirations`, Fen learned about packing for river travel at H3239. On `1414`, Iris saw water at `(12, 4)` at H8617 and wondered where it led. She later wanted to provide food. At H13316 she set out with the meal she had put away at H13299. She had neither a teacher’s route nor a navigation lesson.

On `1430` with `--parties`, Ena and Dara packed at H381, gave up for lack of water at H388 and tried again at H1020. Dara checked the site while Ena took a meal. Both chose the same bed at H1061. On `1421` with `--boats`, Cai went ashore at H435, loaded a portion at H436, left three behind and brought it back to the launch at H445. Another test put an experienced sailor on a salt beach. It demonstrates coastal fishing. Whether a population reaches the coast on its own is a separate question.

**[Four valleys at year 25](TECHNICAL.md#families-on-the-move).** Same seeds, 30 founders, regrowth, no interventions or new ages. Distances count grid steps beyond the original valley to the most distant camp still in use with a living resident. The comparison changes both the terrain and the people’s choices.

| Seed | Harvest first · 40 | Council tallies · 41 | Boats · 46 | Parties that settled together / set out · 46 |
|---|---:|---:|---:|---:|
| 1421 | 17 | 17 | 32 | 0 / 1 |
| 1422 | 15 | 15 | 24 | 6 / 7 |
| 1427 | 15 | 15 | 23 | 0 / 4 |
| 1430 | 14 | 14 | 31 | 3 / 6 |

All four valleys reached farther at this census. The number alive across them was 99, 100 and 97 respectively. These runs show a wider distribution without a demonstrated survival gain. Solo river journeys on foot by people born after founding rose from one under the previous rules to nine with boats. A journey can still fail, and an adopted bed can fall to ruin.

**Verification.** 307 .NET tests and 15 Node tests passed. Seven older histories matched the previous build byte for byte. At widths of 390 and 1,280 pixels, the observer followed a lesson, an expedition, a boat launch and a cargo run. Reopening H240 reproduced the complete state and all 3,571 incidents.

### 4 · Societal advancement

**Question:** Can a community raise another generation and afford to let somebody spend the day building?

- Start with household formation. Follow births, care, access to a roof, food, water and room for a child. Count who grows up to raise children of their own. Keep the failed settlements in the study.
- Let a surplus support regular trades, apprenticeships and education. Follow the cost of a carpenter's meals back through the market to the households supplying them. A poor harvest can put the carpenter back in the fields.
- Let families pass on obligations and property. Give people reasons to keep accounts, agree on currency, dispute an inheritance, enforce a law or exclude a neighbor. Follow how wealth, status, kinship and faith shape local customs.
- Measure population growth and computing cost separately. Start with 30 founders, then test 1,000 and 5,000 individuals in one world. Keep individual decisions and compare the whole history after each optimization. Investigate larger populations as the evidence allows.
- **Exit:** show a community replacing its founders across generations, a household supporting a specialist and an apprentice carrying on the work. Explain a second history in which the same arrangement breaks down. Report the tested population range and its limits.

#### Family days

**[Ten valleys over 50 years](TECHNICAL.md#count-family-days) · `frontier-46` · seeds `1421`–`1430`.** From 300 founders, 214 people were alive at year 25 and 132 at year 50. Only 82 founders lived through an eligible family day. Across all generations there were 108 births. Of those born during the study, 45 became parents themselves.

| Seed | Living at 25 / 50 | Founders with a family day | Births | Parents born here | Days with no free plot |
|---|---:|---:|---:|---:|---:|
| 1421 | 22 / 12 | 7 | 12 | 5 | 24 |
| 1422 | 27 / 23 | 8 | 20 | 9 | 38 |
| 1423 | 23 / 20 | 10 | 16 | 8 | 8 |
| 1424 | 18 / 5 | 7 | 1 | 0 | 0 |
| 1425 | 17 / 6 | 8 | 4 | 1 | 0 |
| 1426 | 19 / 4 | 6 | 3 | 0 | 0 |
| 1427 | 21 / 13 | 7 | 12 | 6 | 0 |
| 1428 | 25 / 18 | 9 | 14 | 6 | 2 |
| 1429 | 15 / 4 | 9 | 3 | 0 | 0 |
| 1430 | 27 / 27 | 11 | 23 | 10 | 8 |

Of 1,541 adult family days, 694 were spent caring for a dependent. On 86 the adult was away whenever free of care. On 315 they reached home or camp but were sleeping or doing something else. On 228 they were available but lacked a usable roof. On 30 hunger or thirst intervened. On 80 every condition except a free neighboring plot was met. The remaining 108 ended in a birth.

Location matters. On `1422` the last obstacle was a plot on 38 days. On `1426` nobody got that far and failed. There, 60 days ended with the adult at home or camp at some point but never free and awake there. A change to land use alone would miss those households. These counts describe the best opportunity each day; they cannot predict the outcome of changing a rule.

#### A plot beyond the pears

**[Making time for a family](TECHNICAL.md#making-time-for-a-family) · `45bf8ca` · `frontier-47` and `frontier-48`.** On `1427`, Finn goes for water at H325, three hours before Fen is born. He drinks, walks home and sets aside an hour under his roof. On `1426`, Oren sets off early too. He reaches the river at H178. His family day ends without a birth.

At H601 on `1425`, Zev has time, water, food and a roof at `(26, 18)`. No adjacent plot is available. Under `--family-days` he remembers the failed search and goes back to his other work. Under `--households` he knows the walk past the pears at `(25, 18)` to a free plot at `(25, 19)`. Kit is born under the shared roof. The child starts with the walk, an empty plot and no idea how many pears are on the tree.

On `1421`, Fen wakes under the trees at H14043. Sela is under a roof next door. Fen walks over at H14044 and sees a portion left on the tree at H14045. The water is beside the bed. Fen joins Sela's household.

**[Same ten valleys, 50 years](TECHNICAL.md#count-family-days).** Each group started with 300 founders in total. No interventions or new ages.

| Rules | Living at 25 / 50 | Births | Parents born here | Days blocked by land | Two-step plots |
|---|---:|---:|---:|---:|---:|
| Boats · 46 | 214 / 132 | 108 | 45 | 80 | 0 |
| Family days · 47 | 212 / 130 | 111 | 49 | 88 | 0 |
| Households · 48 | 217 / 151 | 132 | 59 | 11 | 21 |

Making time alone gave three more births and two fewer people alive at year 50. With the household changes, five valleys had more residents than under boats, two had the same number and three had fewer. On `1423` the population returned to 30. On `1430` it fell from 27 under boats to 18. In four valleys nobody born there had become a parent by year 50. The cohort still falls short of replacing the founders.

#### One day with 5,000 people

**[Headless scale check](TECHNICAL.md#measure-population-scale) · `914fc2f` · `frontier-46` · seed `1422`.** Each hour, after arranging care, the simulation builds an index of dependents by caregiver for that hour's decisions. Previously it searched the whole population repeatedly, even for adults with no child in their care.

| Starting population | Time for one day before | After | 95th percentile per hour after | Incidents |
|---|---:|---:|---:|---:|
| 30 founders | 4.7 ms | 4.1 ms | 0.225 ms | 380 |
| 1,000 people | 713.7 ms | 231.0 ms | 10.529 ms | 9,323 |
| 5,000 people | 17,635.8 ms | 1,324.6 ms | 71.113 ms | 42,562 |

Median of three timed runs after one warm-up at each size, compared with `390952f` on Windows, Ryzen 7 5700X3D, .NET SDK 10.0.116. Each size produced the same final snapshot and ordered journal across builds. At 5,000 people the simulation thread still allocated about 336 MB over the day. The two larger populations are synthetic. Long-lived cities, save growth, recovery and the observer still need separate trials.

**Verification.** All 309 .NET tests and 15 Node tests passed. Eight ordinary histories matched the previous build, including 224,255 incidents at year 25 on `1422`. Repeating the family study with the index reproduced all ten census rows.

#### Crowded banks and a growing journal

**[Crowded day](TECHNICAL.md#measure-population-scale) · `3dda144` · seed `1422` · `frontier-46`.** When two people look at the same ground the simulation can reuse the survey of where fruit grows. Each person still sees the current stock for themselves. The first resident to check for crowding after movement also triggers a count of who is standing where. Each resident sees only their own cell and its four neighbors.

| Synthetic population | Pairs of adjacent homes | Before · `801c509` | After · `3dda144` | Incidents |
|---|---:|---:|---:|---:|
| 1,000 | 1,429 | 233.6 ms | 133.2 ms | 10,105 |
| 5,000 | 7,448 | 1,485.3 ms | 731.6 ms | 49,387 |

Median wall time for 24 hours across three timed runs after a warm-up on the same Windows machine as above. Both builds ran the new `--dense` fixture. Each population's final state and ordered history matched in all six runs. These are short headless trials with closely spaced homes. We still need to measure the cost of established cities over many years.

**[Ten years of hourly saves](TECHNICAL.md#measure-save-growth) · `frontier-48` · seed `1422`.** A separate world began with the ordinary 30 founders. On each reopening the clock, complete state and history matched. Sizes are decimal MB.

| Year | Living | Incidents | Managed heap | Closed save | Reopen |
|---|---:|---:|---:|---:|---:|
| 1 | 34 | 9,584 | 13.8 MB | 0.79 MB | 0.40 s |
| 5 | 32 | 49,408 | 27.9 MB | 3.62 MB | 1.32 s |
| 10 | 33 | 98,243 | 43.7 MB | 7.11 MB | 2.88 s |

**Verification.** All 334 .NET tests and 15 Node tests passed. Ten earlier histories matched `801c509`. Reopening Kit's world at H601 reproduced the observer state and all 7,927 incidents. The migration journal showed the route to the plot. Rewinding to H600 took us to the hour before the birth.

#### A roof further downriver

**[Growth across generations](TECHNICAL.md#growth-across-generations) · `1a8415f` and `e138f5f`.** On `1436` with `--generations`, Cora drinks at H120. She is 43. At H121 she sets aside an hour under her camp roof and Kit is born. Turn off regrowth and she spends that hour looking for fruit.

On `1408` Dina wins a portion at H56. Under `--generations` she starts walking home. Under `--homesteads` she sees three portions left, knows fresh water one step away and can cover the bed with two boughs. She settles at `(25, 18)` at H57. The roof goes up at H61. At another bed on `1424`, Sela works out how a beam could rest across two forks at H584. It takes her until H593 to get a roof over them.

On `1422`, Dara welcomes Kit at `(10, -7)` at H168. Kit grows up and welcomes a child at `(7, -40)` at H13655. The second camp had a resident for just 49 hours before the birth. Over the first 50 years, 16 of the 42 births at outlying camps in this valley had a parent who was also born at an outlying camp.

**Verification.** All 357 .NET tests and 16 Node tests passed. Ten earlier histories matched `86b88b9` byte for byte. Reopening Sela's world at H593 reproduced the complete state and 8,365 incidents. The observer's history at H584 showed her discovery. With regrowth off on `1436`, two births and 27 hunger deaths were recorded by H408. On `1420` a wildfire emptied all five portions at Low orchard at H264.

#### Three camps at once

**[Founding journeys](TECHNICAL.md#founding-journeys) · `8207d3b` · `frontier-51`.** On `1423`, Vale leaves `(38, 7)` at H5424 and settles at `(51, 15)` at H5455. Ivo sets out from Vale's camp at H9793 and wins a meal near `(43, 10)`. At H9813 Ari still has the first bed, Vale the second and Ivo the third. The last walk brings Ivo closer to the valley. This valley's longest uninterrupted overlap of three linked sites lasts 6,990 hours, a little over ten years.

On `1422`, Finn takes Roan from `(8, -2)` to `(6, -30)` between H1800 and H1847. Cora stays. On `1430`, Zev fills a skin at H286 and drinks the water at H301, thirteen steps from where he filled it. People still lose the bank, spend their last meal and give up a search.

**Fifty years, ten valleys.** Each run began with 30 founders, renewing resources and no interventions or new ages. Each arrow compares `--homesteads` with `--branches`. The edge measures grid steps beyond the valley to the furthest occupied camp at the census. An edge of zero here means no inhabited camps. The last column counts new sites founded from a camp under `--branches`, then how many had residents at year 50.

| Seed | Living | Inhabited camps | Edge | Branches founded / inhabited |
|---|---:|---:|---:|---:|
| 1421 | 68 → 71 | 14 → 24 | 42 → 42 | 8 / 1 |
| 1422 | 91 → 90 | 18 → 24 | 39 → 44 | 8 / 4 |
| 1423 | 80 → 82 | 12 → 16 | 34 → 34 | 7 / 2 |
| 1424 | 18 → 23 | 0 → 1 | 0 → 10 | 0 / 0 |
| 1425 | 18 → 24 | 2 → 3 | 11 → 10 | 0 / 0 |
| 1426 | 13 → 11 | 4 → 0 | 12 → 0 | 0 / 0 |
| 1427 | 65 → 89 | 10 → 21 | 21 → 30 | 7 / 5 |
| 1428 | 40 → 34 | 2 → 8 | 3 → 27 | 1 / 1 |
| 1429 | 14 → 15 | 3 → 3 | 9 → 11 | 0 / 0 |
| 1430 | 85 → 97 | 16 → 19 | 43 → 26 | 8 / 3 |

Living residents rose from 492 to 536 and inhabited camps from 81 to 119. Outlying sites held continuously for 20 years with a birth during the stay rose from six to fourteen. Hunger deaths totalled 51 and 52. The furthest occupied camp across the ten valleys moved from 43 to 44 steps. Only `1423` reached three linked settlements at once in this window. The comparison includes water carrying, departures and the longer life of completed camps; it cannot isolate the effect of each change.

**Verification.** All 365 .NET tests and 18 Node tests passed. Ten earlier histories matched `b92053f` byte for byte. Reopening H9813 reproduced the complete world and 156,121 incidents. At widths of 390 and 1,280 pixels, the observer followed all three camps both ways, revisited Ivo's departure and returned to the paused hour.

#### The walk Mara took

**[Exploring for curiosity](TECHNICAL.md#exploring-for-curiosity) · `d538de0` · `frontier-52`.** On `1421`, Mara wakes at H119 under a roof beside fresh water. At H120 she picks a spare pear and leaves both stored portions under the roof. At H124 she steps off her familiar trail. She eats at `(11, -23)` and `(16, -42)`. At H192 she turns for home, a walk of 49 steps. Two meals later she reaches her bed at H262 with 51 new cells on her trail. While she was away, the crop she planted at H98 spoiled on the row.

Lio stays. On `1423` he packs at Low orchard at H466, eats at `(7, 31)` and walks on. At H532 he wins a meal beside fresh water at `(-9, 31)`. Three portions remain. He knows how to build a roof, has the wood and remembers his open bed back home. At H533 he clears a new one.

**Fifty years, ten valleys.** Each pair started with the same 30 founders, regrowth and no interventions or new ages. Arrows compare `--branches` with `--curiosity`. Reach is the greatest distance beyond the valley on anyone's recorded trail. The last column counts solo curiosity trips and how many reached at least 24 grid steps from the traveller's bed.

| Seed | Reach | Living | Hunger deaths | Trips / distant |
|---|---:|---:|---:|---:|
| 1421 | 47 → 65 | 71 → 94 | 4 → 3 | 69 / 50 |
| 1422 | 67 → 71 | 90 → 97 | 0 → 0 | 62 / 48 |
| 1423 | 65 → 52 | 82 → 70 | 0 → 3 | 66 / 48 |
| 1424 | 44 → 40 | 23 → 21 | 1 → 4 | 32 / 25 |
| 1425 | 34 → 47 | 24 → 22 | 11 → 9 | 111 / 83 |
| 1426 | 28 → 34 | 11 → 17 | 12 → 9 | 177 / 141 |
| 1427 | 44 → 59 | 89 → 72 | 1 → 1 | 51 / 41 |
| 1428 | 47 → 65 | 34 → 48 | 5 → 3 | 34 / 22 |
| 1429 | 37 → 40 | 15 → 14 | 14 → 15 | 21 / 13 |
| 1430 | 51 → 67 | 97 → 93 | 4 → 1 | 85 / 73 |

The recorded trails covered 15,053 → 16,366 distinct cells outside the valley, counted once per seed. Eight valleys reached farther. Of 708 trips, 544 went at least 24 steps from home and 410 added ground the traveller had never walked. Explorers won 948 meals along the way. There were 692 returns and 11 moves to a new bed. Two people died while away. Three were still walking at year 50.

At year 50, 536 → 548 people lived across the ten valleys. Six valleys had fewer survivors. Hunger deaths fell from 52 to 48. People spent 6.29% → 5.95% of their living hours hungry. On `1427`, the trail reached 15 steps farther while the population fell by 17. Exploration changes who stays home to raise a family, harvest a field or found another camp. These ten histories give no guarantee of a survival benefit.

**Verification.** All 370 .NET tests and 19 Node tests passed. Ten earlier histories matched `cac4f84` byte for byte. Reopening H208 reproduced the complete world and 2,855 incidents. At widths of 390 and 1,280 pixels the observer revisited Mara's turn and departure, then returned to H208 without changing the world.

#### Two votes across the sea

**[From the valley to the sea](TECHNICAL.md#from-the-valley-to-the-sea) · `6331d8e` and `67cccd4` · `frontier-58`.** Thirty founders, renewing resources, no external inputs or new ages. On seed `1430`, Lio and Rae share a single bed and a single source of food on the salt shore at `(1048, 7)`. At H15614 they agree to try a crossing. They leave one portion behind.

| Hour | What happened |
|---:|---|
| 15631 | They board with 96 drinks apiece. |
| 15750 | Lio and Rae are at `(1429, 7)` with 89 drinks each. |
| 15978 | After 1,108 water cells and 21 shared catches, they land at `(2157, 7)`. |
| 15979–15981 | Lio digs a well, plants seed from the old orchard and clears a bed with Rae. |
| 15983–15985 | Lio puts up the beam. Rae lays the roof. |
| 16004–16006 | The orchard produces two portions. One goes into storage. The council votes 1–1. The contributor has first claim. |

By H16010 they also have a goat. The crossing took longer than establishing a government.

**The other side of the ledger.** The first port had no residents at year 50. Kira's crew had made landfall and returned to the launch at H27195. By year 100 four crews had made landfall, two ports had been founded, one was inhabited and one birth had occurred in a port. On `1421` nobody attempted a crewed passage in the same century.

| Seed | Rules | Year | Living | Inhabited camps | Beside salt water | Furthest land reached | Furthest inhabited camp | Hunger deaths |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 1421 | 52 | 50 | 94 | 29 | 0 | 65 | 50 | 3 |
| 1421 | 58 | 50 | 87 | 41 | 3 | 1,771 | 1,665 | 3 |
| 1421 | 58 | 100 | 298 | 131 | 13 | 1,771 | 1,695 | 7 |
| 1430 | 52 | 50 | 93 | 22 | 0 | 67 | 28 | 1 |
| 1430 | 58 | 50 | 109 | 47 | 3 | 2,171 | 1,957 | 0 |
| 1430 | 58 | 100 | 362 | 152 | 8 | 2,315 | 2,132 | 9 |

Distances are grid steps from the valley boundary. A few faraway homes can extend the frontier while most of the land between them remains empty. On `1421`, the shortest walk from the valley to salt water is 916 steps. Local wells let travellers cross dry country. At H2400 Dev has a new plot beside Wren's bed, 150 columns west of the previous plot. At H3243 Sol learns the hundred steps Una walked. At H3579 Bela teaches Uma the rule of a different camp, from a vote taken at H627.

Back on the original shore of `1430`, at H61687, Indra 7 asks for the last portion. Kit 3 upholds the vote of H59271 and turns the newcomer away. Kit sees three other people and two portions. The keeper starts looking for somewhere else to live.

No long-distance exchange succeeded in either hundred-year run. In a controlled market with two staffed camps, a traveller dried a spare portion, walked 26 steps, paid for a pole and walked the same route home. A seller with only one pole refused. A reliable trading network and the settlement of an entire continent remain open questions.

**Longer runs.** At year 200 on `1422`, 196 people lived in a world with 68 inhabited camps. No caravan had reached a salt shore. On `1426` five people were alive at year 100 and none at year 150. The census continued through year 500 without founding a new age.

**Cost and verification.** Retaining the full journal exhausted a 4 GiB heap on the 500-year attempt with `1422`. The census now counts events one hour at a time. On `1430` it completed 25 years under a 96 MiB heap limit that the earlier runner exhausted. Every one of 312,971 incidents matched a full journal through H16010. The regular host still retains its history. The growing `1422` run has been verified through 200 years with the revised census.

All 411 .NET and 30 observer tests passed. Eleven earlier histories matched `32cc043` byte for byte. Reopening H400 on `1421` reproduced the active caravan and all 5,506 incidents. The observer at 390 and 1,280 pixels followed Lio and Rae at sea, revisited their decision to leave and returned to the paused hour. A separate run through H16010 reproduced the port, the first harvest and the tied vote.

#### The first hundred and the first 250

**[A village at the river mouth](TECHNICAL.md#a-village-at-the-river-mouth) · `frontier-59`.** On seed `1551`, ten people wake up beside salt water. Another 240 have plots along the river. Everyone knows a drinking bank. The last founder to get a drink does so at hour 37. Everyone has eaten by hour 77. Two people still die of hunger before the year ends.

| Seed | Founders | Home span (cells) | Births | Hunger deaths | Living at year 1 |
|---|---:|---:|---:|---:|---:|
| 1667 | 100 | 49 × 51 | 64 | 0 | 164 |
| 1432 | 203 | 70 × 39 | 123 | 0 | 326 |
| 1551 | 250 | 73 × 46 | 144 | 2 | 392 |

On `1667`, the council at `(-26822, 1086)` voted to share the last portion at hour 88. At hour 2819, under a different roof, Cai Pike taught that rule to Fen. The lesson travelled two steps east and eleven south.

**Stress check.** The survey placed villages on seeds 0–511 and 2,147,483,647. Three separate Release runs advanced 672 hours each with regrowth, recorded history and a snapshot every hour. On this machine the 100-, 203- and 250-founder runs averaged 4.8, 7.1 and 7.4 ms per hour, with peak working sets of 121, 145 and 163 MiB. Those timings exclude initial generation, disk writes and rendering. At year one on `1551`, the recent observer snapshot alone was about 1.76 MB of JSON. The phone-sized browser check covered zoom, Follow and returning to the original homes.

**Crowded maps.** On `1551` at H672, the observer showed 392 living people. On this PC, three cold starts in Chrome at 390 × 844 pixels took a median of 1.86 seconds to enable the clock. Sharing the 32 distinct walking sheets and reusing fruit artwork brought that to 1.06 seconds with compressed updates. Each run spread and pinched twice between Region and Person. The median of the longest touch dispatches fell from 100 to 54 ms. Typical dispatches remained around 10 ms. These measurements use phone emulation on a desktop.

The same 1,761,105-byte update took 366,383 bytes with gzip and 439,481 with Brotli. An unchanged hour and clock now need only a reply with no body. Both the decoded update and the full journal matched the earlier build byte for byte.

#### Two steps to market

**[A resident on the road](TECHNICAL.md#a-resident-on-the-road) · `frontier-60`.** On `1432` Rae Briar saw a resident at hour 147. She drew her map at H166 and taught it to Rae Reed at H171. Rae Reed taught it again the next hour. Both pupils still date the sighting to H147.

At H872 Bela Cove packed a pear to visit a camp she had seen at H407. Her map ran for 101 steps. The camp was two steps away. She gathered and dried four more portions on the way, found no bargain at H886 and was back at H891. On `1667` Ana Pike walked 16 steps to Gwen Reed’s camp. Gwen had a spare pole. The food store was full.

Three years each on `1432`, `1551` and `1667` produced no completed caravan exchange. The maps explain why a person might set out. A regular market remains unverified.

#### An hour before the offer

**[An hour at the market](TECHNICAL.md#an-hour-at-the-market) · `frontier-61`.** On `2172`, Kira Reed walked 104 steps to a roof where Rae Briar was asleep. At H692 Kira rested. Rae woke. At H693 they exchanged dried fruit for one of the camp’s two poles. Kira reached home with the pole at H863.

Under the previous rules Kira turned back empty-handed. In separate replays, changing only the wait or only the caregiver rule still produced a missed visit. With both changes, Rae spent H693 trading instead of stocking the camp. She fed Uma at H701 in both histories. Uma’s hunger fell from 25 to 5.

**[Trade and care census](docs/trade-care-census.jsonl).** The first four seeds were `1432`, `1551`, `1667` and `2172`. Ten further seeds (`1421`–`1430`) ran for ten years under both rules. Every run started from founding, with regrowth and no interventions. Counts are cumulative within each row.

| Seeds and duration | Rules | Departures | Missed visits | Refusals | Poles brought home | Hungry hours per 1,000 dependent hours | Dependent starvation deaths |
|---|---|---:|---:|---:|---:|---:|---:|
| First four, 3 years | 60 | 5 | 3 | 1 | 0 | 2.489 | 3 |
| First four, 3 years | 61 | 3 | 1 | 1 | 1 | 2.233 | 2 |
| All 14, 10 years | 60 | 17 | 14 | 2 | 1 | 1.716 | 37 |
| All 14, 10 years | 61 | 14 | 8 | 4 | 2 | 1.711 | 38 |

Both rules produced a sale on `1422`. Kira’s was the only additional sale and the only caregiver sale. No route brought home a second pole. One of the earlier departures was still underway at the three-year count.

The extra ten seeds recorded 33 dependent starvation deaths under each rule. The difference at ten years came from `2172`: Gale 5 survived in the new history, while Jem 6 and Clove 5 each lost a parent and later starved. Uma survived both histories. The comparison establishes one successful errand. It leaves the causes of those later deaths, the overall effect on care and the prospects for regular trade open.

#### A wage and an apprentice

**[Work for a meal](TECHNICAL.md#work-for-a-meal) · `frontier-62` through `frontier-65`.** At `(5640, -1250)` on `1551` under `--travel-rations`, Cora Reed put two portions on the shelf, at H340 and H345. Yara Reed had dried fruit before, at H326. At H348 she showed Cora how to dry the second portion and earned the first. Both spent the hour. Yara ate at H349.

At H460 Yara was away. Ana Reed supplied fruit picked at H444 and H445. Cora dried the second portion, extending its life to H781, and ate the first at H461. Her hunger fell from 22 to zero. The journal links the two portions, the job and the lesson. On `1422` Esme Hill earned a meal at H418 on the strength of Jori Hill's lesson at H358. She had no independent practice in provisioning.

**When the work disappears.** On `1551` under `--livelihoods`, Bram Pike earned a meal at H116. At H157 the shelf could no longer pay him. He competed for the last pear and lost. He got a portion at H160 and fed Brin at H161. In a more severe comparison, run the same `--travel-rations` village with regrowth off. Ana, Cora and Yara ran out of food within reach. They died at H178, H196 and H213. The H348 lesson never took place.

**Four villages, two years each.** Regrowth on, no interventions or new ages. A successor is a pupil who later earns a meal doing the work. The worker can still farm, travel and raise children.

| Seed | Paid jobs | Workers | Lessons | Successors |
|---|---:|---:|---:|---:|
| 1422 | 239 | 94 | 18 | 14 |
| 1551 | 443 | 127 | 33 | 21 |
| 1667 | 151 | 44 | 7 | 5 |
| 2172 | 331 | 83 | 15 | 10 |

All 1,164 wages were eaten the following hour. Of 73 apprentices, 50 later did paid work. These are agreements paid in food from a shared store. The study leaves open how far households can support full-time occupations, transferable debts or a common currency.

#### A third for a neighbor

On `2172` under rules 60 and 61, three children lost their caregivers to hunger. Gale 5, Jem 6 and Clove 5 spent a combined 495 hours without care. Nobody met the conditions for adoption within one step. An adult was in reach throughout Jem's 194 hours alone. In 187 of them, at least one otherwise available adult already cared for a child.

`--neighbor-meals` (`frontier-63`) lets a resident who has won a camp meal offer a third without taking on a second dependent. On `1429`, Oren Reed set aside a third at H730. At H731 Indra's hunger fell from 74 to 54. Oren still cared for Eira. Tavi Pike took Indra in at H736. Reopening at the reservation reproduced the handoff. Tavi also adopted Indra under the preceding rules. This case establishes a meal between caregivers; it cannot establish a life saved.

#### A return to market

On `1422` under `frontier-61`, Bram Pike filled his woodpile at H495. By the time repairs freed space he had a child to care for. On `2172`, Kira's camp fell to ruin at H706 while she was away. She arrived at H863 with a pole and eventually supplied her original home. The census now separates a return carrying timber from a deposit at the original camp.

Under `--return-markets` (`frontier-64`), a purchase gives its buyer a dated reason to return when the woodpile has room again. In the controlled two-camp replay, roof repairs created demand and the seller replaced the spare. The buyer purchased at H411 and H773 and stocked the poles at H420 and H782. With an empty woodpile the buyer still made the walk and found no poles at H773.

Under `--travel-rations`, a household leaving camp can pack a dried portion more than a day after harvest. In the two-camp test the traveler takes a portion picked at H350 and dried at H352. It still expires at H686. If the farmer is awake and plants the seeds first, one portion remains and the traveler stays.

**A lesson that cost a step.** During development on `1667`, Fennel 5 stopped for a road lesson at H11489 while Jori Cove kept walking. Fennel caught up the next hour without recording the intervening cell. The missing step broke the walk home at independence, H11930. Starting with `frontier-62`, the caregiver must be the one teaching a dependent the road. Both spend that hour together. The corrected `frontier-65` run completed 30 years with 355 living people, 270 births and 176 inhabited camps.

**Ten years on the same 14 seeds as the trade and care census**, now under `frontier-65`: 16 departures, 11 missed visits, four refusals and one pole stored at home. No route repeated. No child received a neighbor meal in this sample. Dependents were hungry for 18,339 of 13,021,345 hours and 29 died of hunger. The rules change several decisions at once. The comparison cannot attribute the difference to a single rule. Regular long-distance markets remain unverified.

#### Phase 4 exit evidence

**Builds.** Population updates `489dc2f`, live journal `291b535`, livelihoods `c9d56f2`, neighbor meals `a13e25b`, return markets `be4510c`, travel rations `3bfa585`, census `584bf02`, road lessons `a3ec225`. [Replay the jobs and run the studies](TECHNICAL.md#work-for-a-meal).

**Verification.** The Release build, 482 .NET tests and 39 observer tests passed. Nine earlier headless snapshots matched the prior build, including their journals. The live observer at H461 linked Cora to the H348 lesson and both portions. Revisiting H348 showed zero independent jobs for Cora. The paused world was identical on return.

**Generations.** On `1422` under `frontier-58`, Iris 4 had Gale 5 at `(-305, 262)` at H75264. Gale had Fen 7 there at H88945. Fen turned eighteen at H101041 as the camp's sole resident. There had been a 1,436-hour vacancy before Gale returned. By year 151 there were 93 living residents, none of the original 30 founders, across 34 camps. Six people reached adulthood based at a camp where both they and their parent were born. On `1426`, 23 births and 53 deaths left nobody alive. Neither run started a new age.

**Scale.** Seed `1422`, `frontier-46`, one headless day, median of three Release runs after warm-up with tiered compilation off and `DOTNET_PROCESSOR_COUNT=2`. The two larger villages are synthetic. In [the paired measurements](TECHNICAL.md#measure-population-scale) of `a4a04b6` and `3bfa585`, the complete snapshots and ordered journals matched at all three sizes.

| Population | Before | After | Incidents |
|---|---:|---:|---:|
| 30 founders | 3.0 ms | 3.6 ms | 380 |
| 1,000 dense | 111.7 ms | 85.8 ms | 10,105 |
| 5,000 dense | 762.7 ms | 526.3 ms | 49,387 |

The 30-person median rose by 0.6 ms. The three new runs ranged from 1.9 to 3.9 ms. At 5,000 people, allocations on the simulation thread fell from 324 to 268 MB. In the separate growing census, seed `1422` reached 2,997 living people at year 350. Of 1,181 inhabited camps, 30 had remained occupied for twenty consecutive years. That study uses `frontier-58` and discards each hour's journal after counting. The cost of a 5,000-person city with a complete save over generations remains unknown.

**Live journal.** On `1551`, `frontier-61`, H2041–2208, the observer prepared 168 updates in 31.30 ms total, down from 9,939.25 ms. Each update contains up to six recent incidents per person. At the end there were 438 living people and 539,714 incidents. Every ordered history and the serialized snapshots matched. This measures only the assembly of recent entries. The first view still reads the journal; simulation, saving, rendering and network time are separate.

### 5 · Technology and industry

**Question:** Can one person's solution change how a town makes a living?

A roof, a spare pole and an hour of somebody's time can change how much fruit survives a journey. Follow the pole back to the tree and the fruit forward to its last use. If the roof and the rack both need replacing, who gets the wood?

**Exit:** follow a working invention from a practical problem through reproduction by a second maker. Show its effect on another trade and what happens when a supplier or the last practitioner disappears. The drying rack is our first case. The longer program below continues across [cities and nations](#6--cities-and-nations) and [science](#7--enlightenment-and-science).

**How to read the sequence.** The numbers identify work we can build and verify. Inhabitants choose their own order through local needs, resources, experiments and contact. A town can learn a method badly, discover an alternative or lose it. People can agree on a border before they can make steel. A valley with good water power might pass over coal entirely. Each example asks what we could observe in a possible history.

[5A · Invention, materials and production](#5a--invention-materials-and-production) · [5B · Transport, energy and industry](#5b--transport-energy-and-industry) · [5C · Communication and advanced technology](#5c--communication-and-advanced-technology) · [Environmental consequences](#environmental-consequences) · [Reaching orbit](#reaching-orbit)

#### Two portions on one pole

**[Watch the drying rack](TECHNICAL.md#two-portions-on-one-pole) · `frontier-66`.** On seed `2201`, Bela Cove stocked fruit at H272 and H273. At H274 she helped Bram Briar brace a spare pole under the roof at `(15580, 4142)`. At a different camp, `(15574, 4146)`, she stored two poles herself. She used the second at H763 to build a rack with Ana Briar. The first stayed in the woodpile until Bela repaired the roof at H986.

At H942 Bela took one portion as pay and dried two more. Ana had picked them at H935 and H937. They kept their separate expiry hours, H1271 and H1273. Bela ate her wage at H943. In a replay with only the roof pole left at H762, Bela kept it and Ana had no lesson.

On `2175`, Ari Briar split a pole at H391. Yara Briar supplied another at H444. Ari braced it at H461 and Yara used it at H534. It cracked after the second double load at H1341. The camp needed another pole; Ari still knew the method.

#### Where the second portion went

**5.1 and 5.2 demonstrated · `95071b5` · `frontier-66`.** Follow every second portion from a double load in the first ten years (through H6720) of the two rack histories. Match the worker's batch to the gatherer, camp and harvest hour. Follow wages and travel rations through consumption, and check the child's receipt after a shared meal. Count each portion once.

| Seed | Eaten at camp | Eaten on a journey | Fed to goats | Sown | Spoiled | Total |
|---|---:|---:|---:|---:|---:|---:|
| `2201` | 14 | 3 | 6 | 2 | 1 | 26 |
| `2175` | 4 | 0 | 6 | 0 | 4 | 14 |

People ate 21 portions. Twenty would already have spoiled if left fresh. Four camp meals came as pay for later work. Children received a third at nine meals. Three portions aged out and two were lost when roofs failed. Restoring the worlds reproduced 950,915 events through H6779 on `2201` and 713,305 through H6720 on `2175`.

A longer shelf life can change **which meal** a person eats. On `2201`, Ana fed the H937 pear to a goat at H1268, five hours before expiry. Remove only the rack after H941 and she feeds it to a goat at H954. In a second comparison, Vale Briar dried Hale Hill's H4082 fruit at H4102 and shared it with Uma 6 at H4369. Remove the rack after H4101 and Uma eats three hours earlier. At H4369 her hunger is 9 in both histories. Counting preserved portions alone cannot tell us how much hunger the rack prevented.

#### Both poles went to the roof

**5.3 · [Replay the missing delivery](TECHNICAL.md#the-missing-roof-pole) · `9b33bb8` · `frontier-66`.** When Ari's rack cracked at H1341 on `2175`, the woodpile at `(29198, 627)` was full. Yara had cut two stems at H674 and H777 and stocked them at H692 and H794. The last double load left two dried portions. Only one fresh pear arrived before Ari renewed the roof at H1356. By the time there were two fresh portions to dry, the remaining pole was reserved for the roof. Yara used it at H2004.

Both residents cared for children, which kept them from setting out for spares while the roof held. When it failed at H2676 they went looking for wood. Yara cut a regrown stem at `(29192, 628)` at H3546. The first new pole went straight onto the bare frame at H3559.

| At this camp through H6720 | Yara delivers | Pole lost just before unloading |
|---|---:|---:|
| First roof restored | Yara H3560 | Ari H3771 |
| First hand drying after H3558 | Ari H3722 | Yara H3810 |
| First departure seeking a home after H3558 | Yara H3573 | Ari H3784 |
| Camp meals including wages, H3559–6720 | 46 | 27 |
| Hand-dried batches, H1342–6720 | 18 | 17 |
| Replacement racks / double loads, H1342–6720 | 0 / 0 | 0 / 0 |

At H3608 Ari ate a stored pear. Without the delivery, Ari was still looking for food at 40 hunger, picked a pear at H3612 and shared it with Fen 2. In both histories people ate three of the portions dried by hand after H3558. The meal counts include the consequences of shelter, travel and stocking. They cannot tell us how much hunger a replacement rack would have prevented.

#### The brace Kira copied

**5.4 · [Watch Kira](TECHNICAL.md#the-brace-kira-copied) · `ce8a2f3` and `0915feb` · `frontier-67`.** On `2190`, Dara Brook built a rack at H186. Kira Brook was alone at the bed at H283. She spent the hour tracing the brace instead of picking a pear. At a different camp at H687, she used a pole Mara Hill had delivered at H371 and showed Lio Brook how to brace it. Ena Hill dried two portions on Kira's rack at H963. The original camp fell to ruin at H1283. Kira's copy broke after its second double load at H1488.

Remove only Dara's rack after H282 and Kira picks the pear. She learns directly from Dara at H332 when they build another rack together. Kira has built none of her own by H1488 in that history. The surviving object let her learn during the maker's absence. Dara returned, so this case leaves permanent loss of the craft open.

The browser links returned to Kira's study, her build and Dara's original. Back at H1488, the world and all 226,352 events matched the headless run.

#### The pear and the goat

**5.5 · [Follow Rae's pot](TECHNICAL.md#the-pear-and-the-goat) · `b67fd26` and `593f5bc` · `frontier-68`.** On seed `2326`, Wren Pike stored a pear at H439. Una Pike brought a second pole from `(15086, -7631)` at H441. At their camp `(15091, -7631)`, Rae Pike shaped bank clay at H442, let it dry for an hour and burned Una's pole to fire the pot at H444. The first pole stayed in the woodpile. At H445 Rae sealed the pear. Its deadline moved from H487 to H775.

At H638 the shelf was empty. Wren applied a vote taken at H30 and released the last portion. Rae broke the pot, ate two thirds and gave the rest to Alba 3 at H639. Alba's hunger fell from 26 to 6.

**The same winter, H504–671.** Remove only the empty fired pot after H444. The fuel is already gone. Follow Rae and the child in her care in both histories:

| Rae's meal | With the pot | Without the pot |
|---|---|---|
| H518 and H558 | Stored pears | Stored pears |
| H598 | Wren's dried pear from H312 | Goat milk |
| H638 | Wren's sealed pear from H439 | Goat milk |

Alba received a third at H519, H599 and H639 in both histories. By winter's end Rae's hunger was 33 and Alba's was 17 in both. The pot changed which foods they used. The goats had two fewer appointments.

At another camp, Tavi Cove sealed fruit at H102. It spoiled unopened at H420. The observer followed the fuel, the vote and the meal; reopening at H671 reproduced the full state and all 71,328 events.

#### The potter's wage

**5.6 · [Follow the work](TECHNICAL.md#the-potters-wage) · `frontier-69` · seed `2326`.** Tavi Cove's first pot cracked unopened at H420. Six hours later Tavi levelled a bench under the roof at `(15088, -7628)` and dug a pit beside it. At H427 Tavi brought clay from `(15089, -7628)`. Shaping the next pot at H428 earned a dried pear Mara Cove had stocked at H345. Tavi ate it at H429. Hunger fell from 26 to 0.

Tavi fired the pot at H436, sealed a different pear at H437 and broke it open at H627. That fruit would have spoiled at H478. The workshop was still there after the meal.

**Who feeds the potter?** Start just after the clay arrives. Remove only Mara's portion and Esme Pike's pear pays the wage at the same hour. The shelf runs shorter and the firing waits until H446. Remove both contributions and Tavi's own pear stays on the shelf at H428. The clay stays on the bench.

On `1667`, Kira Cove opened a workshop at H2143 and delivered clay at H2819. Ari Cove used it at H3165 and ate Kira's fruit at H3166. The next hour Ari used the spare pole to build a drying rack. The unfired pot had competition.

#### 5A · Invention, materials and production

#### The beam that stayed

**[Staged deterioration](TECHNICAL.md#after-the-roof-wears-out) · `frontier-105`.** Vale Cove laid a roof at hour 83 on seed `1667`. The covering wore out at 755. The mud walls lasted until 2112 and the frame until 2784. At the same address, two pieces of timber remained under the stones. On seed `63460485`, Nell Brook’s roof wore out at 721. Cai Briar put a new covering on the beam at 722.

#### One pole short

**[Reclamation expeditions](TECHNICAL.md#one-pole-short) · `frontier-106`.** On seed `2330`, Sela Brook inspected the rubble at `(22883, -1530)`. Three pieces of timber lay under the stones. After two failed trips, Sela left at hour 774, cut a stem at 779 and came back with it at 784. Clearing took hour 785. Delivering the pole took 786. At 794 the same site had a roof. Under `frontier-105` the timber was still buried.

**After ten years.** Each cell compares `frontier-104` → `105` → `106`. Count a camp once if at least one living person calls it home. A roof can shelter several residents. Count every camp with timber under the stones, including abandoned ones. The four seeds include two selected because someone completed a rebuilding trip.

| Seed | Occupied camps with a roof | Sites with debris |
|---|---:|---:|
| 1667 | 32 → 29 → 25 | 69 → 57 → 55 |
| 63460485 | 36 → 43 → 33 | 135 → 89 → 99 |
| 2330 | 51 → 51 → 62 | 169 → 138 → 131 |
| 2338 | 39 → 43 → 42 | 88 → 67 → 63 |

Staged deterioration alone reduced debris on all four seeds. Roof counts varied. At year 20 on `63460485`, 95 → 114 → 126 occupied camps had roofs, with 273 → 218 → 190 sites holding debris. Of 38 searches for the missing pole, 37 ended in abandonment. Esme Brook set out at 8708, cleared the site at 8735 and roofed it at 8740. Most clearances still use local materials. A change in the number of roofs across divergent histories cannot be attributed to that one trip.

#### What the household kept

[Reproduce the comparison](TECHNICAL.md#from-the-household-pit-to-a-smelter). At H22262 on `frontier-101`, Mina Briar had two portions of fruit, both her own. She could shape another pot. The workshop check required someone else's contribution, even to dig the pit.

The same founders under `frontier-104` had different lives. Sol Briar fired a pot at H14932 and kept the pit two hours later. Una Briar closed a house at H18036 using a brace from H17952. Fen Cove dug rock at H34692 and fitted a draft channel at H34695. The fuel came much later. At H34782 a bead cooled in the ashes. At H35216 Fen made a field blade.

| Seed | Through hour | Rules | Workshops opened | Kilns lined | Smelters fitted | Copper beads made | Houses enclosed |
|---|---:|---|---:|---:|---:|---:|---:|
| 11608202 | 49300 | frontier-101 | 0 | 0 | 0 | 0 | 0 |
| 11608202 | 49300 | frontier-104 | 15 | 14 | 1 | 3 | 19 |
| 2326 | 13440 | frontier-101 | 0 | 0 | 0 | 0 | 0 |
| 2326 | 13440 | frontier-104 | 1 | 1 | 1 | 0 | 4 |
| 1667 | 13440 | frontier-101 | 0 | 0 | 0 | 0 | 0 |
| 1667 | 13440 | frontier-104 | 5 | 5 | 2 | 0 | 5 |

These are completed actions over each history. A workshop can fall to ruin. On `2326`, Ana Reed helped Nell Reed line a pit at H4364, learned to light shavings and later dug rock. On `11608202`, the journal recorded 75 winter hearth lightings by friction and no helper learning that technique. The settlements can lose a skill with the last person who practiced it.

At H49300 the fitted smelter was gone. Five kilns still stood and one living resident had made copper. Seed `11608202` had 253 living people out of 449 recorded under the earlier rules and 200 out of 389 under the new rules. The [paired census](docs/craft-survival.md) found 60 fewer births, 15 fewer hunger deaths and eight more deaths from old age. Roof renewals fell from 29.38 to 23.56 per 100 occupied camp bed-years. The population difference varied by seed and year.

**An hour at the wall.** On `65795824`, Bela Cove helped vote Cora Pike into office at H29 on `frontier-103`. On `frontier-104`, Bela packed mud walls at H27 and was asleep during the vote. At another camp, Wren Pike still taught Una Pike the outcome of the H118 vote at H136 in both histories.

#### The bead and the unfired pot

**5.7 · Prospecting, mining and metallurgy · [Follow the firing](TECHNICAL.md#the-bead-and-the-unfired-pot) · `frontier-71` · seed `2326`.** Quin Pike examined a green streak at `(15086, -7619)` at H962. Quin returned at H969, dug one load at H970, walked it home at H971 and delivered it at H972. Cora Briar had fired a pot at H150. At H973 she tried the rock in the workshop pit and found a copper bead in the ashes.

Quin had cut the tree at `(15079, -7614)` at H944 and stored the pole at H957. The roof kept its own pole. Cora’s clay pot, shaped at H961, was still unfired at H976. Remove only the waiting rock after H972 and she fires that pot at H976 with the same pole.

**What did the color tell them?** In paired trials the grade alone changed. The histories agreed through delivery. Both firings cost an hour, one load and the spare pole. The poorer rock yielded no bead. At a second workshop, Mara Cove found no metal at H1344 after carrying her own load four steps home. Her journal leads back to the streak at H1172 and the tree cut at H1274.

**Who can repeat it?** Cora taught Quin at H978 and Dina Briar at H1085. Each lesson took an hour from both people. Dina used the second load Quin had delivered at H977 and a fresh pole stored at H1253. She made a bead herself at H1254. At H1262 Quin spent an hour discovering the outcrop was exhausted.

**Replay.** Reopening with rock still in hand at H971 and after Dina’s lesson at H1085 reproduced the uninterrupted state and ordered incidents through H1344. Tavi’s wage and pot on this seed still match `frontier-70` through H437, before the first sighting. On `1667`, a passerby stopped at H385. Kit learned the same vote from Jori Pike at H3089 under the new rules and H3874 under `frontier-70`.

**Cost.** [Matched 24-hour study](TECHNICAL.md#the-bead-and-the-unfired-pot), H1343–1366, 213 living residents and 136 camps. Each column reports the median of five Release trials per synthetic case, with two logical processors and tiered compilation disabled. The final snapshot and incident order matched the warm-up in each case.

| Busy pits | Deliveries | Smelts | 24 hours | 95th percentile tick | Bytes allocated |
|---:|---:|---:|---:|---:|---:|
| 0 | 0 | 0 | 43.5 ms | 2.458 ms | 29,148,936 |
| 1 | 1 | 1 | 42.2 ms | 2.324 ms | 29,123,256 |
| 2 | 2 | 2 | 42.8 ms | 2.419 ms | 29,119,472 |

The small timing differences are within run-to-run variation. These measurements cover simulation work only. A bead has no use as a tool under `frontier-71`.

#### The third portion

**5.8 · Durable tools · [Inspect the harvest](TECHNICAL.md#the-third-portion) · `frontier-72` · seed `2326`.** At H1444 Cora Briar spent one hour hammering the bead Dina made at H1254. Quin Pike used the edge at H1447. Three portions ripened at H1467, compared with two when the beads were removed after sowing. Cora ate one and Quin ate one. The extra portion spoiled at H1515.

**Wear and repair.** Quin dulled the edge on a second row at H1519. Cora spent H1634 restoring it. The same blade cut again at H1637. In a controlled comparison, giving the maker prior instruction changed the edge from two rows to four before repair. The first three rows then needed no repair hour.

**Did anyone eat better?** Kira Reed used the repaired blade at H2777. Quin, Kira and Cora picked food at H2799, H2804 and H2815. With only the edge dulled just before Kira tended the row, Quin and Kira picked the two portions. Cora got no third portion from that row. Kira thinned another row at H3154. Frost took it at H3192.

**Cost.** Three measured Release runs per case, two logical processors, tiered compilation off, H1444–1467, 212 living residents. The median day took 28.4 ms by hand and 26.9 ms with the blade. Both allocated about 29.5 MB. Each case matched its warm-up including incident order. The timings cover the simulation alone and do not establish a speed advantage.

#### One more step in the snow

**5.9 · Textiles · [Follow the cloak](TECHNICAL.md#one-more-step-in-the-snow) · `59c84d9` · `frontier-73` · seed `2326`.** Ari Pike cut reeds at `(15088, -7627)` at H504 and wove them into a padded cloak at H505. Snow arrived at H528. By H543 Ari was searching for timber with fatigue 22.

At H544 the cloak kept fatigue to 23. Ari walked north to `(15084, -7616)`. In a second run with only the cloak removed after H543, fatigue reached 24 and Ari turned east for a rest. The padding wore through at H551. The comparison shows one extra step of searching. It does not establish that anyone brought home more timber.

#### The pane that outlived three roofs

**5.10 · Construction materials · [Inspect the windbreak](TECHNICAL.md#the-pane-that-outlived-three-roofs) · `frontier-74` · seed `2326`.** At `(15088, -7628)` Tavi Cove fired bricks at H556, ground cement at H557 and poured concrete at H558. Esme Pike built the wall at H582. Tavi cast glass at H694 and Esme fitted it at H706. After one hour of sleep Esme’s fatigue fell from 23 to 7. With only the seal removed it fell to 11.

Mara resealed the pane at H716, an hour after the first roof renewal. At H1363 Tavi used a pole stored at H784 to renew it again. Withhold that pole and the roof falls at H1387, smashing the pane and spoiling three portions. With the pole, the roof was renewed again at H2011 and the pane lasted until H2683. The brickwork and workshop survived.

#### Back on the old foundations

**Reclamation · [Inspect the rebuilt bed](TECHNICAL.md#back-on-the-old-foundations) · `frontier-78` · seed `2339`.** Quin Pike raised a beam at H122. The camp fell to ruin at H170. At H203 Quin spent an hour clearing three pieces of timber from under the stones. One loose branch remained. Una Pike stood two posts, Quin laid a new beam and the same address had a roof at H211. Under the previous rules the site had one post at that hour. The frame at `(-30949, -5710)` still lay in ruins at H505.

At H270 Wren Reed moved under Tavi Reed’s old roof. Ana Reed faced a different job. Bram Reed died at H733 and Ana claimed his plot at H1986. She took down the weathered frame at H1987 and reused its two pieces for a post and beam by H1991. There was nothing left for the roof.

**Land use.** By H1600 on `2573` the earlier rules had 99 births, 98 new home sites and one reused plot. The new rules had 106 births, 102 new sites and four reused plots. More plots found another household, but the village also grew and used more land overall. Camp clearances are separate: there were 53, some at the same address.

**Cost.** Over H191–214 the village took 54.7 ms with 295 living residents under `frontier-77` and 55.8 ms with 294 under `frontier-78`, including two clearances. Medians of three Release runs after warm-up, two logical processors, tiered compilation off, with other checks running. Repeat with `work 3 frontier-78 2339 190 ClearedRuin 2` and use `frontier-77` with count `0` for the control.

#### The last measure downstream

**5.11 · Irrigation · [Follow the water](TECHNICAL.md#the-last-measure-downstream) · `frontier-75` · seed `2326`.** Tavi Briar dug at H77 and opened the bank at H78. Water reached Tavi and Mara’s rows at H84. At H96 each had three ripe portions instead of two. All six spoiled. In summer, Cora Briar drew the last measure at H228. Cora’s row yielded three and Ari Pike’s two. Closing only Cora’s intake reversed the result.

On `1430` one measure soaked into the sand at H1044 and the other reached Zev Cove’s row. Zev picked a portion at H1065, Tavi Cove picked the second at H1068 and Zev ate the third at H1105.

#### Three generations of seed

**5.12 · Crop selection · [Follow the seed](TECHNICAL.md#three-generations-of-seed) · `frontier-76`.** On `2339` Tavi Cove gave up one edible portion at H336. Yara Cove planted it at H354 without touching the reserve. Three portions ripened at H378. Tavi ate one at H382.

On `1430` Una Cove saved paired fruit at H288. The selected, irrigated row yielded four portions at H313. The next row also yielded four: Una had learned to space the plants, and the canal went unfinished. A third selected row received water at H444 and yielded five at H457. Three were still on the row when frost arrived at H504. On `2325` the same frost took Sela Ash’s unplanted seed.

#### A pear for the pack goat

**5.13 · Livestock and animal power · [Follow the load](TECHNICAL.md#a-pear-for-the-pack-goat) · `frontier-77`.** On `2326` two goats were caught at H29 and H98. A kid arrived at H170. Bram Brook fed the herd at H190 and took the buck to the pear tree at H192. The pair brought back two portions in one trip, leaving two on the tree. By hand Bram brought back one. At H208 Bram fed the herd the pear the buck had carried home.

On `1430` another claim left Ari Reed only two portions at H135. The goat ate its work ration and carried nothing. On `1667` Dara Cove found no browse at H938 and brought back one portion by hand.

#### The year of the clover

**5.14 · Soil and fertility · [Inspect the soil](TECHNICAL.md#the-year-of-the-clover) · `frontier-79` · seed `2339`.** Two crops ripened at `(-30918, -5704)` at H51 and H128. Bram Pike sowed on thin ground at H186. The row could yield one portion. Raising only the soil rating from one to two before he sowed restored the second portion. That first attempt went untended and failed at H204. The next ripened at H231 with a single portion, exhausting the plot.

Three households restored their ground in different ways:

- Quin Brook’s row cleared at H105. Three days without another crop restored a point at H177.
- Quin Marsh fed the goats at H175. Sela Ash spread the manure at H194. That batch was spent.
- Nell Hill had three portions in reserve. She used one measure of local forage for a clover crop at H207. Yara Marsh dug it in at H231. Fertility rose from one to three. Nell sowed food at H232, irrigation reached it at H252 and three portions ripened at H256. Zev Marsh ate one at H267.

By H505 residents had planted 32 clover crops and dug in 24. Winter frost took the other eight. The same world also saw [Quin and Una rebuild](#back-on-the-old-foundations) at H211. The observer, headless replay and reopened weekly save agreed on all 104,400 incidents at H505. The reopened world matched again at H529.

**Cost.** H206–229, 304 living residents. The median day took 62.1 ms under `frontier-78` and 55.3 ms under `frontier-79` with two clover sowings. Three measured Release runs after warm-up, two logical processors, tiered compilation off. Other checks ran concurrently; the difference does not establish a speedup.

#### Who ate the harvest?

On `2339`, follow [Nell Hill’s clover](TECHNICAL.md#the-year-of-the-clover) through H304. Nell spent a portion from the shelf at H232, tended the row at H236 and spent two hours digging and opening a canal. Three portions ripened at H256. Nell took food from the shelf at H258. Rae Marsh did the same at H264 and set aside a third for Fen 2.

Zev Marsh had seen a whole crop spoil at H124. At H267 he picked from Nell’s row first. The other two portions spoiled at H304, just before Ari and Rae each took a portion from the shelf that same hour.

**[Paired crop study](TECHNICAL.md#paired-crop-study) · `ccf9a07` · `frontier-79`.** We ran [seeds 9001–9010](docs/agriculture-census.jsonl) twice each for 40 years. The second run withheld only the ability to sow rows. Both groups started with the same 1,743 founders. People launched boats and planted orchards in all 20 histories.

| Across ten worlds | With rows | Without rows |
|---|---:|---:|
| Living at year 16 | 4,217 | 4,207 |
| Hungry hours through year 16 | 3.012% | 3.018% |
| Living at year 40 | 7,594 | 7,607 |
| Births to parents born during the run | 3,432 | 3,401 |
| Deaths from hunger | 406 | 372 |
| Hungry hours through year 40 | 2.815% | 2.864% |
| Hours seeking and picking fruit per 1,000 person-hours | 37.59 | 38.12 |
| Hours of field work per 1,000 person-hours | 1.41 | 0 |
| Portions eaten from founding groves / wild patches / planted orchards | 889,601 / 767,183 / 452,331 | 901,956 / 800,369 / 460,309 |
| Personal provisions and camp stock lost | 451,135 | 456,369 |
| Moves between camps | 92,021 | 92,005 |
| Sites occupied for at least a decade without a break | 886 | 926 |

Counts are totals through year 40 unless marked. Rates average the ten worlds equally. With rows, people spent less time hungry in six pairs. Three worlds ended with more residents, six with fewer and one tied. The range was 55 fewer on `9008` to 91 more on `9003`. The study shows no consistent population advantage.

**Where the food went.** Residents sowed 54,437 portions from reserves and replanted 3,038 selected portions. Of 135,656 portions that ripened, they ate 43,097 (31.8%), kept 3,937 for seed (2.9%) and lost 88,622 on the row (65.3%). In each of the ten worlds, people spent more reserve portions on sowing than they ate from their fields. Some of those reserves might have spoiled anyway. The study cannot tell us how many meals they would have provided.

**Question for 5.15:** Can someone put a ripe portion into storage before it spoils, then use it for a meal or a journey that would otherwise have cost the household more work?

**Checks.** The normal host reproduced the complete H505 snapshots from `2a856bd` on `2339` under rules 78 and 79. The H672 journal confirmed 423 ripe portions and 61 consumed, including seven shared with children. Both fourth-year censuses on `9006` matched a separate run.

#### The portion Dina earned

**5.15 · [A crop on the shelf](TECHNICAL.md#a-crop-on-the-shelf) · `1f0a67f`, `b6e57d2` · `frontier-80`.** On `2339`, Dara Brook saw her entire crop spoil at H124. Dina Briar sowed another row at H125. When two portions ripened at H149, Dara spent an hour putting one on the shelf. At H157 Dina dried a different portion for the camp and earned the portion Dara had stored. She ate it at H158. Her hunger fell to zero. Under `frontier-79`, Dina picked a pear at H150 and had hunger 22 at H158.

**Keeping time.** At another camp Pia Brook picked from a row that ripened at H138. She stored one portion at H151 and another at H152. Both were due to spoil at H186. Wren Brook dried the first at H158. The second spoiled on schedule. Pia fed the dried one to the goats at H204.

**Winter.** Dara put a portion from Dina’s H388 harvest on the shelf at H413. She dried it at H414, moving its deadline from H436 to H724. She ate it at H650. In a copy with just that portion removed after H413, Dara spent H414 picking a pear instead. She ate that pear at H650. Her hunger was zero in both histories.

**The seed Cora missed.** Cora Cove had three ripe portions. She stored one at H281 and ate another at H285. She needed two left on the row to keep paired seed. The portion on the shelf spoiled at H302. Replay from H280 with only her storage lesson withheld: Cora still eats at H285 and selects seed at H286. A seed claim has priority once the grower has tasted the crop. It can be too late by then.

**[Ten paired histories](TECHNICAL.md#a-crop-on-the-shelf) · `1552b0e` · seeds 9001–9010 · 40 years.** Both groups could sow. The ten runs under `frontier-79` reproduced every census in the [earlier study](docs/agriculture-census.jsonl) with rows enabled. The [new censuses](docs/crop-storage-census.jsonl) account for every stored crop portion, including those still held at year 40.

| Across ten worlds | Earlier rules | Learned storage |
|---|---:|---:|
| Portions ripened | 135,656 | 151,963 |
| Eaten directly from the row | 43,097 | 44,287 |
| Eaten after storage, at camp / on a journey | 0 / 0 | 4,326 / 485 |
| Lost on the row / after storage | 88,622 / 0 | 55,246 / 38,202 |
| Selected seed kept / replanted | 3,937 / 3,038 | 745 / 648 |
| Field work per 1,000 person-hours | 1.41 h | 1.99 h |
| Sites occupied continuously for a decade | 886 | 959 |
| Living at year 40 | 7,594 | 7,571 |
| Deaths from hunger | 406 | 451 |
| Share of hours hungry | 2.815% | 2.819% |

Of 51,685 stored portions, people ate 4,811, fed 3,983 to goats and sowed 4,687. They lost 38,202 and still held two. The share of ripe produce lost fell from 65.3% to 61.5% across the combined harvests. More food ripened, so **the number lost rose** from 88,622 to 93,448. These totals count the fate of each harvest, including a new harvest after resowing.

People ate more crop portions in nine pairs. All ten kept less selected seed. Hungry time fell in five worlds and rose in five. Time rates weight each world equally. These coastal starts show little change in hunger and no consistent survival gain. The rest of 5.15, including refrigeration, remains open.

**Verification.** In Chrome at widths of 1,280 and 390 pixels, the settlement journal linked the earlier loss, the stored portion, the wage, drying, a meal and a loss. The paused world matched headless replay through H650 and all 132,209 incidents. Reopening a weekly SQLite save at H169 preserved the earlier shelf and reproduced the loss at H186.

**Cost.** On `2339` at H149–172 the median of three Release runs after warm-up was 52.0 ms under `frontier-79` and 47.6 ms under `frontier-80` with five crop deposits. Each run matched its own rules’ warm-up. Other work ran concurrently, so the difference does not establish a speedup. To repeat the [scale study](TECHNICAL.md#measure-population-scale), use `work 3 frontier-79 2339 148 StoredCrop 0` and `work 3 frontier-80 2339 148 StoredCrop 5` with two logical processors and tiered compilation off.

#### Cai eats first

**5.15 · [Waiting for the grower](TECHNICAL.md#cai-eats-first) · `b98e602` · `frontier-81`.** On `2473` Cai Reed’s row ripened with three portions at H134. Under `frontier-80` Cai put one on the shelf that hour and another at H157. Lio Reed and Zev Cove ate them at H154 and H161. Cai ate the last portion at H171. Paired fruit was growing on that row, with nothing left to keep.

Under `frontier-81` the three portions stay on the row until Cai has eaten. Cai eats at H171 and keeps seed at H172. Lio replants it at H183. The new row ripens with three portions at H207, one of them from the paired seed. Bela Pike, Cai and Quin Reed eat them at H209, H211 and H227. Lio and Zev still eat at H154 and H161. Lio and Hale Reed had put pears on the shelf instead.

**What nobody can know.** One ordinary sowing in eight bears paired fruit, and it shows only once the grower eats from the row. Every row with three portions has to wait. Most of them turn out to be ordinary.

**The row nobody tasted.** On `1430` Jori Pike’s row ripened at H407. Jori never ate from it and all three portions rotted at H455. Under `frontier-80` Jori shelved one at H425. It rotted on the shelf the same hour.

**Cora’s seed.** Apply the new rule to [Cora’s row](#the-portion-dina-earned) from H280. She eats at H285 and keeps seed at H286. Cai Reed of that village replants it at H336. In a world that starts under `frontier-81`, her history differs before then and the choice never comes up.

**[Twenty paired histories](TECHNICAL.md#cai-eats-first) · `83fd2d7` · 40 years.** We chose the rule using seeds 9001–9010, then ran ten more. The first ten runs under `frontier-80` reproduced the [earlier study](docs/crop-storage-census.jsonl). The [new censuses](docs/grower-first-census.jsonl) account for every ripe portion.

| Total across ten worlds | 9001–9010, `80` → `81` | 9011–9020, `80` → `81` |
|---|---:|---:|
| Selected seed kept | 745 → 3,959 | 985 → 4,971 |
| Selected seed replanted | 648 → 3,108 | 863 → 3,884 |
| Portions ripened | 151,963 → 141,944 | 169,071 → 160,912 |
| Crop portions eaten | 49,098 → 46,177 | 57,746 → 55,662 |
| Put on the shelf | 51,685 → 25,292 | 59,496 → 29,621 |
| Lost on the row or shelf | 93,448 → 88,758 | 100,666 → 96,691 |
| Field work per 1,000 person-hours | 1.99 → 1.65 h | 1.95 → 1.68 h |
| Share of hours hungry | 2.819% → 2.769% | 3.186% → 3.084% |
| Deaths from hunger | 451 → 407 | 461 → 456 |
| Living at year 40 | 7,571 → 7,775 | 7,799 → 7,962 |
| Sites occupied continuously for a decade | 959 → 875 | 1,154 → 1,178 |

Residents kept more seed in 19 of the 20 pairs. In `9017`, with 169 people at year 40, two selections became none. Before anyone stored crops, the first ten worlds kept 3,937.

**The seed doesn’t pay for itself in meals.** People ate fewer crop portions in 15 pairs, 4.7% fewer overall. Hungry time fell in ten worlds and rose in ten. Sixteen worlds ended with more residents. Hunger did not follow the same pattern, so we can’t say why. Rates weight each world equally.

**Rules we tried and dropped.** Each ran on the first ten seeds in a throwaway build. Protecting only rows grown from selected seed kept 1,087 portions, because few lines got started. Letting the shelf have the fruit a day after ripening kept 3,149 and fed people less than waiting did.

**Next question: does a summer shelf help?** Fresh fruit lasts 48 hours on the row. Shelve it in summer and it spoils 24 hours after ripening unless somebody dries or seals it. In a trial on the first ten seeds, leaving crops off the summer shelf cut deposits by 39% and crop meals by 1%. Combining that with this rule lowered both seed and meals. Refrigeration also remains open.

**[Four fresh pairs](docs/summer-shelf.jsonl) · `frontier-81`, seeds `9021`–`9024`.** Leaving crops on the row in summer cost meals in every world by year 12 (846 → 722 in total). By year 25 **all four comparisons reversed** and the difference persisted through year 40. People ate 1,750 more portions straight from the row and 279 fewer from stores over the forty years. More fruit ripened (49,834 → 54,263), and more went to waste. Three histories recorded more hunger deaths. The improvement on `9023` alone accounts for the overall fall in deaths. Keep the existing choice while investigating what changed after year 12.

| Through year 40 | Current shelf rule | No summer deposits |
|---|---:|---:|
| Put on the shelf | 8,664 | 6,866 |
| Selected seed kept | 1,187 | 1,403 |
| Crop portions eaten | 15,317 | 16,788 |
| Lost on the row or shelf | 32,300 | 35,200 |
| Share of living hours hungry, pooled | 3.68% | 3.45% |
| Hunger deaths | 398 | 379 |
| Living | 3,169 | 3,226 |

**Repeat the comparison.** Use two disposable copies of `b3e435a` with regrowth and two logical processors. In the second copy only, return `null` at the start of `StoreCrop` in `World.CropStorage.cs` if `CurrentSeason == Season.Summer`. Run [the grower census](TECHNICAL.md#cai-eats-first) with `--grower-first --seed N --years 40` on each copy. Compare just the `frontier-81` rows. The study ran both choices in one Release executable by selecting `GrowerFirst` twice and guarding that return with a study-only flag. Meals add `eaten`, `meals` and `trailMeals`; losses add `lostRipe` and `losses`. Both arms account for every ripe and shelved portion. Separate 12-year trials matched all eight histories at years 4, 8 and 12. Controls on `9011` and `9012` matched the published grower census at years 4 and 8.

**Verification.** In Chrome at widths of 1,280 and 390 pixels, the settlement history showed why Cai’s and Lio’s rows were waiting. The paused world matched headless replay through H227 and all 20,600 incidents. A weekly SQLite save reopened at H170 kept the same seed at H172 and matched the uninterrupted world at H207. H672 snapshots on `2339` under `frontier-79` and `frontier-80`, and on `2473` under `frontier-80`, matched `c1e125a` byte for byte.

**Cost.** On `2473` at H134–157 the median of three Release runs after warm-up was 21.3 ms under `frontier-80` with two crop deposits and 16.0 ms under `frontier-81` with none. Three previews were running, so the difference does not establish a speedup. To repeat it, use `work 3 frontier-80 2473 133 StoredCrop 2` and `work 3 frontier-81 2473 133 StoredCrop 0` in the [scale study](TECHNICAL.md#measure-population-scale) with two logical processors and tiered compilation off.

#### Five trades in one village

With `--livestock --seed 2339`, Lio Ash watered a row at H60, Yara Cove replanted Tavi’s seed at H354, Ena Marsh brought a pack load home at H459 and Cora Hill wove a cloak at H551. At H1466 Rae Marsh moulded bricks. Nobody had fired them yet.

**Replay.** The paused observer and headless run agreed on the full state and all 320,758 incidents at H1466. A disposable weekly SQLite save occupied 22,171,648 bytes. Reopening took 13.3 seconds in one run. The recovered world matched the uninterrupted one at H1466, on revisiting H1465 and after advancing to H1490. A separate `frontier-72` save made before these changes reproduced the original digests at H1637 and H1661, including all 178,998 and 181,834 incidents respectively.

**[Cost per day](TECHNICAL.md#measure-population-scale).** Median of three Release runs after warm-up, two logical processors and tiered compilation off. Each comparison uses the same seed and hours under successive rules. The previous rules produced zero of the named actions. Each repeat matched its own warm-up, including the ordered journal.

| New rule | Seed · hours | Action count | Living at end, both runs | Previous → new, ms/day |
|---|---|---|---:|---:|
| 73 | 2326 · 504–527 | 2 cloaks woven | 193 | 31.9 → 35.9 |
| 74 | 2326 · 694–717 | 1 pane cast | 197 | 32.9 → 23.8 |
| 75 | 2326 · 77–100 | 3 rows watered directly | 137 | 21.8 → 22.3 |
| 76 | 1430 · 288–311 | 1 lot replanted | 259 | 48.3 → 43.4 |
| 77 | 2326 · 192–215 | 1 goat load | 151 | 24.5 → 29.6 |

Other checks ran concurrently and earlier decisions can change the rest of the day. The timings describe the whole village. They cannot isolate the cost of one job or establish a speedup. On a synthetic first day with 256 dispersed founders, the medians across rules 72–77 ranged from 19.4 to 21.0 ms. With 512 founders they ranged from 36.0 to 41.4 ms. Every rule produced 2,542 incidents at 256 and 4,344 at 512.

| Step | Capability | What to follow |
|---|---|---|
| 5.1 | Practical invention | Combine known techniques using local materials and working space. Charge for failed trials, improvements and time spent teaching a second maker. |
| 5.2 | Usefulness | Follow the output to its final use and compare the same need without the invention. |
| 5.3 | Repair and replacement | Trace a worn tool, the next shipment and the work delayed when it fails to arrive. |
| 5.4 | Inheritance, loss and rediscovery | Let the last practitioner leave or die. Can an apprentice, a surviving object or a readable record help someone reproduce the method? |
| 5.5 | Pottery | Follow clay through shaping, firing and breakage. Does a sound container keep a household fed through winter? |
| 5.6 | Workshops and skilled occupations | Trace raw material from extraction through a dedicated workplace to a useful object. Who feeds the specialist while they work? |
| 5.7 | Prospecting, mining and metallurgy | Follow a promising outcrop through extraction, fuel use, smelting and an unsuccessful batch. |
| 5.8 | Durable tools | Compare quality, wear, repair time and useful work before and after a tool reaches another trade. |
| 5.9 | Textiles | Follow fiber to clothing, insulation and protective equipment. Which jobs become possible in the cold? |
| 5.10 | Construction materials | Trace bricks, glass, cement and concrete to buildings, their upkeep and what survives a failure. |
| 5.11 | Irrigation | Follow a canal from the people who dug it to the farms downstream that gained or lost water. |
| 5.12 | Crop selection | Track seed kept for planting and the consequences of selective breeding across harvests and poor seasons. |
| 5.13 | Livestock and animal power | Follow domestication, breeding, feed and the work animals can do hauling loads or driving machinery. |
| 5.14 | Soil and fertility | Compare continuous harvests, fallow ground, crop rotation and fertilizer as soil is depleted and restored. |
| 5.15 | Food processing and refrigeration | Account for labor, containers, fuel and spoilage from harvest through storage and transport. |
| 5.16 | Sanitation, medicine and public health | Follow a household's water, a suspected illness, the evidence for an intervention and who can obtain care. |
| 5.17 | Disease and resilience | Trace the effects of an epidemic on households, caregivers, trades and recovery as a settlement grows. |

#### The second bank

[Granaries through towns](TECHNICAL.md#founding-parties-and-towns) connect food processing, hauling, roads, sanitation and household migration. A full shelf can prompt a local builder to make a communal bin. A report of a riverbank can outlive the fruit that prompted it. The decision to go depends on what the people present know and can carry.

**An unassisted journey · `2339`, `frontier-88`.** Kira Marsh saw fruit at H142. At H522 she marked a route from the granary at `(-30925, -5694)`. At H918 Ari Pike led three adults and two children away, each adult carrying a portion contributed by Tavi Cove. One portion remained. In a comparison from H917, emptying just that bin prevented the departure.

The party rested at a waystation at H937. The reported bank failed inspection at H977. At H983 Ari dug a well farther along. They settled at `(-30957, -5713)` at H986, 51 steps from the granary. Ari completed the roof at H991. A meeting place opened at H996. Brin Hill was born there at H1295. Search the settlement list for `-30957, -5713` and follow [Founding journeys](docs/founding-party.png) back to the source. The council put the last portion to a vote at H993, two hours after the roof went up. The vote was unanimous.

**A larger departure under controlled conditions.** `AnEstablishedBranchCanPoolThreeGranariesForThirtyNewFounders` supplies three full bins, an earlier founding record, a report, a cart and willing residents. Thirty adults cross 42 cells. Six portions remain behind. The founders deliver the cart and a pole. The starting settlement and the supplies in this test are arranged.

**Sixty years without intervention.** Three `frontier-88` coastal worlds, one decision worker each, through H40320. Count `LedParty` once per departure and `FoundedTown` once per arrival. Count a new generation only when a successful party's source is the exact address of an earlier group settlement.

| Seed | Living at year 60 | Departures | Successful arrivals | Distinct sites | Largest group of adults |
|---|---:|---:|---:|---:|---:|
| 1432 | 1,171 | 171 | 16 | 15 | 4 |
| 2326 | 907 | 43 | 9 | 9 | 5 |
| 2339 | 1,577 | 50 | 13 | 13 | 5 |

At the last census six of those 37 addresses still appeared as a living person's base or home plot. Two successful parties left within ten steps of an earlier group settlement. None left from the same address. Proximity alone cannot establish who inspired a journey. No founding party took a cart in these runs. Across the three histories, 68,830 of 75,064 granary deposits were lost to age, loss of cover or ruin. The next questions are why stores are going unused and what makes a household stay through a shortage.

**Cost.** `tests/MeasureScale.cs` timed three Release days after a warm-up, with tiered compilation off and two logical processors available to each run. On seed `2326` with 256 and 512 synthetic founders, the median first day took 16.6 and 39.4 ms on `frontier-82` (2.37×), and 22.7 and 37.7 ms on `frontier-88` (1.66×). On the natural `2339` at H973–996, the medians were 68.9 and 67.0 ms. Only the latter included a founding. Other measurements ran concurrently. Each repeat matched its own warm-up; different histories preclude an isolated speedup claim.

**Follow the supplies.** Of 68,830 portions lost, [63,017 expired under cover](docs/granary-losses.md). Over the first ten years a stocked bin stood within one step for only 5,611 of 251,986 hungry decisions. At the new bank on seed `2339`, none of the 180 such decisions at home had that option. [All 264 parties lacked a spare pole](docs/founding-carts.md), including 44 with a working cart. Only two of 117 adult stays at the new addresses continued without a break through the last census.

**What to watch.** Compare the number of parties leaving, beds established, new households, addresses still occupied a generation later and groups leaving those settlements in turn. Count a cleared ruin separately from a new site. A town of 500–1,000 people is a scale to investigate. The population clock never orders a departure.

**Limits.** A graded approach is local to a camp. Public health currently covers a crowded drinking place, illness, cleanup and recovery. Street networks, masonry houses, walls enclosing several plots, drainage networks and epidemic spread remain open. The builder’s next choice is whether an old structure is worth repairing, extending or taking apart given the material, skills and routes they know.

#### 5B · Transport, energy and industry

A port needs inland customers. A furnace needs fuel. A railway needs enough freight to pay the people who keep the track in repair. Follow the return journey too: an empty wagon still needs a driver.

**First return charts · `frontier-94`.** [Follow a meal home and a crew across the sea](TECHNICAL.md#seven-steps-home). Across three unassisted histories, a group settled from an earlier group settlement and ten ports charted the way back. Seven ports had residents at year 60. Only the controlled crew completed a supply voyage. [The census](docs/settlement-survival.md#the-return-bearing) traces how often the crew, timber and fruit were available together. Regular shipping, shipyards and navigation beyond a known bearing remain open.

**A ship waits for its crew · `frontier-95`.** [Ana Reed's yard](TECHNICAL.md#the-ship-can-wait) can frame a hold and fit a hull on separate visits. In another port on `2339`, a hull waited 283 hours for its first crew. [Dara Pike brought back three portions](docs/settlement-survival.md#the-first-unassisted-supply-voyage) with 59 hours to spare. The landing had fallen to ruin 430 hours earlier. Can a household keep the port working while the sailors are away?

**Who stayed behind · `frontier-96`.** [Compare two households](docs/settlement-survival.md#who-stayed-behind) on the same delayed crossing. A resident and a neighbor each kept the landing open in separate trials. The neighbor paid an extra point of fatigue. A crew can still sail from an empty port.

| Step | Capability | What to follow |
|---|---|---|
| 5.18 | Wheels, carts and freight | Compare the load, travel time, feed and repairs for the same delivery. |
| 5.19 | Roads, paving, bridges and tunnels | Trace a route people use often enough to improve. Which journeys stop when a crossing closes? |
| 5.20 | Ports, shipyards and commercial shipping | Follow cargo through loading, passage, unloading and the wait for a hull to be repaired. |
| 5.21 | Navigation, surveying and measurement | Compare charts, clocks, units and routes. What happens when two ports disagree about a measure? |
| 5.22 | Mechanical power | Follow windmills and watermills through calm weather, low water and competing uses of the stream. |
| 5.23 | Steam and mechanization | Account for fuel, water, machinery and the work a reliable engine can take over. |
| 5.24 | Railways | Follow passengers and freight through stations, timetables and changes of gauge. What becomes of a town the line bypasses? |
| 5.25 | Internal combustion and motor vehicles | Trace the fuel, parts and roads needed to keep a vehicle in service. |
| 5.26 | Aircraft and airports | Follow an air route from the first demand for faster travel through weather delays, maintenance and commercial service. |
| 5.27 | Jet propulsion and high-speed travel | Compare the time saved with the cost in fuel, materials, skilled labor and facilities. |

**What lies underground.** Give the planet a geology before anybody knows how to read it. Distribute iron, copper, tin and aluminum ores, gold, silver, precious stones, coal, oil, natural gas, uranium-bearing minerals, lithium and other battery materials, rare earths, clay, limestone, sand and salt. Include aquifers and geothermal regions. Keep actual deposits separate from what a prospector suspects, a survey records and a town can extract. A settlement can spend centuries avoiding a foul-smelling pool before anyone finds a use for petroleum.

| Step | Capability | What to follow |
|---|---|---|
| 5.28 | Geological surveys | Compare a survey with the deposits beneath it, including a mistaken report and the cost of reaching a seam. |
| 5.29 | Charcoal, coal and industrial heat | Trace competing demands on a forest or mine and the price of hauling fuel. |
| 5.30 | Oil, natural gas and refining | Follow a deposit through extraction, processing and delivery to the machines that depend on it. |
| 5.31 | Electricity and motors | Connect a generator to a useful load. Measure the work delivered and the losses along the way. |
| 5.32 | Power stations and grids | Trace generation, transmission and distribution to a workshop or home, including the cost of extending service. |
| 5.33 | Renewable energy | Compare hydroelectric, geothermal, wind and solar power under the local geography, seasons and weather. |
| 5.34 | Batteries and energy storage | Follow surplus power into storage, losses over time, discharge and eventual replacement. |
| 5.35 | Nuclear physics and civilian power | Connect scientific evidence, trained operators, safety, long-term waste management and the cost of reliable generation. |
| 5.36 | Energy shortages and blackouts | Show who loses service, what stops working, which supplies spoil and how service returns. |
| 5.37 | Depletion and substitution | Trace an exhausted source through repair, reuse, recycling, imports or an experiment with a different material. |

**Who can afford the next load?** The first exchange can happen long before a railway. Follow obligations and prices as trade grows. A town can import enough grain to outgrow its own farmland. A distant export restriction can then change the price of its next meal.

| Step | Capability | What to follow |
|---|---|---|
| 5.38 | Currency and accounting | Trace a unit of account, who accepts it and how two ledgers come to disagree. |
| 5.39 | Supply, demand and prices | Connect a shortage or surplus to the offers people actually make and the trades they refuse. |
| 5.40 | Credit, debt, banking and investment | Identify who finances a workshop, who expects repayment and who bears a default. |
| 5.41 | Businesses, ownership and employment | Follow wages, ownership, risk and succession through a change of proprietor. |
| 5.42 | Factories and mass production | Let a workshop expand where labor, transport, power and customers can sustain it. |
| 5.43 | Warehouses and distribution | Account for stock, handling delays, losses and the last journey to the customer. |
| 5.44 | Competition, monopolies and trade agreements | Follow a rival supplier entering a market or the last alternative closing. |
| 5.45 | Working conditions and organized labor | Show why workers bargain, organize or strike, who keeps paying for food and what changes afterward. |
| 5.46 | Recession and recovery | Follow canceled orders into lost wages, business failures, retraining and new demand. |
| 5.47 | International trade and dependency | Trace a town's reliance on another country's resources and the consequences for both when trade changes. |

#### 5C · Communication and advanced technology

Information takes a route. Record who sent it, when it arrived, who could understand it and what they did with it. A peace agreement may reach a capital days before it reaches the frontier.

| Step | Capability | What to follow |
|---|---|---|
| 5.48 | Paper, printing and publishing | Trace a method through copies, translation, errors and a reader's attempt to reproduce it. |
| 5.49 | Messengers and postal services | Follow a letter, its cost, a delay and the decision made before it arrived. |
| 5.50 | Newspapers and public information | Compare a published account, its sources, its audience and the reach of a correction. |
| 5.51 | Telegraphs and telephones | Trace a message through the people and lines needed to connect two places. |
| 5.52 | Radio and broadcasting | Show who can transmit, who can receive and where a warning goes unheard. |
| 5.53 | Photography, film and television | Follow an image from capture to audience and compare interpretations of the same evidence. |
| 5.54 | Electronics and semiconductors | Trace material purity, precision manufacturing, component failures and the equipment needed for repair. |
| 5.55 | Computers and programming | Give someone a calculation worth automating. Compare a result with independent measurements. |
| 5.56 | Digital communication and networks | Follow data across incompatible protocols, interrupted links and competing accounts of an event. |
| 5.57 | Automation, robotics and artificial intelligence | Follow a task handed to a machine, the work it displaces, its errors and the people who can maintain it. |

**A machine of their own (5.57).** Let researchers build a working AI once they can program a computer, train a model on local records and test its predictions against fresh observations. Each question costs power and computing time. A research machine has builders, a location and a record of its mistakes. Give its agent a standing brief:

> You are a research machine built by the people asking this question. Work from the records they sent you. Distinguish observations from guesses, name what you cannot tell and suggest a test they can run with their equipment.

Start with offline trials. With the owner's explicit opt-in, DeepSeek can supply replies under the [external model limits](TECHNICAL.md#oracle-library-and-first-contact). Keep machine replies distinct from Oracle messages. Check each suggestion against the evidence and skills available to the researchers. They still have to test it. The machine might propose a digital terrarium of its own. Who would pay to keep it running?

**How long does the machine take to think?** The first model takes **700 simulated hours** to answer, revision 2 takes **300 hours** and the fastest takes **1 hour**. Let researchers earn those gains through better hardware and methods. The first machine can spend more than a year predicting a flood. Its successor might give the town time to move the grain.

Set the delivery hour when the machine accepts the question. Send the request immediately and let the world advance. Hold early replies until the appointed hour. If the reply is still pending then, wait briefly between ticks with the observer controls available. On timeout, record that no answer arrived, discard any late reply and let the clock continue unless the observer paused it.

Record the question, evidence, machine revision, submission and delivery hours, and the reply or timeout. Deliver the result to whoever has access when it arrives. Replay at a different pace with zero model calls and verify that the same people learn the same thing at the same hour.

**[Offline delivery trial](docs/studies/research/Trial.cs) · seed `1407`.** Run `dotnet run --no-cache -c Release --file docs/studies/research/Trial.cs`. A test predictor outside the simulation repeats the last fruit count supplied by its questioner. Each simulated hour of work costs one fixture energy unit. Four requests exhaust 1,002 units. A fifth cannot start. The trial uses a fixed deadline with no wall-clock wait.

At hour 1 nobody is at Ana's starting position to read the first answer. A second request times out. At hour 300 Ana is there. The machine predicts six portions from her original sighting. She saw three at hour 285. At hour 700 it still predicts six; she saw five at 698. The recorded results, readers and ordered world journal match when replayed in batches of 24 hours with zero new requests. The fixture tests delivery and contrary evidence. Invention, real power, experiments by the inhabitants and any external adapter remain future work.

#### Environmental consequences

Begin with the first felled tree. Track what changes in the landscape, what people notice, who benefits and who pays to put it right. Effects can cross borders before news of their cause does.

| Step | Capability | What to follow |
|---|---|---|
| 5.58 | Deforestation and habitat loss | Compare extraction with regrowth, animal ranges and the distance to the next useful tree. |
| 5.59 | Air, soil and water pollution | Follow a source to affected people and land, including communities downstream. |
| 5.60 | Industrial waste and contamination | Trace disposal, exposure, cleanup costs and damage that outlasts the business. |
| 5.61 | Human influence on climate | Connect accumulated activity to long-term changes and the observations available to investigators. |
| 5.62 | Conservation and protected land | Show who gives up access, who enforces a boundary and what recovers. |
| 5.63 | Environmental research and regulation | Follow competing explanations, public records, a disputed rule and its measured effect. |
| 5.64 | Sustainable industry and ecological recovery | Compare the resources a trade consumes with what can be repaired, recovered or renewed over generations. |

#### Reaching orbit

Carry [scientific investigation](#7--enlightenment-and-science) into advanced materials, precision manufacturing and weather forecasting. Let a need for better measurements, navigation or communications justify experiments in spaceflight. Follow satellites, global positioning, orbital observatories, planetary exploration, space stations and autonomous research instruments back to their builders, power, computing and maintenance. What can people infer about the universe containing them, and which observation might change their minds?

#### What changes alongside industry

Introduce these pressures wherever people first encounter them. Each can alter the course of several industries or the relationship between two towns.

- **Languages.** Let dialects, languages, writing systems and names diverge. Trace the work of interpreters and the consequences of a mistranslated agreement.
- **Culture and leisure.** Follow music, instruments, art, sculpture, architecture, literature, sport, games, festivals, fashion, cuisine and tourism. Compare a national holiday with the surviving accounts of the event it commemorates.
- **Engineering failures.** Trace a bridge collapse, factory or aircraft accident, dam failure, train collision, fire, shipwreck or power outage through emergency response, investigation, liability, insurance, inspections and safety rules.
- **Standards.** Let incompatible measurements, calendars, clocks, railway gauges, parts, electrical systems, building codes and communication protocols create a reason to negotiate. Two railways can reach the same station and still need someone with a wheelbarrow.
- **Crime, law and corruption.** Follow theft, property disputes, smuggling, fraud, organized crime and corruption through policing, legal representation, courts, public inquiries and institutional reform.
- **Demography.** Connect migration, immigration, urbanization, education, literacy, family structures, inequality, birth rates and life expectancy to aging, retirement and social support. A prosperous town can shrink.
- **Natural hazards.** Let earthquakes, eruptions, tsunamis, hurricanes, floods, droughts, wildfires and long changes in climate shape settlement, construction, belief, migration, emergency services and cooperation across borders.

### 6 · Cities and nations

**Question:** Why did a suburb grow across the river when there was room beside the market?

**Streets before a town hall · `frontier-101`.** [Follow the paving crew](TECHNICAL.md#streets-before-a-town-hall) on `65795824`. At H19 Dara Brook planned a south door onto the worn path at `(5519, 5421)`. At H31 Cora Pike reserved `(5544, 5431)` beside another path, leaving the route open. At H84 Ivo and Hale Briar laid stones where they could see the wear of 14 walks. Tavi used the extension one hour later. At H4357 there was still no hall.

**How much connects?** In each pair the founders and terrain match. Arrows compare `frontier-100` with `frontier-101`. Count the plots in the largest continuous stretch of paving, then include shared dirt paths. Each connection joins adjacent plots in either direction. This measures the physical network; a walker may know only a few turns, and a muddy lane can cost more to use.

| Seed | Hour | Largest paved network | With paths under 101 | Crew extensions | Living | Hunger deaths |
|---|---:|---:|---:|---:|---:|---:|
| 65795824 | 672 | 3 → 6 | 505 | 8 | 301 → 309 | 40 → 32 |
| 2339 | 672 | 5 → 11 | 579 | 27 | 351 → 342 | 14 → 13 |
| 73165888 | 672 | 5 → 4 | 497 | 4 | 307 → 305 | 38 → 37 |
| 65795824 | 4357 | 3 → 12 | 743 | 22 | 297 → 336 | 79 → 61 |

On `65795824` at H4357, 179 of 207 home plans mention a path or road outside the door. Space still runs out. In 78 of 147 birth records, the parent reported finding no room off a through route. Each reservation is for a future home; the child still lives with a caregiver.

On `73165888` even the largest paved stretch got smaller. Births, hunger, movement and work all change together. To repeat, run the host with `--rules frontier-101 --seed 65795824 --ticks 4357` and substitute each rule, seed and hour above. Join each active camp's paved `street` to its `approach` and consecutive points of its opened `mainRoad.course`. Add `footpaths` with a `pavedAt` hour for paving, or all with a `sharedAt` hour for the wider network. Count `ExtendedStreet` and `Starved` in the journal.

**[Leaving a route open](docs/studies/streets/streets.md).** In three paired 14-year histories, families waited if the only remaining plot crossed a remembered route. Detours around buildings fell from 184.7 to 173.8 per 1,000 steps, births fell from 688 to 601 and hunger deaths rose from 247 to 253. Keep the option to take the last plot.

**[Walking to a shared well](docs/studies/wells/wells.md).** Esme knew a well two steps from the proposed bed. By the time Esme was thirsty, it was four steps away. Across four paired histories of four years each, only five decisions changed. Both groups ended with 242 wells and the share of hours spent thirsty rose from 10.92% to 11.12%. Keep the current digging rule.

**Around the house · `frontier-100`.** [Walk with Ena Reed](TECHNICAL.md#walking-around-a-house) on seed `73165888` at H320. She needs timber. The next address has a roof, so she walks around it and spends five extra fatigue. In [a six-plot test](tests/Firmament.Tests/StreetAccessTests.cs), seeing a roof turns a two-step walk into four. A traveller without a known back lane can still pass along the edge. A gate opens the direct approach. The vote for the last meal on `2339` now happens at H87; Nell Ash teaches it to Hale at H107. Under `frontier-99` the same two meet at H110 after the H95 vote.

**Who actually used the streets?** Two pairs of one-year histories started with the same founders on each seed. Each arrow compares `frontier-99` with `frontier-100` at H672. Uses count incidents over the year. Main roads serve the meeting place; a paved delivery lane connects the last leg of a delivery.

| Seed | Living | Hunger deaths | Lanes paved | Deliveries using a lane | Main roads built | Steps on a main road |
|---|---:|---:|---:|---:|---:|---:|
| 73165888 | 322 → 307 | 33 → 38 | 34 → 34 | 515 → 573 | 3 → 0 | 71 → 0 |
| 2339 | 361 → 351 | 16 → 14 | 53 → 54 | 1,135 → 1,358 | 3 → 2 | 595 → 279 |

On `2339` the first new road opened at H494. The first recorded step on it came nine hours later. Paved lanes saw more deliveries in both comparisons. Both worlds ended the year with fewer people. The changes affect route choice, exertion and how traffic earns a proposal together, so these histories cannot isolate the cause. To repeat, run the host headlessly with `--rules frontier-100 --seed 2339 --ticks 672`, then change the rules and seed as shown. Count `Starved`, `PavedLane`, `UsedLane`, `BuiltMainRoad` and `UsedMainRoad` in `events`.

**Cost and replay.** Doubling dispersed founders from 256 to 512 on `2326` took the first day from 19.9 to 36.8 ms, against 19.3 to 42.7 ms under the earlier rules. On `73165888`, H297–320 took 66.8 ms with 1,038 passages around obstacles, against 55.9 ms on `frontier-99`. These are medians of three Release runs after warm-up with two logical processors and tiered compilation off. The busy histories differ in population and travel. Each repeat matched its warm-up. Use [MeasureScale](TECHNICAL.md#measure-population-scale) with `work 3 frontier-100 2326 0 BuiltMainRoad 0 256`, then `512`, and `work 3 frontier-100 73165888 296 SkirtedPlot 1038`. For `frontier-99` use zero passages. The browser and headless run matched at H324, including all 76,161 incidents.

**[Who got the fruit?](docs/studies/harvest/harvest.md)** In four one-year trials on `frontier-99`, 751 of 1,172 ripe portions expired unpicked. In the sharing trial Kira took a portion from Gwen’s row to the next house at hour 444. Dara ate it two hours later. All 16 barter offers fell through because the receiving household lacked a spare pole.

**From a path to a main road · `frontier-99`.** [Visit the town](TECHNICAL.md#from-a-path-to-a-main-road) on `2339`. Three residents walked the same bend to the well at H126, H127 and H129. Dina Cove put a proposal on the hall post at H130. Gwen Pike approved it the next hour. Dina leveled the road at H132 and Hale Brook used it at H134. [Town plan](docs/town-plan.png) shows the hall, the bend and the field to the east. [Four paired histories](docs/settlement-survival.md#from-a-path-to-a-main-road) track the households around the meeting places as well as the original founding addresses.

**Cost and replay.** With 256 and 512 dispersed founders on `2326`, the first day took 18.6 and 43.0 ms on `frontier-99`, against 17.0 and 39.7 ms on `frontier-98`. Nobody built a hall. The day H119–142 on `2339` took 48.9 ms with one new road and 55.7 ms under the earlier rules. These are medians of three Release runs with two logical processors, tiered compilation off and other studies running. Each repeat matched its own warm-up. These timings cannot isolate the cost of the road. Repeat the [scale study](TECHNICAL.md#measure-population-scale) with `work 3 frontier-99 2326 0 BuiltTownHall 0 256`, then `512` in the last position, and `work 3 frontier-99 2339 118 BuiltMainRoad 1`. Expect zero roads on `frontier-98`. The earlier `2339` snapshot at H270 still matched all 10,268,715 bytes from `4501580`.

**Two notches on the stick · `frontier-98`.** [Revisit the granary](TECHNICAL.md#two-notches-on-the-stick) on `2339`. At H168 Dina Cove counted two portions. At H179 Wren Hill ate. Lio Ash read the same tally and arrived at an empty bin at H186. At H264 Tavi Hill counted four portions for ten people and put off starting a family. [The settlement study](docs/settlement-survival.md#two-notches-on-the-stick) follows the consequences over sixty years.

**Cost.** With 256 and 512 dispersed founders on `2326`, the first day took 20.3 and 39.8 ms on `frontier-98`, against 19.8 and 40.2 ms on `frontier-97`. Nobody marked a tally. The natural day H168–191 on `2339` took 54.1 ms with nine hours of walking toward a granary, against 51.7 ms with none. Each figure is the median of three Release runs after warm-up, with two logical processors and tiered compilation off. Repeats matched their own ordered history. Other studies ran concurrently. To repeat the [scale study](TECHNICAL.md#measure-population-scale), use `work 3 frontier-98 2326 0 MarkedFoodTally 0 256`, then `512` in the last position, and `work 3 frontier-98 2339 167 SoughtGranary 9`. For `frontier-97`, expect zero walks.

**[How far does a job offer travel?](docs/studies/workers/workers.md)** In four paired five-year trials on `frontier-101`, people passed on firsthand accounts of work. One report travelled 37 cells. A worker could set out from at most 18 steps away before hunger ruled out the journey. Paid moves rose from 54 to 67. None crossed 24 cells.

**A job at the next farm · `frontier-97`.** On `2339`, Wren Hill walked one step to dry Dara Hill's fruit and kept the old bed. [Bela Briar](TECHNICAL.md#working-for-a-new-home) heard about work at H143, walked two steps at H154–155 and moved in after earning a meal at H156. [The settlement study](docs/settlement-survival.md#working-for-a-new-home) follows the workers who stayed, those who moved on and the reach of the new towns.

**First building decision to test.** An experienced builder needs another room. Next door is a vacant foundation. Compare repairing it, salvaging it, extending an occupied house with consent and starting on fresh ground. Price each choice in work the household can actually do: carry stone, cut a beam, clear debris, get water and keep a doorway accessible. A mason may know how to reuse the footing. A neighbor may see only a pile of stones. Keep each wall, opening, support and roof section at its own position, with its maker, material and condition.

**From a doorway to a street.** A short walk to a well can make an old address valuable. The same address may be a poor bargain if a new wall blocks a cart or runoff collects at the door. Let residents notice the detours and repair costs. Compare what happens when they leave an access lane, agree on a brick size or share a drain. Can the next builder extend the block without closing the lane?

Historical starting points: [Dholavira](https://whc.unesco.org/en/decisions/7954/) combined stone masonry, reservoirs, drains and fortifications in a place with seasonal water. [Moenjodaro](https://whc.unesco.org/en/list/138/) had a carefully laid out lower town and raised defenses. At [Çatalhöyük](https://www.catalhoyuk.com/site/architecture), inhabitants repeatedly rebuilt tightly clustered houses with no streets between them. Treat these as examples of choices worth explaining. The inhabitants have to find their own reasons to make them.

- Derive streets, markets, neighborhoods and industrial districts from repeated trips, land use, housing costs and access to work. A bridge can make a distant home practical. Its loss can leave a street empty.
- Let households demolish and replace obsolete houses on the same plots. Keep the address, builders, occupants, materials recovered and reasons for each rebuilding visible in the settlement history.
- Let residents pay for water, sanitation, transport, schools, hospitals, libraries and public buildings. Track who benefits, who bears the cost and what happens when maintenance stops. Show congestion, pollution and abandoned buildings on the map.
- Let towns tax, trade, negotiate borders, form alliances, govern larger territories, fight, split or change governments. Trace a political claim to the people and resources that sustain it.
- **Exit:** follow a household between home and work, show a town and an outlying neighborhood growing together or drifting apart, and trace a public decision across two settlements. Explain the map from the journeys and decisions that made it.

#### From shared obligations to countries

**Question:** When two towns disagree about a river, who can speak for either bank, and will anybody honor the agreement?

**First evidence: [Where Briarmouth ends](TECHNICAL.md#where-briarmouth-ends).** Two residents can name their territory and mark ground they both know. People can carry allegiance away from the meeting place. On seed `9006`, Reedbend and Valewells both claim the same ground by hour 1276. The observer can see the overlap. Recognition by the other council, enforcement and negotiated borders remain open.

- **Territory and allegiance.** Start as soon as communities share or dispute land, water, routes or obligations. Track who uses a place, who claims it, who can enforce a decision there and where each side thinks the border lies. Let shared interests, geography, culture and history draw villages together. Population alone confers no authority.
- **Government.** Let city-states, kingdoms, republics and federations form where people can sustain them. Trace taxation and spending to households, public works and promises. Follow legitimacy, succession and disputed authority through unrest, secession, revolution, civil war or peaceful reform. Colonization, independence and the rise and collapse of empires should leave evidence on both sides of a border.
- **Diplomacy.** Give representatives and embassies a cost, a mandate and time to carry news. Follow access agreements, shared infrastructure, trade, alliances, defensive commitments, sanctions, embargoes, mediation, treaties and international organizations. Who agreed, what did each side believe, and who still honors the terms a generation later?
- **Peace and war.** A shortage, territorial claim, grievance, broken agreement, ambition, religious or ideological dispute, fear or mistaken report can change a decision. Let people cooperate, bargain, threaten, withdraw or fight according to what they know and can afford. A shared railway or a water agreement may keep the peace. A country can pass its entire history without a major war.
- **Consequences.** Account for the labor, food, transport and materials diverted into conflict. Follow injuries, deaths, separated families, refugees, abandoned farms, damaged infrastructure, lost trades and scientific knowledge, economic collapse and inherited resentment. Trace a ceasefire through delayed news, return journeys, reconstruction and reconciliation.

**Observer test:** follow a contested resource from each community's account to the decision, the people who carried it out and the households that lived with it. Compare a peaceful settlement with a failed negotiation. Identify the evidence or cost that changed the choice. Leave the outcome open.

#### The wall Ana built

**An unassisted extension · seed `2339`, `frontier-89`.** [Follow the two households](TECHNICAL.md#a-wall-between-two-homes). Ana Ash raised a wall at `(-30945, -5705)` at H65. At H93 she laid the roof. Cai Hill saw how she did it and, an hour later, asked to build against her south wall. Ana agreed. [Both doors face east](docs/shared-wall.png).

Cai put up two posts at H96 and H98, compacted the footing at H103 and marked the opening at H104. Cai estimated 23 hours including the next year's covering, against 24 for a separate build. Sharing saved one hour of work. It supplied no timber. The frame was still open at H700.

**What repeated.** At H700, 183 private plots had plans across seeds `1432`, `2326` and `2339`: 77 new builds, 105 repairs and one extension. Every recorded part of the enclosures led back to the builder’s corresponding incident. No plan in that first census called for salvage.

**A controlled comparison.** [Give the same household an empty plot and a vacant frame](tests/Firmament.Tests/HomeChoiceTests.cs). One hour short of a year of vacancy, the builder keeps the beam. At a year, the joints need replacing. With no wood at home the builder dismantles the frame and keeps its footing. With three boughs at home the builder stays on the original plot. These comparisons supply the neighbors and materials.

**Cost.** [Three Release days per workload](TECHNICAL.md#a-wall-between-two-homes), two logical processors, tiered compilation off. With 256 and 512 synthetic founders on seed `2326`, median time for the first day rose from 20.8 to 41.6 ms on `frontier-89`. Both sizes produced two plans. The same sizes took 16.9 and 39.1 ms on `frontier-88`. The day covering H82–105 on `2339` took 42.8 ms with the agreement and 37.7 ms under the earlier rules. Other studies ran concurrently. Each repeat matched its own warm-up; the rules produced different histories.

The earlier `--towns` history still plays the same way. On seed `2339` at H1295, the full headless snapshot matched all 47,528,800 bytes of the output from `9f95120`.

The first private rooms use earth and timber. An adjoining household can share one existing wall with consent.

#### Room for a lane

**An unassisted repair · `2339`, `frontier-91`.** Three loads of pears came from the north. Jori Hill graded the approach at `(-30936, -5698)` at H43 and paved it at H44. A storm at H312 left mud across the stones. [Follow the two Joris](TECHNICAL.md#the-two-joris): Jori Brook pulled the cart around the mud at H337. Jori Hill dug a drain at H340. At H350 Jori Brook brought another load along the same lane and saved one fatigue. The next storm at H744 left silt in the drain. [Read their accounts](docs/cart-detour.png).

**What the next builder saw.** At H700 Sela Hill chose to repair the frame at `(-30942, -5703)`. The lane to the east had been paved at H157. Sela put the wall on the south side at H703 and opened the doorway to the east at H707. In a [controlled comparison](tests/Firmament.Tests/StreetTests.cs) a builder passes up a shared wall across a paved approach. Where a wall already stands, a cart detour can persuade a resident to spend timber on a gate. The simulation tracks one delivery edge per bed. A network of drains, rights of way across a whole block and multi-step cart routes remain open.

**One gate in three worlds · `frontier-90`.** Over sixty years, the three villages and their offshoots paved 5,799 lanes, dug 4,842 drains and cleared them 12,866 times. There were 768 cart detours. On `2326` a cart went around a wall at `15081, -7539` at H39976. Hazel Pike brought in a spare pole at H40232 and used it the next hour to frame a gate. The wall had stood since H31021.

**Who stayed · `2339`, `frontier-91`.** At `(-30920, -5695)` Vale Ash reported a bank at H246. Dina Cove dried Rae Pike's fruit at H347. Gwen Pike carried that portion out at H374 with Sela Cove's party. The three adults and two children went beyond the reported bank. Sela dug a well at H440 and they settled at `(-30959, -5710)` at H442. Roan Cove was born under the shared roof at H541. All three original adults still had their base there at H1344.

**What a cart costs.** At another meeting place Cora Briar took the last repair pole and a working cart at H904. At H955 the party found the proposed ground was already a household plot. They disbanded. The cart and pole stayed behind.

**A controlled second departure.** [The river village test](tests/Firmament.Tests/DaughterTownTests.cs) supplies a roof, stores, seven skilled adults, a cart, a scout's memories and a productive bank. Six adults reach the bank. They use the pole for a roof, brace a bin with the remaining bough and dry their own fruit. Children are born. At H443 four of the original settlers leave with four dried rations. Their route leads back to a bank they passed on the first journey. At H497 they have a new bed, with a resident still at the previous one. Emptying the bin just before H443 prevents the departure. The same starting conditions under `--streets` produce only the first settlement.

**Sixty years without intervention.** [Compare the nine histories](docs/settlement-survival.md). Across `1432`, `2326` and `2339`, adding the town rules to streets increased departures from 236 to 507 and successful arrivals from 43 to 66. At year 60, 11 of 62 addresses were occupied, down from 14 of 43. Seven sites had seen a child born there later choose the same bed as an adult. No party left an earlier group settlement under the new rules. Of 196 recorded founder departures from those beds, 155 were moves for food and water.

**Cost and replay.** On seed `2326`, doubling synthetic founders from 256 to 512 raised the median first day from 21.1 to 41.4 ms on 89, 20.5 to 36.8 ms on 90 and 21.7 to 35.2 ms on 91. The natural day H337–360 on `2339` took 54.3, 72.6 and 60.2 ms respectively. All three Release repeats per workload matched their own warm-up. Other studies ran concurrently and the histories diverged, so these timings cannot isolate the cost of a lane. The H1295 `frontier-89` snapshot on `2339` matched all 48,190,302 bytes from `72c46e3`.

### 7 · Enlightenment and science

**Question:** Can someone be wrong, do science and change their mind?

- Begin with ordinary observations such as regrowth. Let a researcher ask a question, compare explanations, make a prediction, return to check it, revise and teach. Give people a reason to build and calibrate an instrument before introducing a mystery into its readings.
- Let schools and universities support research. Researchers can choose how to spend labor and materials, compare sample positions, request repeat measurements, disagree, publish, lose funding and inherit unfinished work.
- **Exit:** in controlled scenarios a supported explanation predicts fresh observations better than a rival, and counterevidence can lower confidence. Show a replication, a failed idea, a lost result and an independent rediscovery. No date-based unlocks. No model required.

### 8 · The Aether

**Question:** Can a measurable outside influence matter without handing out miracles?

- Give the field a synthetic source from tick zero of relevant worlds. Inhabitants can first notice it through discrepancies in measurements they already know how to make. Add local recording import, then a separately enabled live observatory adapter after data-use and freshness checks.
- Give the first instrument a measurable, bounded variation in accuracy. Show provenance and source gaps in an observer-only view. Support replay at a different viewing speed.
- **Exit:** compare equal starting conditions under two known signal histories. A reading differs for a documented reason. No field value grants knowledge on its own. A recorded live session replays offline. Stale data remain identifiable.

### 9 · The Monolith

**Question:** Can the phone be part of the world while sitting perfectly still?

- Give the world one unexplained rectangular formation. Build a synthetic depth scene with a near object hiding a farther one. Let a crude instrument return a noisy sample and a better survey recover a partial grid.
- Validate the proposed free PathOn app on the actual iPhone and Windows machine. Check orientation, distance scale, connection loss, tracking resets, long-session stability and the phone's power and heat behavior. Keep room data local.
- Run the **six-inch experiment** below. Allow the observer to compare the instrument's map with the real measured field. Their names for either are theirs to invent.
- **Exit:** stationary measurements are stable enough to be useful. A real changed viewpoint reveals previously unavailable evidence. Reconnection alone doesn't create a celestial event. Unplugging the instrument cannot halt the world. A fixture proves the software path; it does not count as a verified phone.

### 10 · The Oracle and the Great Library

**Question:** Can an outside idea enter history without becoming an unquestionable fact?

- Introduce rare, autonomous attempts: prayer, ritual, scholarship or a technical method. Use silence and local authored suggestions first. Add a curated offline archive with prerequisites and intelligible fragments.
- Only after explicit opt-in, evaluate local inference and DeepSeek Flash with bounded cost and fictional context. Keep the world viable without either. Separate atmospheric writing from causal suggestions.
- **Exit:** follow one idea from question through reception, interpretation, test and acceptance or rejection. The wrong person cannot read a diagram by virtue of its existence. Silence, outage, malformed replies and exhausted budget are playable. Replaying makes zero calls.

### 11 · First contact and the first expedition

**Question:** Can a civilization discover a reason to explore beyond its world?

- Let observations motivate theories of geometry, independent motion and possible intelligence. Add signal experiments, controls and competing explanations. No proof of a listener from a single coincidence.
- Let a group plan an expedition within the stationary field, identify unknown space behind an obstruction, and decide whether to seek a new viewpoint. It can fund, reject or indefinitely postpone the proposal.
- Add opt-in direct intervention with a permanent record. Keep a deliberate message separate from chance, the Aether, an Oracle answer or an ordinary change in the room.
- **Exit:** demonstrate an autonomous chain from observation to a reasoned request for another vantage point, and a valid run in which nobody responds. An unsupported contact claim can fail. A rare intentional response can be received, misread or ignored. Neither course requires piloting the people.

## The six-inch experiment

This is the signature end-to-end test. Start with synthetic depth so it can be repeated. Repeat with a real phone before claiming the physical experience works.

1. Arrange a foreground mug, book or chair that hides part of a more distant object. Mark the first phone position. Let the survey gather enough data to identify what is known and what is hidden.
2. Save the first map and a prediction **before** moving anything. Verify that the obscured patch really is unobserved. A confident invented surface is an error, not a discovery.
3. Move the phone roughly six inches sideways while preserving its orientation and valid tracking. Choose geometry where the movement actually reveals something. Compare a stationary control and a disconnected/reconnected stream.
4. A new region becomes observable. Trace the change from the measured sample through an instrument, a person's belief, a revised map and any public dispute. Separate what the researcher saw from what the observer knows.
5. Replay the recorded reduced inputs offline. The same evidence and consequences should recur. The software must not depend on someone moving the phone again, on a model inventing excitement, or on alerting the observer for a decision.

## The desktop observer

**Today · browser and iPad.** One local .NET host owns the clock and the save. The TypeScript and PixiJS observer draws the map with WebGL. Keep browser access at every stage so someone can leave the valley on a second monitor and investigate a particular household from an iPad.

**Windows release · .NET and WebView2.** Package that same observer in a dedicated window. Launch from an icon, connect to the running host or start it once, and offer a quiet full-screen view. Closing the window leaves the world running. **Save & exit** explicitly stops it. After installation the local window must work offline.

**Scaling · measure the view separately.** Repeat the [live map checks](TECHNICAL.md#measure-the-live-map) on the same saved week, with the viewer closed, in a browser, in WebView2 and with the iPad watching alongside. At the same resolution and zoom, compare frame times, input delay and memory. Separate drawing from host and transfer time. Account for the current 30 fps cap when testing the [60 fps goal](#order-of-investigation).

**Later · native rendering if needed.** If drawing still limits a crowded view after tuning PixiJS, try a native GPU renderer on that scene. Require a repeatable improvement and the same locations, selections and historical events. Decide independently whether to change the renderer or [move simulation work to Rust](#the-engine-study). Neither experiment blocks the Windows release.

## Desktop release gate

Treat these as proposed acceptance targets, not performance claims. Establish a benchmark after Genesis; revise a target explicitly when measurements warrant it. **The finish line is capability, not a guaranteed plot.**

- [ ] **Autonomy:** run one eight-hour unattended session with the viewer closed and zero deliberate interventions. Record elapsed simulated time, population, causes of major changes and what can be learned on return.
- [x] **Variation:** [run a recorded cohort](#ten-valleys) of at least ten disposable seeds. Examine survival, extinction, settlement timing, mobility, knowledge loss and concentration of resources. Investigate universal collapse or a suspiciously identical timeline; don't reroll failures out of the report.
- [ ] **Explainability:** trace a personal decision, a multigenerational practice, an institutional decision and a revised scientific belief to evidence. The observer can distinguish what happened from what people thought happened.
- [ ] **Continuity:** demonstrate interruption, restore, backup recovery, rejection of a corrupt copy, same-world extinction and a distant new age. Verify no duplicate founding or external effects.
- [ ] **Desktop observer:** [launch the Windows app](#the-desktop-observer) twice and verify one host owns the save. Close the window while following a resident on the iPad, then reopen it. Compare both views at the same hour and match the ordered journal to a headless replay.
- [ ] **Presentation:** move through all four zoom levels, follow an individual, inspect a historical record, switch knowledge perspectives and return to a quiet full-screen world. Explain a trip without opening debug logs.
- [ ] **Physical link:** pass the six-inch experiment with a fixture and the actual phone. Show recorded Aether input and document live-feed verification separately. Play a disconnected session with honest source status.
- [ ] **Scientific agency:** demonstrate refusal, failed prediction, an unanswered prayer, one interpretable Library fragment, an expedition proposal and an unanswered signal. No prescribed religion, office-chair theory or mandatory first contact.
- [ ] **Performance:** repeat the [scaling benchmarks](#performance-as-the-world-grows) on the release build. Report simulation speed, stalls, memory, save growth, recovery and viewer responsiveness. Publish the measured range and verify equivalent histories.
- [ ] **Usability:** reproduce build, checks, launch and restore on a clean Windows checkout from the documented commands. Verify an offline launch after installation without a key, model or phone.

Only after these checks should we designate **Genesis World 001**. Give it a stable identity, a rules version, a verified backup and a separate home from benchmark fixtures. Keep a documented way back before every format migration.

## After the desktop release

| Phase | Deliverable | Evidence before going farther |
|---|---|---|
| 12 · ARES | Indoor rover carrying the instrument. Simulated missions first; optional one-way delay from seconds to 11 minutes. | A proposal becomes a bounded mission, an observation returns and a map changes. Demonstrate immediate local stop, disconnect and stale-command rejection independently of the delay before any real expedition. |
| 13 · The Great Migration | Transfer this exact world to a capable native iPhone host once Mac access and iOS feasibility allow it. | Prove a reversible export/import on a copy, comparable replay, single-writer handoff, suspension recovery, thermal behavior and battery use. Keep the desktop observer. |
| 14 · Marvin | A curious, anxious physical vessel with a life of its own. | Demonstrate believable approach, hesitation and retreat in a controlled space. The inhabitants can notice the vessel's preferences without knowing its internal variables. |

Recheck the chassis, mount, cell fit and price when buying. The original indoor candidate was the Waveshare WAVE ROVER with a phone clamp and a rough total budget of $145–175 before shipping. No hardware purchase belongs on the desktop critical path.

## Decisions worth making later

| When | Decision | Working default |
|---|---|---|
| First playable art pass | How much building front and sprite detail is enough? | Orthographic, mostly overhead. Judge one street at two zoom levels before producing assets. |
| First extinction fixture | How far away and how much later? | Advance 1,000 years on request; rank viable distant sites. Keep the old age fully inspectable. |
| First Aether experiments | How strong should the effect be? | A small, measurable change to one instrument's uncertainty. Tune against control runs. |
| First outside connection | Which live source, terms and local retention are acceptable? | Offline fixtures first. Explicitly enable live sources. Keep the minimum replayable observations. |
| First model pilot | Which provider, cost cap and frequency? | No paid calls by default. Value rare, consequential suggestions over chatter. |
| When targeting a second desktop OS | Would a Rust desktop shell simplify distribution? | Compare Tauri with the .NET app for offline installation, launch, input and maintenance. Both use WebView2 on Windows. Keep the browser and iPad observer available. |
| Before the permanent founding | How quickly should the unattended clock run? | Compare overnight histories before choosing. Host sleep pauses time. |

One thing is already settled: **a person standing beside a mysterious black rectangle should be allowed to decide that fishing is more important.**
