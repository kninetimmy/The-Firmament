import type { Cell, Person, World } from "./model";

const purpose = {
  Explore: "Follow fresh water beyond familiar ground.",
  Build: "Get a roof up before it’s time to sleep.",
  Provide: "Put food by and use it before it spoils.",
  Teach: "Pass on what I’ve learned by doing.",
};
const crafts = {
  navigation: "River travel",
  building: "Roof building",
  provisioning: "Keeping food",
  teaching: "Passing on skills",
} as const;
const skills = Object.keys(crafts) as (keyof typeof crafts)[];
export type Link = { label: string; hour?: number; person?: number; history?: string };
export type Note = { label?: string; detail?: string; links: Link[] };
export type Story = { heading: string; tone?: "water" | "trail"; notes: Note[] };

export const coordinates = ({ x, y }: Cell) => `(${x}, ${y})`;
const count = (n: number, unit: string) => `${n} ${unit}${n === 1 ? "" : "s"}`;
export const atHour = (label: string, hour: number, person?: number): Link => ({
  label: `${label} · H${hour}`,
  hour,
  person,
});

function fruitDrying(world: World, person: Person): Story | undefined {
  if (!person.drying) return;
  const { lesson, practice, practicedAt } = person.drying;
  const links: Link[] = [];
  if (lesson) {
    const { name } = world.people[lesson.teacherId];
    links.push(
      atHour(`Lesson from ${name}`, lesson.tick),
      atHour(`${name}’s independent drying`, lesson.practicedAt, lesson.teacherId),
    );
  }
  if (practicedAt != null) links.push(atHour("My independent drying", practicedAt));
  const notes: Note[] = [
    {
      label: "Practice",
      detail: practice
        ? `${count(practice, "independent drying job")} recorded.`
        : "Learned to dry fruit; hasn’t done the work alone yet.",
      links,
    },
  ];
  const work = world.events.findLast(
    (e) => e.personId === person.id && e.code === "PreservedStock",
  );
  if (work?.dryingJob) {
    const { workerId, wage, stock, apprenticeId, batch } = work.dryingJob;
    const source = (label: string, { gathererId, food, tradedAt }: typeof wage) =>
      atHour(
        `${label} ${tradedAt != null ? "traded" : "gathered"} by ${world.people[gathererId].name}`,
        tradedAt ?? food.packedAt,
        gathererId,
      );
    const evidence = [
      atHour("Paid drying job", work.tick),
      source("Wage fruit", wage),
      source("Fruit for drying", stock),
    ];
    if (batch) {
      const { makerId, builtAt, pole } = batch.rack;
      evidence.push(
        source("Second portion", batch.extra),
        atHour(`Rack by ${world.people[makerId].name}`, builtAt, makerId),
        atHour(`Pole from ${world.people[pole.supplierId].name}`, pole.storedAt, pole.supplierId),
      );
    }
    const meal = world.events.find(
      (e) =>
        e.personId === workerId &&
        e.tick === work.tick + 1 &&
        e.patchId === wage.food.patchId &&
        (e.code === "CampMeal" || e.code === "CampShare"),
    );
    if (meal)
      evidence.push(
        atHour(meal.code === "CampShare" ? "Ate wage and set some aside" : "Ate wage", meal.tick),
      );
    if (apprenticeId != null) {
      const apprentice = world.people[apprenticeId];
      evidence.push(atHour(`Lesson with ${apprentice.name}`, work.tick, apprenticeId));
      const independentWork = apprentice.drying?.practicedAt;
      if (independentWork != null && independentWork > work.tick)
        evidence.push(
          atHour(`${apprentice.name}’s independent drying`, independentWork, apprenticeId),
        );
    }
    notes.push({
      label: "Paid work",
      detail: batch
        ? `Dried two portions for one meal. They keep until H${stock.food.spoilsAt} and H${batch.extra.food.spoilsAt}.`
        : `Dried a portion from ${world.patches[stock.food.patchId].name} for camp stock. It spoils at H${stock.food.spoilsAt}. Meal wage from ${world.patches[wage.food.patchId].name}.`,
      links: evidence,
    });
  }
  const shortage = world.events.findLast(
    (e) => e.personId === person.id && e.code === "NoDryingWork",
  );
  if (shortage)
    notes.push({
      label: "No drying work",
      detail: shortage.detail,
      links: [atHour("Looked for a meal without drying fruit", shortage.tick)],
    });
  return { heading: "Fruit drying", notes };
}

