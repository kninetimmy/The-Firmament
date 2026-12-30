# Ten techniques a neighbor can teach

[Run Alder Vale](../TECHNICAL.md#run-alder-vale) · [Watch Una and Wren](../TECHNICAL.md#ten-techniques-a-neighbor-can-teach) · [Technology and industry](../ROADMAP.md#5--technology-and-industry)

Simulation commits: `1cb9a37` (food and health), `2aa0428` (land and sea freight), `df7f59c` (power and rails). Settlement records: `c7483a3`.

On seed `65795824` under `frontier-115`, Wren Pike explains the camp's vote from hour 118 to Una Pike at hour 210. Under `frontier-125` Una spends that hour cooling fruit. Seeds beside the shelf mark a loss at hour 199. She wraps fruit picked at 192 in damp bank clay, moving its expiry from 216 to 240. At 211 she shows Wren. At 212 Wren finally gets a word in about the vote. At 218 Wren cools another portion.

## Who knows the method?

Someone who encounters a local problem can try a technique. Doing the work records the place and hour. In the following hour, a worker who is still at home with a free neighbor can demonstrate it. Both spend the hour. A pupil must do the work before teaching it. A lesson can replace the original clue; the pupil still needs the materials and working conditions.

The journal names both people and the work behind a lesson. Death leaves the record and passes on no skill. When the last resident who knew a method dies, the observer can see the loss. A surviving object can still work. The next person to build one needs their own evidence or a teacher. [Learning to sow](sowing-discovery.md) keeps its own sprout and harvest requirements.

## What changes in each world?

Each row adds one possibility to all the earlier rules. The numbers give the build order. A village can lay rails without ever seeing a pot lid lift. Population has no fixed ceiling.

| Roadmap | Rules and alias | What to follow |
| --- | --- | --- |
| 5.15 | `116` · `--cooling` | A grower who saw spoilage or a resident who finds seeds beside the shelf can cool a portion in its last six hours. Summer, a fresh bank and an hour of work are required. Damp clay buys a second day from the original harvest. A meal due now takes priority. |
| 5.16 | `117` · `--water-protection` | Waste returns to a drinking place cleaned before. A resident clears it before another drinker falls ill. A pupil can recognize the risk on the first occasion. |
| 5.17 | `118` · `--nursing` | Someone still ill after the square is cleaned gives a neighbor a reason to stay and help. A single hour of care shortens a 24-hour illness to 18 hours. A trained carer can help a visitor. This models recovery from existing illness; person-to-person spread remains open. |
| 5.18 | `119` · `--axle-care` | The driver feels the axle drag after the second haul. Turning it and using a milking for grease gives the cart three further loads before it splits. An unfed herd cannot supply the milk. |
| 5.19 | `120` · `--bridge-bracing` | Someone who remembers a bridge can spend a spare pole bracing the deck. A laden traveler saves one fatigue on the crossing. |
| 5.20 | `121` · `--hull-caulking` | A fitter can pack an idle hull's seams with bark fiber. The yard spends wood and an hour in advance. The crew saves one fitting watch when it leaves. |
| 5.21 | `122` · `--passage-logs` | A founding sailor marks the elapsed time on the return chart. Crews allow at least twice that time when judging whether food will last. The estimate includes clearing the first landing, so a port may send a ship early. |
| 5.22 | `123` · `--waterwheels` | A miller fits paddles to a used mill and grinds two portions in a watch. A fresh flowing river, two boughs or a spare pole, and a dryable second portion are needed. Summer low water and the noon irrigation hour leave the mill to human hands. |
| 5.23 | `124` · `--steam-trials` | At a lined kiln, a potter heats water in a newly fired, empty vessel. A loose lid lifts, then falls as the pot cools. Each pot gets one trial, paid for with a pole or banked charcoal. Useful steam power remains open. |
| 5.24 | `125` · `--wagonways` | After traffic returns to a paved approach, a resident splits a spare pole into rails. A person pulling a cart on that lane can carry three portions instead of two. Mud, a blocked approach or a different route removes the advantage. This is a short wooden wagonway; locomotives, stations and timetables remain open. |

## Forty years without intervention

Each pair uses the same seed and founders with regrowth enabled. The arrows compare `frontier-115` with `frontier-125` at hour 26,880. Hunger is the share of living person-hours with hunger at least 40. Growers here are pupils who harvested a row after learning to sow.

| Seed | Living | Starved | Hungry | Orchards planted | Pupil growers |
| --- | ---: | ---: | ---: | ---: | ---: |
| 9006 | 518 → 513 | 46 → 33 | 3.293% → 3.154% | 117 → 106 | 26 → 27 |
| 9002 | 585 → 607 | 53 → 38 | 3.644% → 3.557% | 110 → 105 | 30 → 24 |
| 9008 | 440 → 393 | 95 → 100 | 6.284% → 6.770% | 60 → 51 | 7 → 15 |

Across these three worlds, starvation deaths fell from 194 to 171. Hungry time rose slightly, from 1,297,352 of 29,558,381 hours (4.389%) to 1,300,490 of 29,399,292 (4.424%). Seed `9008` ended with fewer people and more deaths from hunger. Every world planted fewer orchards. The first discovery of sowing and the first row occurred at the same hours in each pair. These comparisons combine ten changes; they cannot isolate a cause or establish a sustainable population.

Eight techniques appeared in these histories. Residents cooled 4,451 portions and nursed 474 sick neighbors. Of 122 pupils shown how to cool fruit, 67 later used the technique. Fourteen batches used water power. All three steam trials happened on `9006`. No port was founded in these three runs.

Two additional 40-year runs under `frontier-125` checked the coast. Seed `9003` founded one port. Seed `2339` founded three, recorded three passage measurements and taught one pupil. Neither run produced hull caulking. `PortCraftTests` supplies an established harbor and varies timber and crew availability. With one bough, counting the crossing time sets the ship frame ahead of the hand mill in the queue for timber. With a spare bough and an idle yard, a fitter can seal the hull and save a watch at departure.

On `9006`, visit `(-20159, 2107)` at hour 672. The transport record links the wooden rails to Ari Cove at hour 435. The lane carries a third portion only while the route is clear.

## Repeat the comparison

Build the study in Release. The `--sowing` census retains the farming measures and reports `practices` for the enabled methods from `frontier-116` onward. `uses` includes the discovery itself. `pupilsWhoUsed` counts distinct pupils who went on to do the work. `living` counts surviving people with the knowledge, including pupils who have yet to try it.

```powershell
dotnet restore tests/TimberStudy --locked-mode
dotnet build tests/TimberStudy -c Release --no-restore -warnaserror
$study = 'tests/TimberStudy/bin/Release/net10.0/TimberStudy.dll'
foreach ($seed in 9006, 9002, 9008) {
    foreach ($rules in 'frontier-115', 'frontier-125') {
        dotnet $study --sowing $rules --seed $seed --years 40
        if ($LASTEXITCODE) { throw "Census failed for $seed under $rules" }
    }
}
```

The focused tests use disposable setups to hold individual causes still. `PracticeTests` follows discovery, loss, rediscovery and a second teacher. `CommunityCareTests`, `CartCraftTests`, `PortCraftTests` and `PowerTests` vary the evidence, material or labor available. `KeyframeTests` reopens a natural history on seed `9006` between Dara Cove's work at 208 and Pia Pike's lesson at 209, then compares subsequent decisions across worker counts.
