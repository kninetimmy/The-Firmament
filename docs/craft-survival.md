# Who stayed after the first firing?

**Seed 11608202 had 53 fewer living residents at hour 49,300.** With the same 111 founders, there were 60 fewer births, 15 fewer deaths from hunger and eight more deaths from old age. Those changes account for the entire gap. The number of people who starved fell, but so did the number of people exposed to hunger. Counts alone cannot tell us whether an individual was safer.

## One rule change at a time

Each row adds to the preceding rules. The last two columns measure camp households. The [census](craft-census.csv) includes the denominators and the other seeds.

| Rules | Living | Births | Hunger deaths | Old age deaths | Mean age at old age death | Kept base for a year | Roof renewals per 100 bed-years |
|---|---:|---:|---:|---:|---:|---:|---:|
| 101 · settlement streets | 253 | 338 | 133 | 63 | 77.62 | 72.7% | 29.38 |
| 102 · household crafts | 245 | 324 | 137 | 53 | 77.72 | 71.4% | 27.70 |
| 103 · kilns and prospecting | 214 | 278 | 109 | 66 | 77.50 | 72.9% | 28.07 |
| 104 · durable homes | 200 | 278 | 118 | 71 | 77.66 | 72.2% | 23.56 |

The largest change was between 102 and 103: 46 fewer births and 31 fewer people alive. That step also lets a resident look for rock again after moving away. There were 135 examinations on 102 and 283 on 103. These histories cannot separate prospecting from kiln work or show that either displaced a particular birth. The next step, durable homes, ended with the same birth count as 103 and 14 more deaths.

The [lifespan rule](../src/Firmament.Core/World.Lifetimes.cs) uses birthplace to set a limit of 72–84 years. Mean age here covers only people who reached their limit. Different births and early deaths change who reaches it. On [family days](../src/Firmament.Core/World.Families.cs), a roof is just one requirement. The parent also needs food, water, time free of dependent care and space for a child. A [local shortage](../src/Firmament.Core/World.SettlementPressure.cs) can postpone a birth.

The 1,500 → 1,036 renewals reflect both fewer occupied beds and less renewal work per bed. After allowing for occupancy, the rate fell about 20%. The new walls, braces and doors cost 202, 110 and 19 actions respectively, including work on private plots. A reduction in renewals alone does not establish a saving in total labor.

## Four worlds, same first 20 years

Living residents at hour 13,440. The final column compares 104 with 101. Nobody had yet died of old age.

| Seed | 101 | 102 | 103 | 104 | Change |
|---|---:|---:|---:|---:|---:|
| 1667 | 264 | 261 | 258 | 248 | −16 |
| 2326 | 271 | 275 | 256 | 276 | +5 |
| 11608202 | 140 | 140 | 142 | 156 | +16 |
| 63460485 | 436 | 437 | 457 | 430 | −6 |
| Total | 1,111 | 1,113 | 1,113 | 1,110 | −1 |

The near tie hides different histories. The kiln step alone lost 19 residents on 2326 and gained 20 on 63460485. Across all four worlds, births moved from 772 to 767 and deaths from hunger from 238 to 234. Every seed had fewer renewals per occupied bed-year on 104 than on 101, though the difference on 63460485 was just 14.50 → 14.45 per 100.

On 11608202 the two populations drew level at 180 in year 34. The next census found 186 on 101 and 183 on 104. The newer world remained smaller at every annual census through year 73. It had already fallen behind before Fen made the first copper bead at hour 34,782, in year 52.

Seed 1667 went the other way. It was 16 behind at year 20 and **12 ahead** at hour 49,300 (750 → 762). Births fell 922 → 899, deaths from hunger fell 194 → 161 and old age deaths fell 78 → 76. Two long pairs with opposite signs give little reason to change incentives across the whole simulation. The most useful follow-up is to separate renewed prospecting from kiln work and compare missed family days on the same seeds.

## When the workshop falls down

On 11608202 under 104, ten of fifteen workshops fell to ruin. Eight of those ten losses had a builder who was still alive with pottery experience at the end. Fen Cove opened a workshop at hour 34,683, made copper and lost the workshop at 42,945. At 49,300 Fen still remembered the first bead. No smelting lesson followed. Under 103, Gale Pike survived the loss of a productive pit; Gwen Briar was dead by the census.

A [copper lesson](../src/Firmament.Core/World.Smelting.cs) requires an available teacher at a working workshop, a roof that can wait, no resident due a meal, and an available adult pupil who has neither fired a pot nor learned smelting. On 1667 under 104, Clove Briar made a bead at hour 33,764 and taught Alba Briar at 34,916. Across these runs no copper maker from a lost workshop subsequently taught smelting. Helping line a kiln teaches fire lighting separately: on 2326 under 104, Ana Reed learned from Nell Reed at hour 4,364.

## Repeat the census

Use the [Release study](../tests/MeasureCrafts.cs) with .NET 10 from the repository root. Each seed starts a fresh world with regrowth and no interventions. Allow several GB per long history. The simulation code is from `ba68096`.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '2'
foreach ($version in 101..104) {
    dotnet run -c Release --file tests/MeasureCrafts.cs -- "frontier-$version" 13440 1667 2326 11608202 63460485
    dotnet run -c Release --file tests/MeasureCrafts.cs -- "frontier-$version" 49300 11608202
    if ($version -in 101,104) {
        dotnet run -c Release --file tests/MeasureCrafts.cs -- "frontier-$version" 49300 1667
    }
}
```

- Count births after founding and deaths by final goal. Annual totals use the recorded birth and death hours, including changes on the closing hour. Require founders + births − deaths = living.
- Approximate a camp household by a distinct adopted bed site, counting a shared bed once. Sample at the end of each 168-hour week, weighting the last partial week by its length. Divide by 672 hours per year. Short stays between samples can be missed. Count `Renewed` hours at shared roofs separately from `Repaired` work on inherited private plots. Travel, gathering and initial construction are outside this rate.
- At each year end, follow residents with a base at the previous year end who are still alive. Count the same site and adoption hour as continuous tenure. A person can contribute in several years. The denominator excludes deaths and the first year.
- Match each loss to the latest opening at that site, then identify copper makers there during that interval. Check retained knowledge among survivors and count subsequent lessons by the same teacher anywhere. One person can lose more than one workshop.