export function lifeStory(world: World, person: Person, living: boolean) {
  const stories: Story[] = [];
  const { pressure, trek, voyage, boat, pursuit, crossing, road, knownWells } = person;
  const vessel = boat?.timber ? "dugout" : "boat";
  if (living && crossing) {
    const { launch, leaderId, mateId, landedAt, drinks, food } = crossing;
    const leader = world.people[leaderId];
    const mate = world.people[mateId];
    const other = person.id === leaderId ? mate : leader;
    const building = person.at.x === launch.x && person.at.y === launch.y;
    const heading = crossing.returning
      ? "Returning by sea"
      : landedAt != null
        ? "Surveying the far shore"
        : building
          ? "Preparing the ship"
          : "Crossing the sea";
    const links = [
      atHour("Planned crossing", crossing.since, leaderId),
      { label: `Read ${other.name}’s account`, person: other.id },
    ];
    if (landedAt != null) links.push(atHour("Landfall", landedAt));
    const details = [
      `From ${coordinates(launch)}`,
      `Now ${coordinates(person.at)}`,
      crossing.ate ? "Both ate" : "Two meals packed",
      `Seed from ${world.patches[food.patchId].name}`,
      building && !crossing.oceanRig
        ? `Will fill skins at ${coordinates(crossing.waterFrom)}`
        : `${count(drinks, "drink")} each from ${coordinates(crossing.waterFrom)}`,
    ];
    if (crossing.oceanRig) details.push("Ocean rig · Water casks · Dry seed");
    if (crossing.damaged) details.push("Paddling without a sail");
    stories.push({
      heading,
      tone: "water",
      notes: [
        {
          label: `Navigator: ${leader.name} · Shipmate: ${mate.name}`,
          detail: details.join(" · "),
          links,
        },
      ],
    });
  } else if (living && voyage) {
    const { cargo, ashore } = voyage;
    const details = [
      ashore != null
        ? `Boat moored at ${coordinates(voyage.course[voyage.course.length - 1])}`
        : voyage.returnIndex != null
          ? "Heading back to shore"
          : "Paddling away from shore",
      voyage.waterFrom ? "Fresh water aboard" : "No fresh water aboard",
      voyage.fishFrom ? "One fish aboard" : "",
      cargo
        ? `One portion from ${world.patches[cargo.patchId].name} · Spoils at H${cargo.spoilsAt}`
        : "",
      voyage.damaged ? "Damaged hull" : "",
    ];
    stories.push({
      heading: ashore != null ? "On the far bank" : `Aboard a ${vessel}`,
      tone: "water",
      notes: [
        {
          detail: details.filter(Boolean).join(" · "),
          links: [
            atHour(boat ? `Launched at ${coordinates(boat.launch)}` : "Launch", voyage.since),
            ...(cargo ? [atHour("Packed on shore", cargo.packedAt)] : []),
          ],
        },
      ],
    });
  } else if (living && boat) {
    const launching = boat.lastLaunch != null ? [atHour("Last launch", boat.lastLaunch)] : [];
    const skill = (person.seamanship ?? 0) >= 2 ? "Can paddle open water in calm weather." : "";
    const location = `On the bank at ${coordinates(boat.launch)}.`;
    const detail = boat.workLeft
      ? `${location} ${boat.workLeft} ${boat.workLeft === 1 ? "hour" : "hours"} of work left.`
      : [location, skill].filter(Boolean).join(" ");
    stories.push({
      heading: boat.workLeft ? `Building a ${vessel}` : `A ${vessel} on shore`,
      tone: "water",
      notes: [{ detail, links: launching }],
    });
  }
  if (living && trek?.caravan) {
    const { stores, drinks, course, trade, coastAt, orchard, seekingBed } = trek.caravan;
    const links = [atHour("Departure", trek.since, trek.leaderId)];
    const stop = road?.stop?.index ?? 0;
    const origin = trade?.returning && road ? road.course[stop] : trek.from;
    const details = [`From ${coordinates(origin)}`];
    let heading = "Overland caravan";
    if (trade && road) {
      heading = trade.returning ? "Returning from trade" : "Trading caravan";
      const end = trade.returning ? road.course.length - 1 : stop;
      details.push(
        `To ${coordinates(road.course[end])}`,
        `${count(Math.abs(trade.index - end), "step")} left`,
      );
      if (trade.waitedAt != null) links.push(atHour("Waited for trade", trade.waitedAt, person.id));
      if (trade.missedAt != null) links.push(atHour("Missed visit", trade.missedAt, person.id));
    } else {
      details.push(`Now ${coordinates(person.at)}`, count(course.length - 1, "step"));
    }
    details.push(count(stores.length, "dried portion"), count(drinks, "drink"));
    if (trek.food) {
      details.push(`Fresh portion from ${world.patches[trek.food.patchId].name}`);
      links.push(atHour("Packed", trek.food.packedAt));
    }
    if (stores.length) {
      const first = stores[0];
      details.push(`Next spoilage H${first.spoilsAt}`);
      if (first.driedAt != null) links.push(atHour("Dried fruit", first.driedAt));
    }
    if (coastAt != null) links.push(atHour("Reached coast", coastAt));
    const planting = orchard != null && world.patches[orchard].orchard;
    if (planting) {
      links.push(atHour("Planted orchard", planting.sownAt, planting.growerId));
      if (world.tick < planting.ripeAt) details.push(`Fruit due H${planting.ripeAt}`);
    }
    if (seekingBed) details.push("Looking for a bed");
    stories.push({ heading, tone: "trail", notes: [{ detail: details.join(" · "), links }] });
  } else if (living && trek) {
    const companion = trek.partnerId != null ? world.people[trek.partnerId] : undefined;
    const patch = trek.food && world.patches[trek.food.patchId];
    const ration = trek.food
      ? ` ${patch ? `One portion from ${patch.name}` : "A trail ration"} packed. It spoils at H${trek.food.spoilsAt}.`
      : " No packed ration left.";
    const leading = trek.leaderId === person.id;
    const party = companion
      ? leading
        ? `Leading ${companion.name}. `
        : `With ${companion.name}, who leads. `
      : "";
    const links = [atHour("Departure", trek.since, trek.leaderId)];
    if (companion) links.push({ label: `Read ${companion.name}’s account`, person: companion.id });
    if (trek.food && trek.food.packedAt !== trek.since)
      links.push(atHour("Ration packed", trek.food.packedAt));
    const from = trek.fromCamp ? `camp at ${coordinates(trek.from)}` : coordinates(trek.from);
    const drink = trek.waterFrom ? ` Carrying one drink from ${coordinates(trek.waterFrom)}.` : "";
    const water = trek.lastWater != null ? ` Last saw fresh water at H${trek.lastWater}.` : "";
    let heading = trek.partnerId != null ? "Expedition on foot" : "Looking for a new home";
    let progress = "";
    if (trek.exploration) {
      const { home, trailAtDeparture, turnedAt } = trek.exploration;
      const added = (person.trailLength ?? person.trail?.length ?? 0) - trailAtDeparture;
      heading = turnedAt == null ? "Exploring on foot" : `Returning to ${coordinates(home)}`;
      progress = ` Added ${added} new ${added === 1 ? "step" : "steps"} to the trail.`;
      if (turnedAt != null) links.push(atHour("Turned home", turnedAt));
    }
    stories.push({
      heading,
      tone: "trail",
      notes: [
        { detail: `${party}Set out from ${from}.${progress}${ration}${drink}${water}`, links },
      ],
    });
  }
  if (road) {
    const { course, mapperId, mappedAt, teacherId, learnedAt, stop } = road;
    const links = [atHour(`Mapped by ${world.people[mapperId].name}`, mappedAt, mapperId)];
    if (teacherId != null && learnedAt != null)
      links.push(atHour(`Taught by ${world.people[teacherId].name}`, learnedAt, teacherId));
    if (stop)
      links.push(
        atHour(`Resident seen at ${coordinates(course[stop.index])}`, stop.seenAt, mapperId),
      );
    if (road.boughtAt != null) links.push(atHour("Last purchase here", road.boughtAt, person.id));
    stories.push({
      heading: "Remembered road",
      tone: "trail",
      notes: [
        {
          detail: `${coordinates(course[0])} to ${coordinates(course[course.length - 1])} · ${count(course.length - 1, "step")}`,
          links,
        },
      ],
    });
  }
  if (knownWells?.length) {
    stories.push({
      heading: "Known wells",
      tone: "water",
      notes: [
        {
          detail: `${count(knownWells.length, "well")} · Last discovered at ${coordinates(knownWells[knownWells.length - 1])}`,
          links: [{ label: "Well sightings", history: "Found groundwater" }],
        },
      ],
    });
  }
  if (living && pressure) {
    const { witnesses, site, since, portions } = pressure;
    stories.push({
      heading: "Short of room",
      tone: "trail",
      notes: [
        {
          detail: `At ${coordinates(site)}, saw ${witnesses} other ${witnesses === 1 ? "person" : "people"} and ${portions} ${portions === 1 ? "portion" : "portions"} nearby. Looking for room once food can be packed.`,
          links: [atHour("Remembered shortage", since)],
        },
      ],
    });
  }
  const drying = fruitDrying(world, person);
  if (drying) stories.push(drying);
  if (person.cloak) {
    const { bank, cutAt, wovenAt, hoursLeft, lastWornAt, timberAt } = person.cloak;
    const links = [atHour(`Cut reeds at ${coordinates(bank)}`, cutAt)];
    if (wovenAt != null) links.push(atHour("Wove and padded the cloak", wovenAt));
    if (timberAt != null) links.push(atHour("Kept working on the timber trail", timberAt));
    if (lastWornAt != null && lastWornAt !== timberAt)
      links.push(atHour(hoursLeft ? "Last worn in snow" : "Padding wore through", lastWornAt));
    const detail =
      wovenAt == null
        ? "One bundle of reed fiber. Still needs an hour of weaving under a roof."
        : hoursLeft
          ? `${count(hoursLeft, "hour")} of insulation left. Snow costs no extra fatigue.`
          : "The padding has worn through. Snow costs extra fatigue again.";
    stories.push({ heading: "Reed cloak", notes: [{ detail, links }] });
  }
  if (person.rackMaking) {
    const { splitAt, lesson, study, builtAt } = person.rackMaking;
    const links: Link[] = [];
    if (splitAt != null) links.push(atHour("Split a pole", splitAt));
    if (lesson)
      links.push(
        atHour(
          `Learned from ${world.people[lesson.teacherId].name}`,
          lesson.tick,
          lesson.teacherId,
        ),
      );
    if (study)
      links.push(
        atHour("Studied the rack’s brace", study.tick),
        atHour(`Rack by ${world.people[study.makerId].name}`, study.builtAt, study.makerId),
      );
    if (builtAt != null) links.push(atHour("My latest rack", builtAt));
    stories.push({
      heading: "Making drying racks",
      notes: [
        {
          detail:
            builtAt != null
              ? "Braced a spare pole against the beam to dry two portions at once."
              : "Knows how to brace a pole. Has yet to build a working rack.",
          links,
        },
      ],
    });
  }
  if (!pursuit) return stories;
  const aspiration = purpose[pursuit.aim];
  if (aspiration) {
    const notes: Note[] = [
      { detail: aspiration, links: [atHour("Chose this aim", pursuit.since)] },
    ];
    if (pursuit.curiosity) {
      const { water, seenAt } = pursuit.curiosity;
      notes.push({
        label: "What caught my eye",
        detail: `Fresh water at ${coordinates(water)}. Could I find food farther along a bank?`,
        links: [atHour("First wondered", seenAt)],
      });
    }
    stories.push({ heading: "Aspiration", notes });
  }
  const notes: Note[] = [];
  for (const skill of skills) {
    const experience = pursuit[skill];
    if (!experience) continue;
    const { lesson, practice, practicedAt } = experience;
    const links: Link[] = [];
    if (lesson) {
      const mentor = world.people[lesson.teacherId];
      links.push(atHour(mentor ? `Lesson from ${mentor.name}` : "Lesson", lesson.tick));
      if (mentor)
        links.push(atHour(`${mentor.name}’s own practice`, lesson.practicedAt, mentor.id));
    }
    if (practicedAt != null) links.push(atHour("My practice", practicedAt));
    const detail = practice
      ? `${practice} recorded ${practice === 1 ? "practice" : "practices"}.`
      : "Heard the lesson; hasn’t tried it yet.";
    notes.push({ label: crafts[skill], detail, links });
  }
  const pupils: { pupil: Person; skill: keyof typeof crafts; tick: number }[] = [];
  for (const pupil of world.people) {
    if (!pupil.pursuit) continue;
    for (const skill of skills) {
      const lesson = pupil.pursuit[skill]?.lesson;
      if (lesson?.teacherId === person.id) pupils.push({ pupil, skill, tick: lesson.tick });
    }
  }
  pupils.sort((a, b) => b.tick - a.tick);
  if (pupils.length) {
    const links = pupils
      .slice(0, 3)
      .map(({ pupil, skill, tick }) => atHour(`${pupil.name} · ${crafts[skill]}`, tick, pupil.id));
    if (pupils.length > 3)
      links.push({ label: "Search all lessons taught", history: "Taught a skill" });
    notes.push({ label: "Lessons I gave", links });
  }
  if (notes.length) stories.push({ heading: "Skills and lessons", notes });
  return stories;
}

