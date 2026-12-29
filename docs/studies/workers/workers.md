# Can a distant settlement recruit workers by word of mouth?

**One more person carrying the news helped nearby employers. No paid move crossed 24 cells in either arm.** Calls reached skilled adults up to 37 cells away, but none of the 67 reports received more than 24 cells from the job started a work walk. The limiting rule is visible in `World.TownWork.cs:69–99`: hunger must already be at least 20, and the familiar route must be shorter than `40 − hunger − 1`. Even in the best case a worker can set out only 18 steps from the job. A worker already travelling for another reason could still change homes across a much larger distance.

## Four paired histories, five years each

Each cell shows ordinary calls → calls plus one relay. The last two columns measure all residents. A home is measured from the first founder's starting home; children in care use the living carer's address.

| Seed | Paid moves | Paid again | Stayed a year / eligible | Hunger deaths | Living | Home distance, 90th percentile |
|---|---:|---:|---:|---:|---:|---:|
| 1432 | 15 → 23 | 10 → 19 | 9/13 → 12/22 | 19 → 26 | 352 → 339 | 75 → 62 |
| 2326 | 4 → 12 | 4 → 9 | 4/4 → 7/11 | 4 → 3 | 232 → 232 | 82 → 82 |
| 2339 | 23 → 24 | 17 → 16 | 10/22 → 14/24 | 29 → 67 | 416 → 387 | 80 → 98 |
| 94832131 | 12 → 8 | 9 → 5 | 3/9 → 6/8 | 60 → 69 | 358 → 346 | 54 → 51 |
| Total | 54 → 67 | 40 → 49 | 26/48 → 39/65 | 112 → 165 | 1,358 → 1,304 | — |

- **News and travel.** Skilled adults heard 4,154 → 3,926 firsthand calls within one cell, counting repeated person/site/hours. Relay added 2,771 message updates to 323 distinct listeners across the four worlds. Work walks rose from 240 to 422; maximum starting distance rose from 12 to 13. A walk groups consecutive `SoughtWork` hours by person and destination. Of 200 walks starting with a matching relayed destination, none used a message received beyond 24. A newer report can replace an older one.
- **Pay and residence.** All moves paid for drying. The share with another wage at the same uninterrupted base was 74% → 73%; repeat pay can occur any time through H3360. Among moves with 672 further hours to observe, 54% → 60% still had the same living worker continuously resident a year later. The last year's moves have shorter follow-up for earnings. Of 28 moves immediately following a continuous walk that matched a relayed destination, 21 paid again and 16/27 eligible workers stayed. This link measures timing and site, not causation. On 1432, person 96 moved seven cells at H386 to a home 31 cells from the origin, earned again and stayed a year.
- **Distance.** The longest paid change of address was 12 → 10. Moves ending more than 24 cells from the origin rose 47 → 54, but outward moves rose only 27 → 28. No paid destination exceeded 100 cells from the origin. Residents living beyond 100 fell from 78 to 74 (5.7% of residents in both arms). The historical 5/452 above 24 measured changes between addresses over 60 years on `frontier-97` (`docs/settlement-survival.md:158–178`). This shorter experiment uses `frontier-101`; rare moves could easily be missed.
- **Cost.** Hunger deaths rose in three worlds; 2339 accounted for 38 of the 53 additional deaths. These are whole-world totals. After decisions diverge, births, harvests and other journeys can change too. Four pairs cannot establish why anyone died or predict a general effect.

**Recommendation:** keep this out of shipping rules. A useful next test would ask whether a provisioned traveller already heading toward a distant settlement can act on a dated call, while keeping the in-person checks and measuring hunger casualties.

## Reproduction and controls

From PowerShell 7 at a checkout containing `b3e435a43b61f73b24bc62bf22ed1b4b5d39b4d9`, run the following with `Study.cs`, `workers.ps1` and `workers.jsonl` together. The script creates a fresh directory on the study drive, exports only Core, build settings and `tests/TimberStudy/WorkMoves.cs`, restores offline, builds a Release executable and compares output lines to the reference. Supply an existing `-Scratch` directory if the study drive is elsewhere.

```powershell
pwsh -NoProfile -File docs/studies/workers/workers.ps1
```

.NET SDK 10.0.116; `DOTNET_PROCESSOR_COUNT=2`, one decision worker, regrowth on, identical fresh seed and rules per pair, no external inputs, no replay history, current hour of incidents only. Run each control then its alternative through H3360. `WorkMoves` is unchanged. The only search edit replaces iteration of `p.Sites!` with `StudyNews(p)` in the disposable archive. Control returns those same sites. Each hour after observation, an adult may tell a co-located skilled adult outside earshot about a personally observed opening. Neither may be voyaging or crossing. The listener keeps one newest qualifying report (site, trade and original hour), excluding home and already-known calls. Direct updates supersede it; the 48-hour clock never resets. No forwarding, shelf data, new trail knowledge, reserved work, travel subsidy or change to hiring. Conversation consumes no turn. Ordinary search eligibility, including having some personal camp memory, still applies.

`workers.jsonl` has one row per history, including every paid move (`Change` between homes, `FromOrigin` to destination, `Stayed: null` when follow-up is short). All eight move lists agreed with `WorkMoves` on totals, repeat pay, distances above 24 and anniversary counts. A fresh export reproduced both 2339 rows exactly. With the original search file restored, 2339 also matched the entire `frontier-101` control row and reproduced the published `frontier-97` H672 counts of 19 next-door shifts and seven paid moves. Builds passed with warnings as errors. No live world or shipping files were changed.
