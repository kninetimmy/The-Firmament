# Can shoring a watering hole spare another dig?

**Keep the existing rules.** On `frontier-126`, giving shallow holes two extra days after stone gathering cut repeat digs from **520 to 404**. Ordinary thirst fell on all four seeds, but time at the cap rose on three. The same sites were dug repeatedly because usable water had actually collapsed. The measured bottleneck was getting a pole to a hole already prepared with stones.

## Why people dig again

The [published lifecycle comparison](../../../TECHNICAL.md#watering-holes-and-maintained-wells) reproduced exactly: `frontier-107` → `frontier-108` yielded **243 → 1,185** successful digs and **68 → 7** final standalone markers. Of the 1,185 digs, 567 were repeats at the same tile after collapse, 512 of those at the digger's own bed, and 442 by the preceding digger. There were also 375 more distinct dig sites, so repeat work explains part of the increase. Caravan digs fell from 189 to 164. Ordinary thirst was nearly flat (10.88% → 10.89%); time at 100 fell from 0.627% to 0.203%.

An unlined hole fills after 120 hours. A thirsty resident at home can dig again if there is no known route to water within four steps. On seed `2339`, resident 65 first dug at `(-30920, -5595)` at H137. Stones were gathered at H166, and no usable pole was available when well work was next attempted at H167. The hole collapsed at H257. The same resident dug again at thirst 48 at H271 and drank there at H272. They dug **21 times** at that tile. Stones were gathered every time; no hole was lined. Reopening a silted lining is a separate act. A dry-dig memory records failed ground, so it does not block a return to a proven wet site.

## What blocks a lining

On current rules, **933 unlined holes collapsed** across the four baselines:

- **245** were still standalone at collapse. Another **143** had a bed but no living resident was sampled at their own bed while the hole was open.
- Of the rest, **5** were visited at home but never got stones. **540** got stones; **536** of those had at least one work attempt with neither a usable pole nor an available wedge-making action.

Food, drink and rest can preempt well work. A lining requires a resident at their own bed, an hour gathering stones, then a later hour with a carried or spare pole, a reachable stem and usable wedge, or ready shore driftwood. The census records that no immediate material or wedge action was available. It does not show whether more distant timber could have been fetched.

## Paired run: two days of shoring

The experiment makes the existing hour of stone gathering also shore up the banks. A hole with stones now collapses seven days from the original dig instead of five. Other shallow holes and lined wells keep their deadlines. Emergency digging and the pole requirement are unchanged.

| Seed | Repeat digs | Hours with thirst ≥48 | Hours at 100 | Longest single stretch at 100 (h) |
| --- | ---: | ---: | ---: | ---: |
| 2339 | 211 → 181 | 10.90% → 10.74% | 0.111% → 0.190% | 170 → 247 |
| 2326 | 52 → 33 | 10.18% → 9.92% | 0.251% → 0.264% | 245 → 234 |
| 1432 | 91 → 86 | 9.76% → 9.37% | 0.100% → 0.124% | 169 → 242 |
| 94832131 | 166 → 104 | 12.80% → 12.49% | 0.522% → 0.504% | 252 → 257 |
| **Pooled** | **520 → 404** | **11.04% → 10.76%** | **0.249% → 0.276%** | **252 → 257** |

The maximum was 100 in every run. Capped resident-hours rose from **8,002 to 8,802**; residents ever capped rose from 129 to 143. Mean thirst fell from 26.15 to 26.06. Successful digs fell 1,059 → 948, but failed digs rose 135 → 152, for a net saving of **94 digging hours**. Linings fell 74 → 71. In these diverging histories starvation deaths rose 94 → 105; the comparison does not attribute those deaths to specific well decisions.

On `2339` at `(-30956, -5712)`, both arms gathered stones at H46 and had no pole at H47. The baseline hole collapsed at H127; resident 222 dug at H152 at thirst 48. The shored hole remained open through H174; after it collapsed the same resident dug at H179 at thirst 50. The replacement was eventually lined at H185 in the baseline and H239 with shoring. At that site shoring deferred digging without supplying a pole. Both sites' complete dig histories are in [the trace](repeated-wells-trace.csv).

## Reproduce

From the repository root with PowerShell 7 and .NET SDK 10.0.116:

```powershell
$scratch = (New-Item -ItemType Directory -Path (Join-Path F:\Firmament\Studies ([guid]::NewGuid()))).FullName
pwsh -NoProfile -File docs/studies/wells/run-repeated.ps1 -Scratch $scratch -Suite historical
pwsh -NoProfile -File docs/studies/wells/run-repeated.ps1 -Scratch $scratch -Suite current
```

`historical` replays the published four seeds on `frontier-107` and `frontier-108` from `d2a82a4`; `current` compares standard `frontier-126` at `d0ea590` with the shoring variant. Each suite builds its disposable archive in Release and runs serially through H2688 with one decision worker, ordinary regrowth and no inputs. [Raw results](repeated-wells.csv) include snapshot hashes, counts and living-hour denominators. Each generated `*-digs.csv` records exact-site repeats; a zero hour means the event was not observed. Thirst is sampled only at the end of an hour for living residents. “Hours at 100” counts these samples, while a stretch counts consecutive capped samples of the same person.

There were no landfalls. The study covers four early histories and does not establish long-term water safety. The [follow-up study](fetch-well-poles.md) tests fetching a pole after gathering stones, with the same cap measures.
