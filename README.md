# THE FIRMAMENT

*An artificial civilization attempting to understand the universe containing it.*

![A riverside village seen from above in spring. Colourful roofs line both banks, dirt paths join the yards, goats stand beside the wells and one boat is out on the water.](docs/estuary-678.webp)

*Day 29. This village began with 245 people and not one roof. Nobody told them where to build.*

You move an old iPhone six inches to the left to wipe the dust off your desk.

By breakfast, two hundred years of accepted astronomy are in serious trouble.

A research station has seen behind a structure that has blocked its view for generations. Three competing maps of the heavens are suddenly wrong in three different ways. A woman whose doctoral thesis was rejected forty years ago has lived just long enough to be an absolute pain in the ass about it.

You have no idea any of this has happened. You're looking for the charger.

**That's the experience we're building.**

## What is this?

The Firmament is a world you watch. In the village above, a few hundred people start out by the water with no houses and little knowledge of the land beyond their homes. They get hungry, cut timber, wear paths into the ground, vote on who gets the last pear and teach their children what they know. Some of what they know is wrong. You look down from above and give no orders.

It runs on your own PC and opens in a browser. People act on what they have seen, remembered or been taught. There is no language model involved. The same seed, rules and recorded inputs reproduce the same history, so you can visit any of the [histories below](#histories-you-can-visit) yourself.

### Zoom in until it's one person

![Sela Brook stands on a path just north of the ruin. Her field journal is open beside the map at hour 774: "Even with 3 pieces under the stones, I'm one pole short of a roof. I'll look for a straight stem and bring it back."](docs/sela-774.webp)

Three pieces of timber lie under the stones. Sela Brook needs four. The journal on the right gives her reason for the walk she is about to take, recorded in the hour she decided. She has already failed twice. This time she comes back with a pole at hour 784. Ten hours later the house has a roof. [Follow her there](TECHNICAL.md#one-pole-short).

### Zoom out until it's a planet

![The whole planet: oceans, forests, deserts and ice, with a single gold label reading 295 people.](docs/planet-794.webp)

The same world on the day Sela finishes her roof. Everyone alive fits under the gold label. Nobody down there has seen the whole planet.

## What you can play today

The village is running today. The astronomers in the opening story are where we hope it goes.

| Playable now | Still ahead |
|---|---|
| People who eat, sleep, age, raise children, die and pass on what they know | Writing, science and the first instrument |
| Homes, wells, fields, boats, kilns, councils and streets, all made by residents | The Monolith, and the phone on your desk behind it |
| A journal for every person, with the reason behind each decision | The Aether, the Oracle and the Great Library |
| Saved worlds you can leave running for generations | One permanent world whose history we intend to keep |

### Try it

You need the .NET 10 SDK and Node 24 with npm. From the repository root in PowerShell:

```powershell
dotnet restore --locked-mode
npm --prefix src/observer ci --ignore-scripts --no-fund
npm --prefix src/observer run build
dotnet build --no-restore -warnaserror
dotnet run --project src/Firmament.Host --no-build -- --reclamation-expeditions --seed 2330 --watch-from 773
```

Open [Sela’s journal](http://127.0.0.1:5080/?person=138) and press **Resume**. She inspects the ruin in the next hour. This world is temporary; [save one](TECHNICAL.md#save-and-resume) when you find people you'd like to come back to.

**[Setup and controls](TECHNICAL.md#run-alder-vale)** · [Save and resume](TECHNICAL.md#save-and-resume) · [Follow a scout](TECHNICAL.md#beyond-alder-vale) · [Visit a camp family](TECHNICAL.md#camp-births-and-reclaimed-homes)

### Histories you can visit

Each set of rules adds something new for people to do, and a world keeps the rules it was born with. To see Sela’s trip exactly as it happened above, choose `--reclamation-expeditions` (`frontier-106`).

Under `--sowing-discovery` (`frontier-109`), [follow Cora Reed after a storm](docs/sowing-discovery.md#the-sprout-beside-the-shelf). A piece of fruit has gone bad. The seed inside it is doing rather well.

Under `--well-lifecycle` (`frontier-108`), [visit four watering places at the same hour](TECHNICAL.md#watering-holes-and-maintained-wells). Rae dug a shallow hole in the woods. The well at Ena’s camp gets regular attention. Silt has already claimed Esme’s.

Under `--remembered-timber` (`frontier-107`), [watch Sela try again](TECHNICAL.md#a-remembered-stem) on seed `2330`. She remembers where she saw timber. At the first two sites she finds stumps.

Under `--aging-homes` (`frontier-105`), [visit Vale Cove’s camp](TECHNICAL.md#after-the-roof-wears-out) on seed `1667`. The covering goes at hour 755, the walls at 2112 and the frame at 2784. For a while the house has an excellent view of the sky.

[Follow a household from the first pot to a smelter](TECHNICAL.md#from-the-household-pit-to-a-smelter). Under `--household-crafts` (`frontier-102`), a potter can keep a firing pit and light a winter hearth. With `--kilns` (`frontier-103`), a helper can learn to light the shavings and take the lesson home. Under `--durable-homes` (`frontier-104`), families can pack mud between the posts, brace the beam and hang a door.

Under `--settlement-streets` (`frontier-101`), [watch a street grow before anyone builds a hall](TECHNICAL.md#streets-before-a-town-hall). Cora Pike reserves a plot beside a worn path. Across the village, Ivo and Hale spend an hour laying stone where people have walked fourteen times. Tavi is on it the next hour.

![Footpaths, paved approaches and homes on both banks at hour 672.](docs/settlement-streets.jpg)

Under `--town-centers` (`frontier-99`), [follow the first road to the hall](TECHNICAL.md#from-a-path-to-a-main-road). Ana, Sela and Tavi wore the same bend into the ground on their way to the well. Dina put a mark on the hall post. Gwen added another. Hale saved some effort on the way out.

![Town plan at hour 140: a paved road bends into the blue-roofed hall, with the granary beside it and a field to the east. The surrounding homes are dimmed.](docs/town-plan-140.webp)

<details>
<summary><b>Earlier histories</b>: two notches on a stick, a port with nobody left to mind it and a beam that outlived its builder</summary>

Under `--food-tallies` (`frontier-98`), [follow two people to the same granary](TECHNICAL.md#two-notches-on-the-stick). Dina Cove cut two marks into a stick. Wren Hill got a meal. By the time Lio Ash came to check, the stick was the only thing left to count.

Under `--town-work` (`frontier-97`), [Bela Briar moves for a job](TECHNICAL.md#working-for-a-new-home). Wren Hill works a shift next door and keeps the old bed.

Under `--port-watch` (`frontier-96`), a departing crew can ask someone to look after the landing. A neighbor can spend an hour keeping the shelf usable. [Dara Pike's port](docs/settlement-survival.md#who-stayed-behind) had two adults. Both were on the boat.

Under `--sea-routes` (`frontier-94`), [follow Nell Ash](TECHNICAL.md#seven-steps-home) on seed `2339`. She picks a pear seven steps from home. Four hours after it reaches the shelf, her neighbors vote on who gets the last portion. Elsewhere, a crew can sail back along a founder's chart to look for food. Nobody on board knows how the harvest went.

Under `--daughter-towns` (`frontier-91`), [follow the two Joris](TECHNICAL.md#the-two-joris) on seed `2339`. Jori Hill paves the lane. A storm leaves it under mud. Jori Brook gets the cart around it. Three hours later Jori Hill digs a drain.

A scout can be right about the water and wrong about the vacancy. [Follow a founding party](TECHNICAL.md#founding-parties-and-towns) from the granary to a distant bank. Look for the first roof, the first birth and the people who went back. Or [visit two households](TECHNICAL.md#a-wall-between-two-homes) that share a wall under the earlier `--modular-homes` rules.

Under `--local-identities` (`frontier-82`), [meet Dev Briar on seed `2326`](TECHNICAL.md#local-identities). At hour 72 two children are born more than thirty steps apart. If the other family has to wait, Dev moves up one line in the register. Dev still wants to explore.

With `--grower-first` (`frontier-81`), [follow Cai Reed on seed `2473`](TECHNICAL.md#cai-eats-first). Her neighbours leave the last three portions off the shelf until she tastes the crop. Cai finds two fruits on one stem and saves seed. Lio Reed plants it. Three people eat from the next row.

Under the earlier `--rack-study` rules, [follow Kira Brook](TECHNICAL.md#the-brace-kira-copied) as she works out how to brace a drying rack while its maker is away. By the time the original camp falls to ruin, someone else has already dried fruit on Kira's copy.

[Follow Cora Reed's first paid job](TECHNICAL.md#work-for-a-meal). Ana put two portions on the shelf. Cora dried one and ate the other. Her teacher was away from camp.

For thirty foragers, choose `--branches` and [trace Ivo's settlement back to the first roof](TECHNICAL.md#founding-journeys). A child who always takes the shortest walk to supper can grow up wanting to follow the river. A neighbour can show her how to pack for the trip. The neighbour cannot promise there will still be pears when she gets there.

Rae and Vale spent an hour packing enough food for two. Thirty-five hours later both had chosen the same bed. See [what happened to the other expeditions](ROADMAP.md#beyond-the-founding-river).

People remember who helped them, trade food for timber and teach children their camp's rule for the last pear. A woodland bush can stand bare all winter while someone still [remembers a summer's worth of berries](ROADMAP.md#four-berries-in-memory). A builder can [bring a pole back from an expedition](TECHNICAL.md#timber-expeditions) and [leave it in the camp woodpile](TECHNICAL.md#shared-woodpiles). If the pile holds two poles, a resident can [give one to a passing builder](TECHNICAL.md#sharing-a-spare-pole) and keep one for the camp roof. Five years after the cut, [a new stem grows at the same spot](TECHNICAL.md#returning-timber).

A builder who left nobody at the bed can [turn back empty-handed](ROADMAP.md#one-hour-to-spare). Cora went out for a spare pole and came home just in time to keep the roof she already had.

The [regional survey](TECHNICAL.md#fields-herds-and-weather) follows wild goats, horses and pasture all the way around the planet. A herd can run out of grass and cross a boundary generations before a human sees it. A hurricane can cost a family its roof and the meal underneath it.

Ari saw a whole crop rot. At hour 289 she tried again, spending one of her two stored portions on seed. By hour 312 the new row is an hour from ripe. It is raining.

After [building the observer and host](TECHNICAL.md#run-alder-vale), start a temporary world and open [the viewer](http://127.0.0.1:5080/). This walk uses `--timber-return` to preserve Ari and Yara's history.

```powershell
dotnet run --project src/Firmament.Host --no-build -- --timber-return --seed 1427 --paused
```

Press **Resume**. Once the clock reaches hour 26, press `/` and find **Ari**. Open **Search full history** and choose **H18 · Food or water**. [Ari stopped for pears](ROADMAP.md#ari-at-the-pears). **Why** shows how thirsty she expected to be by the time she reached the river. At hour 26 you can check her estimate.

At hour 209, open **Settlements** and find **Yara**. A visitor has just bought one of her camp's two poles with a portion of trail food. [Follow the pole and the fruit](TECHNICAL.md#camp-life) to see which camp got the better deal.

For [Jori's handoff from Dara](ROADMAP.md#a-pole-for-jori), use the earlier [`--pole-sharing` rules](TECHNICAL.md#sharing-a-spare-pole) with the same seed.

![Uma in the doorway of the house she repaired, in winter. Her field journal says she reused the old beam and names the previous resident, Rae, who died at hour 3518.](docs/uma-roof-8712.webp)

Under the earlier `--inheritance` rules on seed `1430`, Uma was born under a shared roof. Fifty hours later, elsewhere in the valley, Rae put up a beam. By the time Uma found the empty frame, Rae had been dead for nearly eight years.

Uma knew what to do. Quin, her parent, had practiced roofing with her. She gathered the last bough on the plot and laid it across Rae's beam. [The field journal lets you follow both contributions](ROADMAP.md#the-beam-rae-left).

</details>

### Can they keep a settlement alive?

We ran the same ten seeds for 200 simulated years under each of the earlier rules below. Food regrew in every world. Nobody intervened.

| Rules | Worlds still inhabited | People alive at year 200 | Births |
|---|---:|---:|---:|
| Families need a private roof | 0 of 10 | 0 | 28 |
| A shared camp roof also qualifies | 5 of 10 | 116 | 276 |
| Grown children can also reclaim vacant homes | 5 of 10 | 121 | 289 |

Giving families a place to start made the biggest difference. With reclaimed homes, two valleys finished with more people, one with fewer and seven with the same number. [Read all ten histories side by side](ROADMAP.md#housing-and-population) or [repeat the study](TECHNICAL.md#population-across-generations).

## The deal

There is one persistent world. It begins with a few dozen human-like people who know very little. You can watch from above, follow someone home, read the minutes of a council meeting, or leave the whole thing alone for a week. They choose what to do with their lives.

In the corner of your actual office sits a retired iPhone 15 Pro Max. On the map, somewhere in the wilderness, stands a formation far older than any of their settlements. These are two ends of the same instrument.

The people don't know they're in a simulation. They don't know what a phone is. They don't know there's another world. They may die out without finding any of this out.

Somewhere between learning how to keep a fire alive and constructing an instrument capable of observing your office, a species might develop the extraordinary suspicion that **there is somewhere else to go.**

| The commitment | What that means in play |
|---|---|
| One universe, for now | One history worth caring about. Experiments run on disposable research worlds, away from the permanent one. |
| Full autonomy | No assigning jobs, placing houses, choosing research, consenting to births, or keeping the economy afloat. Silence is a valid response to every prayer. |
| Almost no starting knowledge | A viable pre-agricultural founding population. If an idea matters, someone has to discover it, learn it, or preserve it. |
| A physical connection | The phone in the corner can affect history before it ever grows wheels. The Windows PC runs the world initially. |
| History has teeth | People die. Schools close. Good ideas can be lost. A civilization can end without ending the world. |
| Rare intervention | The observer can break the silence. A lifetime intervention count of zero is a perfectly good outcome. |
| A finish line | A complete, watchable desktop world with a credible path to external discovery. The rover and migration are real later ambitions, not admission fees. |

## What you actually see

Imagine a hand-coloured atlas seen from **almost directly overhead**. North is up. Fine ink lines pick out the doors under the eaves. The river runs from turquoise shallows to deep blue. A well takes up the same space in a busy yard as it does out in the meadow. The town’s main road might stop just short of the next house. Nobody has voted to extend it.

**A field guide in motion.** Give people an ink-dark outline and clothes you can recognise in a crowd. Carry a hat brim, a bright scarf or a braid from the map into the portrait. Layer moss and sage washes over the tree crowns. Let the same pale light catch a pear, a strand of hair and the lip of the riverbank. From across the room you should be able to tell which way someone is walking. Up close you should recognize them when they turn their back.

![The village from the top of this page, now in winter: bare trees, pale ground, open frames where roofs used to be and a boat still out on the river.](docs/estuary-1254.webp)

*The same bend 24 days later. This world now has 28 more people and 74 fewer roofs.*

[The original walk study](docs/field-guide.gif) shows how Ana, Bram, Cora and Ivo turn, walk and come to rest at the ford. In the valley, the simulation decides where people go. The observer fits their footfalls to the ground they actually cover.

**The landscape gets the screen.** A narrow clock and playback strip, a collapsible inspector, a quiet ribbon of recent events. Close the panels and it's a living map on a 4K monitor. A chart only appears when you ask a question that needs one.

| Zoom | What becomes readable | What makes you want to zoom closer |
|---|---|---|
| World | Coasts, climate, forests, migration, frontiers, lights at night | Why has that part of the valley gone dark? |
| Region | Settlements, farms, routes, river crossings, abandoned sites | Why are people going around a perfectly good bridge? |
| Town | Streets, workshops, construction, queues, markets, a meeting in progress | Who keeps carrying stones to the shore? |
| Person | An individual, their destination, companions, needs, beliefs and memories | Where did she learn to do that? |

Zoom changes what you can see, never what happens. Follow a child to a teacher. Follow the teacher to an archive. Follow a diagram in the archive back to its author, now dead for six centuries. Go back out to the world without losing your place.

Start with a small original tile set, simple animated figures, a few building parts and a day/night palette. Let the simulation pay for the details: paths worn by feet, smoke over occupied hearths, lamps where people are awake, crops at different stages, boats on known routes, snow, rain, birds, wind, and abandoned walls disappearing under trees. A six-month art project before anyone can find lunch is a design failure.

### The most important switch in the interface

**Show me what they think is true.**

Pick a person, settlement or school. See their geography instead of yours. Their map may end at a river you can see across. It may show a nonexistent island reported by a sailor. Two towns may disagree on where the border lies. An astronomer might have an excellent reconstruction of the far side of your desk and no idea that anyone lives on the other side of her own mountains.

The first piece of this works today. Pick a person and switch the fruit on the map from **Actual** to their memory.

| What is there | What Sela remembers |
|---|---|
| ![The edge of the village at hour 774, with pear trees and blackberry bushes in fruit.](docs/pears-actual-774.webp) | ![The same ground drawn from Sela's memory. Most of the fruit is missing.](docs/pears-remembered-774.webp) |

You can see ripe fruit beside the path. Sela has no record of it there. She can go hungry a short walk from a pear.

The observer can compare physical truth, someone's belief, and the evidence available to them at the time. A mistake is often more interesting than the answer.

Later overlays include trade, wealth, migration, political allegiance, faith, families, education, knowledge transmission, scientific activity, Aether measurements and the history of the Monolith. Add an overlay when it helps explain a real event.

## Genesis: what do they know on day one?

**Stone Age in material conditions, before agriculture, with less handed to them than the label might suggest.** Give them capacities, a little local experience and one another. Resist the temptation to give them a starter tech tree.

| Born able to do | Founders have learned just enough to do | Someone still has to figure out |
|---|---|---|
| Perceive, move, remember, compare, imitate, feel hunger, fear and attachment | Recognize a few local foods and hazards, find water, carry by hand, seek cover, share simple signals, care for dependents | Making and maintaining fire, shaped tools, constructed shelter, cultivation, storage, counting systems, writing, formal laws, instrumentation |

The founders have no universal map, standard calendar, profession list, church, government, inherited scientific theories or convenient crate of axes. A person can pick up a stone; that doesn't mean they know how to make a cutting edge. Seeing a natural fire, keeping it going, and reliably starting one are three different achievements.

Make the starting habitat rich enough for foraging and natural shelter to work. Supply survival opportunities through geography and seasons. If all thirty founders die every time because shelter requires a carpentry degree, fix the ecology.

They are human-like enough to love, grieve, be petty, take risks, hoard, teach, cooperate and walk a very long way for somebody. Names, kin groups, symbols, dialects, calendars, traditions and political structures develop locally. English in the inspector is a translation for you.

### A person is more than their current task

Consider Elian. At 34 he is a carpenter, an observant loner and an excellent teacher. His father died in a famine. He keeps more food than his neighbors do. His apprentice knows how to make a waterwheel because Elian spent two winters teaching her. His neighbor thinks he is an idiot because he has recently begun measuring the sky with a bucket.

Click **Why?** and the game should have receipts.

- **Needs:** food, water, rest, shelter, health, safety and companionship.
- **Motives:** curiosity, attachment, recognition, belonging, competence, independence and purpose.
- **Disposition:** a curious person may investigate an anomaly. A cautious person may insist they take somebody with them.
- **Memory:** a failed crossing, an old kindness, a parent, a teacher, an experiment that nearly worked. Accounts can be incomplete, biased or wrong.
- **Knowledge:** what this person has observed, learned, practiced or inferred. Being born in the same country as a mathematician conveys remarkably little mathematics.

The first build needs only enough of this to explain why two hungry people chose different paths. The ambition is to follow one family through fourteen generations and still be able to trace a habit back to the winter that started it.

## Civilization, including the paperwork

A settlement is where people keep returning. A road is evidence that enough of them went the same way. An institution exists because somebody keeps doing the work, someone remembers the rules, and the community pays the cost.

Alder Vale's [first council](TECHNICAL.md#the-last-portion-and-the-vote) has jurisdiction over three portions of fruit. Gwen and Jori each spent an hour voting to share the last portion. They elected Gwen to keep the rule. Forty-three hours later, Jori asked for the pear Gwen had put away. [She handed it over](ROADMAP.md#who-gets-the-last-pear). In another camp, the motion failed on a tie.

The people made that agreement aloud. The observer kept the minutes. Now a keeper can [cut the count into a stick](TECHNICAL.md#council-tallies). Una lost her office when the roof gave way. Her tally still had a say in who ate 123 hours later.

Surplus makes experiments possible. Storage produces arguments about ownership. A bad harvest can cost a school its only teacher. People invent ways of trading, governing, teaching and making sense of what scares them. Governments can levy, build, neglect, vote, fracture, merge and disappear. A city can inherit a name long after it has forgotten its founder.

The municipal government idea lives here. **The inhabitants get to be the bureaucrats.** No second player is required.

> **Municipality of Westhaven · Council minutes · Harvest 287**  
> Motion 142: Relocate the western well. **Passed, 8–3.**  
> Motion 143: Prohibit livestock in the municipal records building. **Passed, 11–0.**  
> Motion 144: Fund an inquiry into the apparent singing of the Black Sea. **Rejected, 4–7.**  
> Motion 145: Reimburse the previous inquiry. **Rejected, 0–11.**

Imagine finding a planning application for an observatory rejected because the roof would spoil somebody's view. The astronomer dies. The plans wind up in a drawer. Eighty years later a schoolchild finds them.

That's a much better reason for first contact to be late than “requires 400 more science points.”

Journals, property records, marriages, trade notices, weather reports, rulings, dissertations, obituaries and manifestos should have authors, dates and a reason to exist. A world before writing can leave tracks, habits, songs, tools and ruins. Your observer's private record of events is richer than anything they can consult.

## How a civilization can be wrong

Give them a bounded set of things they can do and relationships that actually hold. Let them observe, record, compare, propose an explanation, predict, test, revise and teach. We author the physical possibilities. They supply the order, timing, mistakes and consequences.

A researcher believes an unusual glow predicts good harvests. Her records support it. A village plants early and loses its grain. Another researcher notices that both the glow and the harvest correlate with a third condition. Can he reproduce that result? Can he persuade anybody? Does his notebook survive?

**A discovery isn't a global unlock.** An individual can know a method that a town doubts, a neighbor copies badly and a distant city discovers independently. A civilization can lose architecture, recover a diagram centuries later and build something the original inventor never imagined.

This is deliberately bounded scientific reasoning. Nobody is promising arbitrary human-level invention. The game earns a discovery when the evidence, effort and successful actions exist even with every language model switched off.

## The Aether

From the first instant of the world, a field permeates everything. It fluctuates. Some variations arrive in clusters. Some can be predicted. Some don't appear to originate anywhere on their map.

We know three possible sources:

1. [CosmicWatch's recorded events](https://github.com/spenceraxani/CosmicWatch-Desktop-Muon-Detector-v3X/tree/main/Data/ExampleData) supply fine-grained timing from a real detector. The example run spans about 62.8 hours and ends at event 687,941. A detector event isn't necessarily a muon.
2. The [University of Oulu Cosmic Ray Station](https://cosmicrays.oulu.fi/) publishes neutron-monitor counts. Changes in those measurements can influence the slower rise and fall of the field.
3. One day, a physical detector in the room could contribute local events. There is no need to own one to start.

**The data are real. The effects on their universe are our fiction.** Live, recorded and synthetic conditions remain distinguishable in the observer's record. A world can run offline.

The Aether tips the scales. A change may sharpen a reading, reveal a faint relationship in an experiment already underway, briefly improve reception at the Monolith, or make an attempted transmission intelligible. A settlement without numbers won't invent calculus because a graph in Finland moved.

The delightful possibility is that they learn to forecast it. Someone builds an instrument. A university discovers some experiments work better under certain conditions. Scientists begin scheduling observations around a phenomenon partly driven by weather in space, outside their entire universe.

## The Monolith

Somewhere on the map is a dark rectangle with the proportions of the phone. Nothing grows there. Nobody can quarry it. Its edges are offensively straight.

*Monolith* is our working name. They might call it the Black Sea, the Sleeping Eye, the Bad Field, or nothing at all. One society might build its capital beside it. Another might forbid anyone to approach it.

The retired iPhone is its physical counterpart. At first the phone rests on a stand with its rear sensors facing the room. A useful view includes a doorway, the edge of a desk and something that occasionally moves. The Windows host can turn the incoming measurements into properties of the formation. The phone doesn't have to run the universe to be part of its physics.

| Outside | Inside, if they have an instrument sensitive enough | Availability |
|---|---|---|
| LiDAR, the phone's distance scanner | A field of returns with persistent spatial relationships | First phone experiment |
| Motion, orientation and viewpoint changes | Tremors, shifts in the apparent sky, a previously hidden region coming into view | Same experiment; distinguish tracking resets |
| Camera light and coarse patterns | Brightness, eclipses, strange marks on the surface | Optional, local processing |
| Charging and atmospheric pressure | Energy changes and environmental influences | Later, separate inputs if useful |
| A missing connection | No usable new observations; uncertainty about why | Never a fabricated catastrophe |

### A possible history of the first expedition

**I. Folklore.** A fisher sees a disturbance. Her family tells the story long after anyone remembers which bank she stood on. Nobody investigates for a century.

**II. Measurement.** An instrument returns one poor reading from one part of the surface. A series might look like `1.417, 1.421, 1.419, 0.743, 0.738, 1.420`. Whoever took it has no idea what those numbers represent. You walked past the phone.

**III. A very bad map.** Different positions yield different results. Someone pays for a grid of samples. A persistent formation emerges. It's your office chair. It is now named for a researcher who died believing it was a mountain.

**IV. Depth.** Two theories compete: these are colors on a flat surface, or distances into another space. Instruments, changes of viewpoint and held-out predictions let them distinguish the models. Their first reconstruction uses measurements of an actual room.

**V. Life?** Something comes and goes, alters its shape, returns and moves other structures. A paper appears: *On the Possible Existence of Motile Structures Beyond the Northern Anomaly*. An equally respectable institution thinks it's weather.

**VI. A space program.** Repeated surveys fail to resolve what lies behind the same object. A researcher proposes moving the point of observation. A council considers the cost. A rival school thinks a better stationary instrument would suffice. They can survey different parts of the available field now, record the obstruction and request a new viewpoint. Their efforts can continue unanswered.

Their equivalent of the Moon landing is figuring out how to see behind your desk.

A fixed phone only sees what it sees. Distance measurements don't reveal hidden geometry. When you move it, compare what their scientists predicted with what the new viewpoint actually reveals. Later the ARES rover can carry the instrument. The motive for exploration should exist long before the wheels arrive.

## The Oracle

A village has planted the same crop in the same place for years. Yields are falling. A farmer petitions a temple.

Most prayers receive nothing.

On one unusual occasion a reply survives:

> Your people return the same seed to the same soil with every passing season. Consider whether the earth, like the people who work it, requires rest.

The farmer now has an idea. She still needs land, a season, a comparison plot, the cooperation of her neighbors and a way to keep the results. She can be wrong about what the answer meant. An agricultural practice, a religious tradition, both or neither might follow.

Different cultures can approach the same phenomenon through prayer, notation, ritual or an observatory. Access depends on an actual question, conditions, previous attempts, rare opportunities and the capacity to interpret a reply. A local model or an explicitly enabled **DeepSeek V4.1 Flash** adapter could supply the wording. Neither gets to rewrite history.

**An oracle that answers every question is Google. An oracle that answers once every three generations is a religion.**

The Oracle operates under the laws of the world. It isn't you. Nobody's harvest waits for a human to click Approve.

## The Great Library

Beyond their universe is an archive of selected human knowledge. Arithmetic, geometry, agriculture, astronomy, mechanics, philosophy, literature, art, weather and eventually computing. They encounter it one intelligible fragment at a time.

Writing might let them preserve a strange text. Geometry might make a diagram useful. The right instrument, research question and Aether conditions might reveal a previously inaccessible fragment. A diagram can arrive without a legend. A proof can be incomplete. Possessing the words and understanding them are two different things.

No human librarian chooses their next subject. They need to build the prerequisites, recover the fragment, translate it, test it where possible, and decide whom to tell.

One day a civilization convinced it occupies all of existence encounters a description of a sphere called Earth. Scholars file it under fiction. A century later they establish that the Monolith reveals depth. Somebody asks the librarian to get that old manuscript down again.

Much, much later, they might find a definition of *computer simulation*.

## First contact is not guaranteed

There are at least three different claims: something exists beyond the surface; something there moves deliberately; something there understands us. Evidence for one isn't proof of the next.

Let them invent signals, try repeated challenges, compare answers with chance, and argue over false positives. A prime-number sequence on a monitor might be a greeting. A moving shadow is not a reply just because the priest desperately wants it to be. An experiment can discover that nothing answers. An expedition can proceed anyway.

If they reach you, they may want explanations, a change of viewpoint, independence, a promise of silence or an answer to an appalling question:

> What happens to us when the light ends?

You can finish your cereal and say nothing.

## The observer

Pause. Resume. Change speed. Inspect. Search. Follow. Compare. Read yesterday's papers. Find out why the lights went out in the valley. Revisit a turning point without rewinding the people who lived through it.

| Pace | Target relationship to real time |
|---|---|
| Intimate | One simulated day per minute |
| Observation | One day per ten seconds |
| Historical | One day per second; roughly 79 years during an eight-hour sleep |
| Geological | As fast as the same rules can run without losing history |

Time is a viewing choice. A faster clock shouldn't make people stupider. If your favorite researcher dies overnight, you can still read what she learned, who inherited her notes and whether her granddaughter finished the work.

Deliberate intervention lives apart from ordinary viewing:

> **INTERVENTION**  
> This world has existed for 1,847 years.  
> Recorded interventions: **0**  
> You have never spoken directly into its history.

A dream, an unusual signal, a message, an environmental change or a recovered fragment can enter history. The recipient may ignore it, forget it, mistranslate it or build a religion around a typo. Record the act permanently. Ordinary observation, a real change in the room, automatic Oracle replies and deliberate interventions have different origins.

## When the last person dies

Let it be quiet for a while.

Rain falls. Roots open the paving stones. The observatory roof comes down. Its stone foundation may outlast the name of the people who built it.

**The world persists.** After the last death, the field journal offers [Begin a New Age](TECHNICAL.md#begin-a-new-age). You can wait as long as you like. If the survey finds a suitable bank, choosing to begin advances that same world another 1,000 years. Thirty new founders settle by distant fresh water. You can still go back to any hour of the previous age.

In [one recorded history](ROADMAP.md#the-stones-dina-left), Dina cleared a sleeping place at hour 98. She was the last to die, at 368. When Aster arrived at hour 672,368, the stones were still there.

The newcomers get the same minimal starting capacities, no inherited world map and no complimentary degree in archaeology. If they eventually find the ruins, they can be spectacularly wrong about who built them.

You might be the only witness who remembers what that low ring of stones used to be.

## The long game

**ARES.** An indoor rover becomes the first movable observatory. Its early expeditions can use a deliberately delayed command-and-image exchange. The hallway is an unexplored corridor. A misplaced coffee mug is a geological obstruction. The inhabitants decide what would be worth observing; physical movement is subject to real local limits. Until then, a stationary survey is a real expedition, and you moving the phone is a momentous optional event.

**The Great Migration.** The Windows computer hosts the world first. When native development and device performance allow, move that very same history onto the iPhone. Same people. Same unfinished experiments. Same outstanding objection to the observatory roof. Imagine a civilization scientifically advanced enough to detect evidence of its own migration.

**Marvin.** Much later, give the vessel a disposition. The Academy wants to explore the kitchen. The vehicle is frightened of the kitchen. The Ministry of Behavioral Navigation requests a larger budget.

**Parked intentionally.** A two-household Interstate Commonwealth, the Department of Authorized Loitering, a general-purpose RELIC platform, additional permanent universes and a standalone offline internet can wait. Their best ideas already have jobs here: civic absurdity, a knowledge archive and a physical connection to the world. No spouse, second player, Mac, printer, model subscription or robot is required to start.

## Genesis World 001

Run the experiments first. Learn why everybody dies on day six. Fix the rules. Run them again. Build the observer a way to tell a genuine discovery from a charming bit of fiction. Prove that a saved world can get back up after a crash.

Then, when the laws are stable enough, set aside one world whose history we actually intend to keep.

The ambition is to come back years later, click on the oldest surviving institution on the map, and discover that its entire reason for existing can be traced to **the afternoon you moved your phone six inches to the left.**

---

[Technical design and evidence](TECHNICAL.md) · [Roadmap and release gates](ROADMAP.md) · [Working here](AGENTS.md)
