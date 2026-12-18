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
type Link = { label: string; hour?: number; person?: number; history?: string };
type Note = { label?: string; detail?: string; links: Link[] };
type Story = { heading: string; tone?: "water" | "trail"; notes: Note[] };

const coordinates = ({ x, y }: Cell) => `(${x}, ${y})`;
const atHour = (label: string, hour: number, person?: number): Link => ({
  label: `${label} · H${hour}`,
  hour,
  person,
});

export function lifeStory(world: World, person: Person, living: boolean) {
  const stories: Story[] = [];
  const { pressure, trek, voyage, boat, pursuit } = person;
  const vessel = boat?.timber ? "dugout" : "boat";
  if (living && voyage) {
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
  if (living && trek) {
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
      const added = (person.trail?.length ?? 0) - trailAtDeparture;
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
export function showLifeStory(root: HTMLElement, world: World, person: Person, living: boolean) {
  const stories = lifeStory(world, person, living);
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
