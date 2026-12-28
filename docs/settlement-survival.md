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

## Seven steps home

On `2339`, Nell Ash remembers a roof she last saw at H74. At H84 she takes one extra pear from `(-30941, -5703)`, leaving three. She walks seven steps to the shelf at `(-30945, -5706)` and delivers it at H91. At H95 Nell wins the vote to share the last portion. At H110 Hale Ash learns the rule from her. Under `frontier-91`, Tavi Ash won at H109 and taught Hale at H110. [Revisit the delivery](../TECHNICAL.md#seven-steps-home).

The traveller can lose the harvest claim or find the roof gone. A return trip needs a known walk, water near the bed, and enough time for the food to arrive unspoiled. Only someone who gets home can check the shelf. The fruit keeps its picking hour.

### Who stayed and who went farther?

Each row combines the same three seeds (`1432`, `2326`, `2339`) through H40320. These counts use the definitions above. A food delivery counts a portion placed on a shelf. A second arrival means that a group settled after leaving the exact address of an earlier group settlement.

| Rules | Meals brought home | Parties out | Arrivals | Sites | Occupied at 60 | Second arrivals | Living | Hunger deaths |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 91 · Daughter towns | 0 | 507 | 66 | 62 | 11 | 0 | 3,507 | 461 |
| 92 · Home provisions | 19,155 | 363 | 44 | 42 | 12 | 0 | 3,280 | 484 |
| 93 · Settlement pressure | 20,079 | 589 | 44 | 41 | 12 | 1 | 3,380 | 526 |
| 94 · Sea routes | 20,079 | 589 | 44 | 41 | 12 | 1 | 3,380 | 526 |
| 95 · Port yards | 20,190 | 600 | 46 | 43 | 13 | 1 | 3,395 | 513 |

Under 91 there were 3,653 failed searches for a child's plot. Under 93 a recent failure or visible waste at a drinking place can prompt an ordinary resident to set out with provisions. In the three runs, 306 searches began for a plot and 91 for safer water. Residents recorded 469 decisions to postpone starting a family. The same person may reconsider. None of these rules sets a population ceiling.

Under 93 on `2326`, Dina Pike couldn't find room for a child at H241. She packed for a search at H369. Dara Reed saw waste by the water at H644 and left to look for another source. In this world a group settled at `(15084, -7574)` at H713. All three original adults moved away by H12328. At H28495, Indra Cove led three adults and a child from that same address. The cart had a worn axle. They settled at `(15071, -7640)` at H28593. None of those adults was born at the departure address and all three eventually moved again.

The delivery rule coincided with fewer arrivals. Adding pressure increased departures, while arrivals stayed at 44. There were more hunger deaths in the later runs. These histories establish that a settlement can send out another successful party. They give no assurance of continuous occupation, population stability or better survival.

### The return bearing

On `2339` Mara Pike left `(-30824, -5686)` at H13200 and marked the way back from `(-30824, -7087)` at H13731. Two children were born at the port. By year 60 nobody used that address. Across all three runs crews charted ten ports, eleven children were born there, and seven ports had at least one resident at the last census. None commissioned a supply ship.

Where did the chances to sail go? I repeated the two seeds that founded ports (`2326` and `2339`) and counted conditions at the end of each hour at each port. The original census results matched. Each line below also requires the preceding conditions.

| Conditions at the port | Hours summed across ports |
|---|---:|
| The bed still had a roof and had not fallen to ruin | 65,548 |
| Two adult residents were present without dependent children, including a navigator | 17,480 |
| One loose bough or a spare pole was available for the hold | 1,312 |
| One visible tree had at least three portions | 138 |

Those 138 observations can include consecutive hours. The crew still needs time, a hull or shore wood, suitable weather and enough food after competing claims. A chart tells the next navigator which way to sail; it says nothing about how many pears remain.

In the [controlled voyage](../tests/Firmament.Tests/SeaRouteTests.cs), the original crew crosses the channel on `1422`. The test then supplies a covered port, a second shelf, a spare bough, a local hull and a harvest. A different navigator follows the chart, takes five portions after local claims and leaves one. Two workers dry the cargo in three hours. Both sailors return to the same home. Five portions reach two shelves and a resident eats one. A checkpoint made with the hold full leads to the same delivery after reopening.

Starting construction just before the storm at H72 costs the crew its launch. Without a spare bough or pole they cannot frame the hold. With one portion on the far shore they return empty. Without drying, the cargo spoils during the return crossing.

### The ship can wait

On a diagnostic replay of the `frontier-94` histories I compared each of the 138 observations with the following hour's departure decisions. In 130 cases there was no available pair. In the other eight, residents counted at least two portions in stores. At one port the crossing was eight cells and three portions were on the shelf at H27686. Nobody asked how long they would keep. The two replayed censuses matched their original results.

`frontier-95` lets a resident frame the hold and fit a hull on different visits. People count provisions expected to last through a round trip. They check the chart, the rig they can fit and the crew's drying skills before taking fruit. These are estimates. A storm can still cost the launch and nobody knows how much fruit remains across the water.

In the [controlled port](../tests/Firmament.Tests/PortYardTests.cs) a navigator frames the hold at H97 while the other sailor sleeps. At H98 the navigator dismantles a local boat to fit the hull. At H99 the crew packs two portions and leaves one. In a comparison, a hungry visitor takes a meal first. The crew leaves the two remaining portions on the tree and keeps the ship. Reopening after either construction step reproduces the same voyage.

### The first unassisted supply voyage

The [same three seeds](../TECHNICAL.md#the-two-joris) ran for 60 years each under `frontier-95`. Residents charted 13 ports. At nine the fastest estimated return trip already exceeded the life of dried fruit. Three yards framed holds and fitted hulls. One crew found the provisions to leave.

On `2339`, Ana Reed used the last fallen bough at `(-30702, -5357)` at H27474. Twelve hours later she collected wood along the shore and fitted the hull. The first voyage left from a different yard.

| Hour | Dara Pike's crossing on `2339` |
|---:|---|
| 34046 | Founded a port at `(-29969, -5130)` and charted the way back. |
| 34098 | The yard fitted a hull. |
| 34381 | The crew packed two orchard portions and left one on the tree. The hull had waited 283 hours. |
| 34702 | Reached the old shore at `(-30782, -5130)` and loaded three portions after local meal claims. One remained. |
| 34703–34704 | Two workers dried the cargo. The expiry hour was still counted from harvest. |
| 34979 | Returned 277 hours after loading. The fruit had 59 hours left. The crew found no covered shelf space and lost all three portions. |

The port was last used at H34381, the hour the crew claimed its meals. Its 168-hour decay interval ended at H34549, before the crew reached the old shore. At H34979 the landing was a ruin with no roof and an empty shelf. The `unloading` record captured that state on a second run of `2339`. All other census results matched.

At the last census nine ports had residents, with 15 people based at those addresses. Nine children were born at ports during the study. The previous rules produced seven occupied ports and eleven port births. These are three possible histories. One voyage establishes that people can organize the work. A dependable supply line still needs a receiving household.

### Who stayed behind

On `1422` the [controlled crew](../tests/Firmament.Tests/PortWatchTests.cs) packed two portions at H99, leaving one on the tree. They reached the other shore and loaded five. To test a long absence on this short route, the fixture advances the date to H242 with the loaded crew still ashore. The intervening hours are omitted. The landing has 25 hours left.

| Household at H243 | Work that hour | What arrived |
|---|---|---|
| Resident at the port | Cleared the landing. Fatigue rose from 0 to 2. | Fruit reached the port shelf. |
| Neighbor at the next bed | Made a round trip and cleared the landing. Fatigue rose from 0 to 3. | Fruit reached the port shelf. |
| Neither | The chart went unanswered. | The landing fell to ruin. The crew lost its cargo. |

In both staffed trials the worker reached 39 hunger and ate the last local portion at H244. Starting one point hungrier put the meal first. Reopening just before the neighbor's visit reproduced the next 50 hours, including delivery. Under `frontier-95` the same neighbor left the landing alone.

In [three unassisted 60-year histories](../TECHNICAL.md#who-stayed-behind) on `frontier-96`, one crew asked for help. Dara Pike marked the chart on `2339` at H34398. Both adults had boarded. Nobody answered. A separate trace of the earlier voyage found no other living person at the port or within one step during the absence. Even a visit would have left a second problem: the roof fitted at H34050 would have worn out at H34722, 257 hours before the return.

The crew lost the same three portions. The census still found 15 residents at nine of the 13 ports in year 60. These trials show what a household within reach can do. They leave open how an isolated port gets a third adult.

### Working for a new home

On `2339`, Wren Hill earned a meal on Dara Hill's farm at H84. The previous roof was one step away and still sound. Wren kept it. In a controlled replay with a shortage at home, the same work led to a move. Emptying the shelf after the call left Wren with a wasted trip and the original address.

At H154, Bela Briar started walking on the strength of a report from H143. After two hours on the trail, Bela checked the shelf and dried the fruit Ivo Pike picked at H120. The portion would keep until H456. Bela took a new bed at H156 and ate the wage at H157. In a separate controlled trial a potter used the clay on a prepared bench and earned a meal. Removing the load prevented the move.

[Replay the work and repeat the census](../TECHNICAL.md#working-for-a-new-home). Each pair of histories starts with the same coastal founders and regrowth, with no observer inputs. Once decisions diverge, harvests, births and journeys can all change.

#### Where did the first year's work go?

These are [observer counts](../TECHNICAL.md#founding-parties-and-towns) at H672. Each resident counts at most once, at the nearest active meeting place within 24 grid steps of their address. A farm can hire someone without ever opening a meeting place. A shift next door is a paid visit where the worker kept the old bed.

| Seed | Shifts next door · 97 | Paid moves · 97 | Populated meeting places · 96 → 97 | Largest nearby population · 96 → 97 |
|---|---:|---:|---:|---:|
| 1432 | 14 | 5 | 6 → 7 | 123 → 125 |
| 2326 | 3 | 0 | 2 → 2 | 57 → 68 |
| 2339 | 19 | 7 | 6 → 4 | 87 → 87 |
| 94832131 | 6 | 2 | 2 → 1 | 126 → 112 |

On `94832131`, Bram Hill couldn't find a plot for a child at H312. A call for help came from next door at H338. With the failed search still in memory, Bram chose to move after drying Mara Briar's fruit at H340. The old camp lost its food-sharing agreement that hour: Bram had been the keeper. Both Bram and Ena Marsh, the second worker to move, still used their new beds at H672.

#### Which places had residents in year 60?

Here **occupied** means a group-founded address with a resident at H40320. Someone may have resettled an abandoned bed. **Stayed a year** uses continuous residence by the worker, counting only moves with a full year of follow-up. **Beyond 24** counts changes between addresses more than 24 grid steps apart. It says nothing about how far someone walked after hearing a call.

| Seed | Shifts next door | Paid moves | Paid again at that base | Stayed a year | Beyond 24 | Farthest change |
|---|---:|---:|---:|---:|---:|---:|
| 1432 | 64 | 167 | 127 | 100/167 | 3 | 340 |
| 2326 | 20 | 92 | 66 | 59/86 | 0 | 16 |
| 2339 | 77 | 106 | 81 | 79/103 | 2 | 156 |
| 94832131 | 28 | 87 | 60 | 47/85 | 0 | 14 |

All 452 moves were for drying fruit. Only the controlled trial produced a move for pottery. Of 441 moves with a full year to follow, 285 lasted at least that long. A worker can appear more than once.

| Seed | Group sites occupied / founded · 96 → 97 | Living · 96 → 97 | Hunger deaths · 96 → 97 | Home distance at the 90th percentile · 96 → 97 |
|---|---:|---:|---:|---:|
| 1432 | 3/20 → 11/29 | 1,145 → 1,120 | 222 → 242 | 475 → 480 |
| 2326 | 4/10 → 5/11 | 776 → 637 | 107 → 139 | 1,008 → 938 |
| 2339 | 6/13 → 4/12 | 1,474 → 1,380 | 184 → 202 | 742 → 905 |
| 94832131 | 4/9 → 6/10 | 1,137 → 1,084 | 252 → 240 | 446 → 378 |

At year 60 the four worlds had 26 occupied group sites compared with 17 under the earlier rules. Eight of the nine additional occupied sites came from `1432`. The distance containing 90% of residents' homes increased in two histories and decreased in two. Hunger deaths rose from 765 to 823 in total. These histories show that people can make a living at another settlement. They leave open how to sustain travel between distant towns and how often a new job costs the old town a necessary worker.

### Two notches on the stick

On `2339`, Dina Cove counted two portions at H168. She put another in the bin at H171. Wren Hill had seen the marks at H169. Wren walked four steps and ate Gwen Pike's portion at H179. Ivo Briar ate at H181 and Hale Hill took the last portion at H182. Lio Ash walked three steps on the strength of the same two marks. At H186 the bin was empty. Lio found pears at H189.

At the same meeting place, Tavi Hill counted four portions for ten people at H264. Tavi waited. At H600 there was one portion on the shelf, one on a tree and only Tavi at the roof. Eira Hill was born there. Under `frontier-97`, Tavi had a child at H264 and moved for work at H442. In a [controlled comparison](../tests/Firmament.Tests/SettlementPressureTests.cs), two households consider children in the same hour. With three portions, the second household counts the first newborn and waits.

#### How many people lived near a meeting place?

At the end of year one (H672), the [observer](../src/observer/towns.ts) counted each living person once at the nearest active meeting place within 24 steps of home, if any. A child in care uses the caregiver's address. This covers a wider area than a resident can inspect. Run the host with `--ticks 672` for each seed and rules version below and pass the snapshot to `townPopulation`.

| Seed | Populated meeting places · 97 → 98 | People near a meeting place · 97 → 98 | Largest nearby population · 97 → 98 |
|---|---:|---:|---:|
| 1432 | 7 → 6 | 267 → 258 | 125 → 123 |
| 2326 | 2 → 2 | 100 → 100 | 68 → 68 |
| 2339 | 4 → 4 | 296 → 292 | 87 → 83 |
| 94832131 | 1 → 1 | 112 → 112 | 112 → 112 |

#### Who was still there after sixty years?

[Repeat the paired histories](../TECHNICAL.md#two-notches-on-the-stick) with the same coastal founders and regrowth and no observer inputs. Living residents and occupied addresses are counted at H40320. Births, hunger deaths and meals from granaries cover the full sixty years. Each arrow compares `frontier-97` with `frontier-98`.

| Seed | Living | Births | Hunger deaths | Meals from granaries | Group sites occupied / founded |
|---|---:|---:|---:|---:|---:|
| 1432 | 1,120 → 1,242 | 1,282 → 1,360 | 242 → 186 | 2,778 → 2,725 | 11/29 → 7/25 |
| 2326 | 637 → 830 | 713 → 866 | 139 → 91 | 1,466 → 1,088 | 5/11 → 2/7 |
| 2339 | 1,380 → 1,466 | 1,488 → 1,568 | 202 → 177 | 2,071 → 2,151 | 4/12 → 1/10 |
| 94832131 | 1,084 → 1,182 | 1,199 → 1,310 | 240 → 250 | 1,596 → 1,494 | 6/10 → 3/11 |
| **Total** | **4,221 → 4,720** | **4,682 → 5,104** | **823 → 704** | **7,911 → 7,458** | **26/62 → 13/53** |

The four worlds spent 26,819 hours marking tallies and 1,441 hours walking toward granaries. There were 14 reports of empty bins on those walks. Walks can take several hours or end when another need takes priority. The meal totals include people already standing beside a bin.

All four worlds ended with more people and fewer occupied group-founded addresses. Hunger deaths rose on `94832131`. Fewer portions were eaten from granaries overall. These histories change the cost of counting, travel and household decisions together, so they cannot tell us which change accounts for the population gain. A resident can also move next door and leave the original founding address empty. Following nearby homes and their food routes would tell us more about how much of a town survived.

### From a path to a main road

On `2339`, Dina Cove and Rae Briar spent an hour each putting up a town hall at H68. They used the last repair pole. An hour later Rae sowed a field to the east. The fruit ripened at H93. Gwen Pike brought in the last portion at H124 and put it in the granary at H125. Hale Pike ate it at H139, two hours before it would have spoiled.

The first road to that hall followed people fetching water. Ana Brook, Sela Brook and Tavi Briar came from the east and turned south. After the third trip, Dina and Gwen marked their support on the post in separate hours. [Revisit the road](../TECHNICAL.md#from-a-path-to-a-main-road) at H132. The [browser view](town-plan.png) at H140 matched the headless world and its 26,111 incidents after inspecting the plot and revisiting construction.

Elsewhere, Una Brook picked fruit at H107. Una ground and dried it at H116. The fresh portion would have spoiled at H155. Lio Ash ate the cake at H381. At a different farm, Nell Pike used a spare pole for a plough at H451. Pulling it between the seedlings at H454 raised the expected harvest from two portions to four.

#### Who lived near the hall?

Four pairs of sixty-year histories started with the same founders and regrowth and received no observer inputs. Each arrow compares `frontier-98` with `frontier-99`. The census at H40320 assigns a person's home to the nearest active meeting place within 24 steps, counting a dependent with their living caregiver. Older sites win ties. This includes meeting places without halls. The first-year counts under `frontier-98` matched the observer on all four seeds. Hunger deaths cover the full sixty years.

| Seed | Living | Populated meeting places | People near one | Largest nearby population | Hunger deaths | Group sites occupied / founded |
|---|---:|---:|---:|---:|---:|---:|
| 1432 | 1,242 → 1,238 | 14 → 18 | 596 → 628 | 99 → 111 | 186 → 156 | 7/25 → 6/22 |
| 2326 | 830 → 709 | 12 → 10 | 251 → 310 | 55 → 61 | 91 → 107 | 2/7 → 2/10 |
| 2339 | 1,466 → 1,428 | 13 → 7 | 267 → 181 | 47 → 43 | 177 → 184 | 1/10 → 3/10 |
| 94832131 | 1,182 → 1,112 | 9 → 6 | 331 → 432 | 114 → 128 | 250 → 230 | 3/11 → 0/10 |
| **Total** | **4,720 → 4,487** | **48 → 41** | **1,445 → 1,551** | | **704 → 677** | **13/53 → 11/52** |

The share of people living near a meeting place rose from 30.6% to 34.6%. Every world ended with fewer living residents. Hunger deaths fell in two histories and rose in two. On `94832131`, none of the ten group-founded addresses still had a resident, yet 432 people lived near six meeting places.

#### What the work bought

Across the four new histories residents sowed 58,296 plots, including repeat plantings. They ploughed 3,679, stored 104,284 portions from the fields and ate 5,279 directly. The mills produced 4,851 cakes. Families took 356 goats for meat. The two builders' records for each hall account for 152 halls. Residents opened 118 main roads and saved effort on 86,218 individual steps. Ruin took 129 halls and 100 roads.

Granaries received 123,722 deposits, up from 82,104, while portions eaten from them fell from 7,458 to 5,391. Of the new deposits, 106,217 expired under cover. The new rules change labor, land use, travel and food together. These histories leave open which costs drove the population decline and how to get a larger share of a harvest to hungry households in time.
