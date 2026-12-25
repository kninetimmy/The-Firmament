# Alder Vale · C# engine study

**Review question:** Can a resident learn one more cell without rebuilding years of trail knowledge? Can residents notice camps concurrently and still tell exactly the same story?

This build changes two operations: testing whether a cell is familiar and recording camp sightings. Both run inside the simulation. Save formats, rules, action IDs, clock speeds and observer controls stay the same. The world still advances every resident one hour at a time.

## Release build results

The [review build `4564232`](https://github.com/kninetimmy/The-Firmament/commit/456423280901b40ca3cea022e1f3f57b4a442987) finished the same saved week **5.85% sooner** than `a7e99b5`. It allocated **7.83% fewer bytes**. The main improvement came during ordinary hours. The two checkpoint measurements averaged 0.20 seconds longer.

| Mean of two runs per build | `a7e99b5` | `4564232` |
|---|---:|---:|
| 168 saved hours | 59.89 s | 56.39 s |
| Ordinary hour (167 per run) | 310.89 ms | 288.73 ms |
| Checkpoint hour (one per run) | 7.98 s | 8.17 s |
| Hour including checkpoint cost | 356.51 ms | 335.66 ms |
| Process allocations per saved hour | 188.21 MB | 173.47 MB |
| Process CPU time per week | 106.31 s | 107.27 s |

**Historical speed remains open.** At 24 simulated hours per real second, the entire week has seven seconds. The checkpoint alone took longer in every run. Ordinary hours still consumed most of the wall time. The review build used slightly more CPU time.

### Measurement and replay

- **Starting point:** disposable copies of seed `72486251`, rules `frontier-81`, hour 93,913, 14,188 living residents, 219,219,703 prior incidents. The study used the audited starting data from the [earlier runtime comparison](docs/engine-runtime.jsonl). That export predates a private roof-memory field. Both builds started from the same data; replay here covers the continuation from that prefix.
- **Setup:** Windows x64, Ryzen 7 5700X3D, 64 GiB RAM, .NET 10.0.16 Release, server garbage collection, eight logical processors visible to .NET, 8 GiB managed heap limit, tiered compilation and dynamic profile-guided optimization enabled. The runner loaded the published review assemblies and checked their hashes against the local build.
- **Procedure:** four fresh processes, each with two untimed advances, then hours 93,916 through 94,083. Timing covered decisions, publication, SQLite writes, checkpoint and replay snapshot at 94,080, and recent journal updates. Startup, network, browser rendering, timer waits and subsequent verification were outside the timer. Allocation figures count bytes allocated across managed threads in decimal MB. They do not measure retained memory.
- **Order:** base 59.33 s, review 56.18 s, then review 56.60 s, base 60.46 s. The paired reductions were 5.31% and 6.38%. This is one mature world on one machine. [Hourly results and reference digests](docs/engine-review.jsonl) include the slow hours.
- **Agreement:** all four runs reproduced the reference state, recent journal, private roof observations and 1,485,671 new incidents in order. The closed SQLite files had identical SHA-256 digests. One copy of each build also reproduced the checkpoint visit and all 170 advances on reopening. A dense 10,000-resident control on seed `2326` produced the same end state and 57,729 ordered incidents with one, two, three and eight logical processors.

## What changed

### A new step on a long trail

In a 24-hour profile of a mature world, 36,286 of 340,834 resident actions ended with the goal `SeekWood`. Those actions allocated 13.85 MB per simulated hour. Learning a single new cell replaced the trail array, so the next search could build a new hash set for thousands of familiar cells.

[TrailLookup](src/Firmament.Core/TrailLookup.cs) scans trails of up to 32 cells directly. On longer trails, a search can index the known cells once. [Arrival](src/Firmament.Core/World.Exploration.cs) makes a new array and can reuse that index for up to 16 appended cells. A search checks the indexed part and the new cells. After the seventeenth discovery, the next search builds a fresh index.

The index contains only cells from the original trail. A traveller heading east cannot teach another traveller heading south by sharing the index. The cache holds weak keys so abandoned trail arrays can be collected. Route selection and the east, south, west, north tie order remain in [Valley](src/Firmament.Core/Valley.cs).

### A town can have several witnesses

[Camp visits](src/Firmament.Core/World.Camps.cs) still settle shared work and update the camp index first. The observation pass divides the resident array into contiguous groups, one per 1,024 entries, capped at eight and at the processor count visible to .NET. With fewer than 2,048 entries or one processor it runs serially. The count includes former residents; the observation loop skips them.

Each group reads the settled camp state, updates its own residents and collects its own incidents. The clock appends the lists in resident order after every group finishes. A faster worker cannot move a discovery earlier in the journal.

## How we chose these changes

These earlier experiments used disposable copies of `a7e99b5`. The short comparisons below cover 24 ordinary saved hours after warm-up. They exclude the weekly checkpoint. All five rows used eight logical processors with tiered compilation off. Times are means of two runs in opposite orders. Each change was measured independently.

| Short trial | ms/hour | MB allocated/hour |
|---|---:|---:|
| Existing engine, two camp groups | 333.12 | 196.92 |
| Reuse trail indexes | 317.83 | 177.48 |
| Four camp groups | 318.93 | 196.94 |
| Eight camp groups | 315.43 | 196.94 |
| Prepare clear-weather observations in eight groups | 325.21 | 197.67 |

The last row measures a corrected experiment. The first attempt exposed an ordering problem. At hour 109, someone planted orchard 258 before resident 238 made a decision. Preparing everyone's view at the start of the hour hid the orchard from that resident. Rechecking nearby views after planting restored agreement. The smaller gain and extra conditions made this a poor candidate for the build.

Of 326,715 fruit sightings, 258,331 repeated the previous hour's stock. The date still mattered. Deferring one change to a long memory array reduced total allocations from 196.92 to 190.47 MB/hour in a separate four-processor comparison. Some copies moved into later decisions. Time changed from 342.20 to 341.41 ms/hour. The production build keeps the existing batched sightings.

## Other evidence and limits

- **Earlier C# work.** The [engine roadmap](ROADMAP.md#the-engine-study) records the progression through [verified recovery](ROADMAP.md#e2--resume-without-scanning-the-journal-twice), route indexes, snapshot sharing, checkpoint encoding and runtime settings. Those changes are already in the comparison build. Timings across different machines, settings and revisions cannot be added together.
- **Rust.** Trials covered camp lookup, food targeting and point-to-point routing. For 500,000 independent route requests with 16 workers and separate storage in each language, the first pass took 66.3 ms in compact C# and 52.2 ms in Rust. Additional managed heap held after collection was 123.2 MB; outstanding Rust allocator requests were 124.4 MB. These measures exclude inputs and allocator overhead. Across three warmed orders on the saved day, switching only the compact route search to Rust changed 297.43 to 296.84 ms/hour. Which version finished first varied between runs. C# remains the engine.
- **Overnight observation.** A visible eight-hour study reached hour 114,159. The last observed population was 29,708. Replay stopped at hour 88,307, so the later history remains unverified. Four recent-history reads exceeded 90 seconds. The logged shutdown failure involved a reader accessing a closed archive.
- **History experiment.** With a study shortcut placed exactly one hour back, restoring boat-material and fishing withdrawals alone still took 92.8–94.2 seconds including recent trails and JSON hashing. Reusing verified recent trails as well brought this to 25.5–26.1 seconds. The trial also canceled requests on client disconnect and shutdown on a smaller save. This build retains the existing history path and its known timeout and shutdown issues. The overnight requests were 277–1,217 hours beyond the nearest scheduled shortcut. Bounding storage, handling those gaps and stopping active readers safely remain separate work.

## Checks for a reviewer

1. In [ValleyTests](tests/Firmament.Tests/ValleyTests.cs), follow two walks that diverge at the date line. Check the original trail, both branches and searches across the rebuild boundary.
2. In [CampTests](tests/Firmament.Tests/CampTests.cs), compare a serial continuation with two, three and eight groups after a replay shortcut. Compare the entire incident order and the resulting people.
3. For a local timing control, follow [Measure the saved clock](TECHNICAL.md#measure-the-saved-clock). Use a closed development copy. The generated control exercises the procedure; reproducing the mature comparison requires the same audited starting data. No private save is bundled here.

```powershell
dotnet restore --locked-mode
npm --prefix src/observer ci --ignore-scripts --no-fund
npm --prefix src/observer run build
dotnet build -c Release --no-restore -warnaserror
dotnet test -c Release --no-build --filter-class 'Firmament.Tests.ValleyTests' --filter-class 'Firmament.Tests.CampTests'
dotnet test -c Release --no-build
```

The next performance question is whether predictable events such as roof wear can be scheduled without changing which resident sees a change first. No general sleep/wake scheduler was tested here.
