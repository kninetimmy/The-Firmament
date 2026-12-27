# What happened after the founding

Across the same three seeds, the new town rules more than doubled departures compared with streets alone. **More parties arrived, but fewer addresses were occupied at the end.** Nobody sent another group from a site that a group had settled under the new rules.

[Reproduce the study](../TECHNICAL.md#the-two-joris) with [TimberStudy](../tests/TimberStudy/Settlements.cs). These are nine disposable worlds, each with normal regrowth, one decision worker and no observer inputs through H40320 (60 years). Changing a rule changes later opportunities for everyone. Three seeds give examples of what can happen. They cannot establish a general survival rate or isolate the effect of one drain.

## Did people put down roots?

| Rules | Seed | Parties out | Arrivals | Largest party out / arrived | Sites | Occupied at 60 | Births there | Sites chosen by a child born there |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 89 · Modular homes | 1432 | 199 | 38 | 4 / 4 | 38 | 8 | 32 | 3 |
| 89 | 2326 | 29 | 13 | 3 / 3 | 12 | 6 | 19 | 2 |
| 89 | 2339 | 33 | 8 | 3 / 3 | 8 | 1 | 10 | 1 |
| 90 · Streets | 1432 | 144 | 22 | 5 / 3 | 22 | 7 | 24 | 1 |
| 90 | 2326 | 28 | 13 | 4 / 4 | 13 | 4 | 19 | 5 |
| 90 | 2339 | 64 | 8 | 4 / 3 | 8 | 3 | 8 | 1 |
| 91 · Daughter towns | 1432 | 316 | 38 | 7 / 4 | 34 | 3 | 27 | 3 |
| 91 | 2326 | 42 | 13 | 4 / 4 | 13 | 5 | 16 | 2 |
| 91 | 2339 | 149 | 15 | 6 / 4 | 15 | 3 | 18 | 2 |

- **Parties** count leaders setting out and groups settling. Sizes count adults. The latest rules produced 66 arrivals at 62 different sites, including 14 arrivals that cleared a ruin. A party can return to an address used before.
- **Occupied** counts distinct sites that were still a living person's base or, without a base, home plot at the final hour. It includes resettlement. **Births** count recorded camp births from the first group arrival onward. The last column counts sites where someone born at that bed later chose it as an adult base.
- **Second departures** require the exact departure address to have an earlier group arrival. Under version 89 two parties left such an address on seed `1432`; neither succeeded. Under 90 and 91 there were no such departures. The [controlled village](../ROADMAP.md#room-for-a-lane) demonstrates the decisions that can produce a chain when the conditions coincide.

On `2339` under version 91, Roan Cove was born at the new well at H541. All three adults who founded that site were still based there at H1344. Sela Cove left for food and water at H1473. Yara Cove followed at H1623. At H1832 Gwen Pike remembered the blackberry bush empty and no roof. The well remained.

## Why did they leave?

Count each adult on a successful party's roll once per arrival. Stop following that stay at the first recorded departure from the bed, death or the final census. A later return cannot extend the first stay.

| Rules | Adult arrivals | Moved for food and water | Empty patch without known cover | Ruin | Died during stay | Still there continuously | Local shortage reports |
|---|---:|---:|---:|---:|---:|---:|---:|
| 89 | 178 | 128 | 37 | 4 | 3 | 6 | 552 |
| 90 | 130 | 99 | 24 | 4 | 1 | 2 | 445 |
| 91 | 202 | 155 | 37 | 4 | 3 | 3 | 502 |

Shortages count `FeltCrowded` reports attributed to those beds after settlement. One resident may report more than once. Across **all** camps under 91, residents saw enough granary stock to reconsider a shortage 801 times. A meal at the next bed can still induce a move.

## What went with them?

| Rules | Deposited | Expired | Roof failed | Ruin | Meals | Packed | Remaining | Parties with a cart |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 89 | 77,145 | 65,644 | 4,058 | 1,411 | 5,116 | 792 | 124 | 0 / 261 |
| 90 | 72,787 | 61,766 | 3,602 | 1,753 | 4,835 | 717 | 114 | 0 / 236 |
| 91 | 71,232 | 55,312 | 5,995 | 2,444 | 5,608 | 1,586 | 287 | 13 / 507 |

Each row covers all granaries. The study checks that every deposit became a loss, a meal, a packed ration or remaining stock. Residents dried 14,562 individual portions by hand under 91. Losses fell from 92.2% under 90 to 89.5% under 91. More portions were lost when roofs failed or beds fell to ruin. The comparison cannot tell us which repairs would have used a pole taken on a journey.

Of the other 494 parties under 91, 363 left without a finished cart at the source, 122 had a worn axle and nine left a working cart behind. One cart-carrying party reached a new settlement. On `1432`, Lio Briar led three adults and two children away at H20005. They settled at `(29687, -3349)` at H20063. Two adults moved elsewhere for food and water. At H22733 the last original adult gave up that bed after seeing the berry bush empty and remembering no roof.

The next question is whether a household with a working well and a repairable roof can bring a meal home from another bed before deciding to move there.
