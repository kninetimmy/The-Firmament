import { atHour, coordinates, type Link, type Note, type Story } from "./life-story";
import type { FieldBlade, Person, World } from "./model";

export function edgeCondition({ capacity, uses }: FieldBlade) {
  const left = capacity - uses;
  return left ? `${left} of ${capacity} uses left` : `Dull after ${uses} rows`;
}

export function copperStory(world: World, person: Person): Story | undefined {
  const batch = world.events?.findLast((e) => e.personId === person.id && e.smelt)?.smelt;
  const work = world.events?.findLast((e) => e.personId === person.id && e.blade);
  const { streak, rock, smelting } = person;
  if (!batch && !streak && !smelting && !work) return;
  const notes: Note[] = [];
  if (work?.blade) {
    const { bead, made, repair, lastUse } = work.blade;
    const links = [
      atHour(`${world.people[bead.personId].name} smelted the bead`, bead.tick, bead.personId),
      atHour(`${world.people[made.personId].name} made the blade`, made.tick, made.personId),
    ];
    if (repair)
      links.push(
        atHour(`${world.people[repair.personId].name} repaired it`, repair.tick, repair.personId),
      );
    if (lastUse)
      links.push(
        atHour(
          `${world.people[lastUse.personId].name} thinned a row`,
          lastUse.tick,
          lastUse.personId,
        ),
      );
    notes.push({
      label: `${work.kind} · H${work.tick}`,
      detail: `${edgeCondition(work.blade)} · ${work.detail}`,
      links,
    });
  }
  if (streak) {
    const links = [atHour("Examined the streak", streak.seenAt)];
    if (streak.spentAt != null) links.push(atHour("Found no more rock", streak.spentAt));
    if (rock) links.push(atHour(`Dug one load for ${coordinates(rock.camp)}`, rock.dugAt));
    notes.push({ label: `Green streak at ${coordinates(streak.site)}`, links });
  }
  if (smelting) {
    const { firstBeadAt, lesson } = smelting;
    const links: Link[] = [];
    if (lesson) {
      const name = world.people[lesson.teacherId].name;
      links.push(
        atHour(`Lesson from ${name}`, lesson.tick),
        atHour(`${name}’s first bead`, lesson.beadAt, lesson.teacherId),
      );
    }
    if (firstBeadAt != null) links.push(atHour("My first bead", firstBeadAt));
    notes.push({ label: "Smelting", links });
  }
  if (batch) {
    const { load, fuel, cut, practiceAt } = batch;
    const { sight, diggerId, dugAt, deliveredAt } = load;
    const digger = world.people[diggerId].name;
    const links = [
      atHour(`${digger} saw the streak at ${coordinates(sight.site)}`, sight.seenAt, diggerId),
      atHour(`${digger} dug the rock`, dugAt, diggerId),
    ];
    if (deliveredAt != null)
      links.push(
        atHour(`${digger} delivered it at ${coordinates(load.camp)}`, deliveredAt, diggerId),
      );
    if (cut)
      links.push(
        atHour(
          `${world.people[cut.personId].name} cut the tree at ${coordinates(cut.site)}`,
          cut.tick,
          cut.personId,
        ),
      );
    links.push(
      atHour(
        `${world.people[fuel.supplierId].name} stored the pole`,
        fuel.storedAt,
        fuel.supplierId,
      ),
    );
    if (practiceAt != null) links.push(atHour("Earlier pottery firing", practiceAt));
    notes.push({
      label: `${batch.bead ? "One copper bead" : "No metal"} · H${batch.tick}`,
      detail:
        batch.charcoalAt == null
          ? "One load of rock, one spare pole for charcoal and one hour at the pit."
          : `One load of rock and one hour using charcoal saved at H${batch.charcoalAt}.`,
      links,
    });
  }
  const heading = work
    ? "Copper field blade"
    : batch || smelting
      ? "At the firing pit"
      : "Prospecting";
  return { heading, notes };
}