let previous = "";
export function showLifeStory(
  root: HTMLElement,
  world: World,
  person: Person,
  living: boolean,
  extra?: Story,
) {
  const stories = lifeStory(world, person, living);
  if (extra) stories.push(extra);
  const current = JSON.stringify(stories);
  if (current === previous) return;
  previous = current;
  root.hidden = !stories.length;
  root.replaceChildren(
    ...stories.map(({ heading, tone, notes }) => {
      const section = document.createElement("section");
      section.className = "story-card";
      if (tone) section.dataset.tone = tone;
      const title = document.createElement("h3");
      title.textContent = heading;
      section.append(title);
      for (const { label, detail, links } of notes) {
        const note = document.createElement("div");
        note.className = "story-note";
        if (label) {
          const name = document.createElement("strong");
          name.textContent = label;
          note.append(name);
        }
        if (detail) {
          const summary = document.createElement("p");
          summary.textContent = detail;
          note.append(summary);
        }
        if (links.length) {
          const row = document.createElement("div");
          row.className = "story-links";
          for (const { label, hour, person, history } of links) {
            const button = document.createElement("button");
            button.type = "button";
            button.textContent = label;
            if (hour != null) button.dataset.hour = String(hour);
            if (person != null) button.dataset.relative = String(person);
            if (history) button.dataset.history = history;
            row.append(button);
          }
          note.append(row);
        }
        section.append(note);
      }
      return section;
    }),
  );
}
