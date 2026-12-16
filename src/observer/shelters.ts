import { block, oval, stoneRing, surface } from "./art";
import { alive, type Corner, dependent, element, type ShelterPlot, type World } from "./model";

const corners: Corner[] = ["NW", "NE", "SE", "SW"];

export function drawBed(bed: ShelterPlot) {
  const g = surface(28, 28);
  oval(g, "#24393866", 14, 17, 13, 9);
  oval(g, "#bb8954", 14, 16, 12, 8);
  oval(g, "#dfb568", 13, 15, 10, 6);
  for (const [i, corner] of corners.entries()) {
    const fork = bed.forks.includes(corner);
    if (!fork && !bed.parts.some((p) => p.kind === "Post" && p.from === corner)) continue;
    const x = i === 0 || i === 3 ? 5 : 22;
    const y = i < 2 ? 5 : 22;
    block(g, "#493629", x - 1, y, 3, 5);
    block(g, "#e1a14c", x, y, 1, 4);
    block(g, "#493629", x - 2, y - 1, 5, 2);
    if (fork) {
      oval(g, "#38543a", x, y - 1, 3, 2);
      block(g, "#a3ba5a", x - 2, y - 2, 3, 1);
    } else block(g, "#ffda85", x - 1, y - 1, 3, 1);
  }

  // Draw from the high edge down the slope, then expose the supporting beam.
  const beam = bed.parts.find((p) => p.kind === "Beam");
  if (beam) {
    g.save();
    g.translate(14, 14);
    g.rotate((corners.indexOf(beam.from) * Math.PI) / 2);
    if (bed.covered) {
      block(g, "#314735", -11, -8, 22, 17);
      for (let row = 2; row >= 0; row--) {
        const y = row * 5 - 8;
        for (let x = -10; x < 10; x += 2) {
          const offset = (x + 10 + row * 2) % 3;
          block(g, "#334834", x, y, 2, 7 + offset);
          block(g, row === 2 ? "#668042" : "#829344", x, y, 2, 6 + offset);
          block(g, "#c1bd55", x, y, 1, 4 + offset);
        }
      }
    }
    block(g, "#482f24", -11, -10, 22, 3);
    block(g, "#d38540", -10, -10, 19, 1);
    for (const x of [-9, 8]) block(g, "#f4d286", x, -11, 1, 5);
    g.restore();
  }
  if (bed.gathered) {
    block(g, "#573b29", 9, 18, 12, 3);
    block(g, "#f0b262", 10, 18, 10, 1);
    oval(g, "#557540", 8, 18, 4, 2);
    block(g, "#aec94f", 6, 17, 4, 1);
  }
  return g.canvas;
}

function inspectTimber(world: World, id: number) {
  const cuts = world.fellings;
  element("timber").hidden = !cuts;
  if (!cuts) return;
  const { wedgeAt, timberFrom, name } = world.people[id];
  const last = cuts.findLast((c) => c.personId === id);
  const load = timberFrom ? `Carrying a pole from (${timberFrom.x}, ${timberFrom.y}).` : "";
  const tool = wedgeAt === undefined ? `${name} has yet to discover the wedge.` : "";
  element("wood-status").textContent =
    `${cuts.length} ${cuts.length === 1 ? "tree" : "trees"} cut across the valley and beyond. ${load || tool}`;
  const lesson = element("wood-lesson");
  lesson.hidden = wedgeAt === undefined;
  if (wedgeAt !== undefined) {
    lesson.textContent = `Wedge · H${wedgeAt}`;
    lesson.dataset.hour = String(wedgeAt);
  }
  const cut = element("wood-cut");
  cut.hidden = !last;
  if (last) {
    cut.dataset.hour = String(last.tick);
    cut.textContent = `Last cut · H${last.tick}`;
  }
}

export function inspectBed(world: World, id: number) {
  const food = world.people[id].provision;
  element("provision").hidden = !food;
  if (food) {
    const { packedAt, storedAt, patchId, spoilsAt } = food;
    element("food-heading").textContent = storedAt ? "Under the home roof" : "Carrying home";
    element("food-stock").textContent =
      `1 portion from ${world.patches[patchId].name} · Spoils at H${spoilsAt}`;
    const packed = element("food-packed");
    packed.dataset.hour = String(packedAt);
    packed.textContent = `Packed · H${packedAt}`;
    const stored = element("food-stored");
    stored.hidden = !storedAt;
    if (storedAt) {
      stored.dataset.hour = String(storedAt);
      stored.textContent = `Stored · H${storedAt}`;
    }
  }
  const young = dependent(world, world.people[id]);
  if (young) element("timber").hidden = true;
  else inspectTimber(world, id);
  element("locate-bed").hidden = young;
  const bed = world.shelters?.[id];
  element("shelter").hidden = !bed;
  if (!bed) return;
  const { lesson, base } = world.people[id];
  const record = element("students");
  record.textContent = `Learned from ${world.people[id].name}: `;
  record.hidden = true;
  for (const p of world.people) {
    if (p.lesson?.teacherId !== id) continue;
    if (!record.hidden) record.append(", ");
    record.hidden = false;
    const link = document.createElement("button");
    link.type = "button";
    link.dataset.hour = String(p.lesson.tick);
    link.textContent = `${p.name} · H${p.lesson.tick}`;
    record.append(link);
    if (!alive(p)) record.append(` (died H${p.goal.since})`);
  }
  const camp = world.camps?.find((c) => c.site.x === base?.site.x && c.site.y === base.site.y);
  element("camp-work").hidden = !camp?.shelter;
  if (camp?.shelter) {
    const { covered, parts } = camp.shelter;
    const ruins = world.tick - camp.lastUsed >= camp.decayHours;
    element("camp-art").replaceChildren(ruins ? stoneRing(true) : drawBed(camp.shelter));
    element("camp-roof").textContent = ruins
      ? "Stone ring"
      : covered
        ? "Shared roof"
        : parts.length
          ? "Shared frame"
          : "Cleared bed";
    showWork(world, camp.shelter, "camp");
  }
  const state = bed.covered ? "Roofed" : bed.parts.length ? "Open frame" : "Tree cover";
  element("bed-art").replaceChildren(drawBed(bed));
  element("bed-name").textContent = `${state} · Locate (${bed.site.x}, ${bed.site.y})`;
  showWork(world, bed, "bed");
  const when = element("lesson-hour");
  when.hidden = !lesson;
  if (lesson) {
    when.dataset.hour = String(lesson.tick);
    when.textContent = `H${lesson.tick}`;
    element("bed-lesson").textContent =
      lesson.teacherId === null
        ? "Noticed a limb caught between two tree forks."
        : lesson.practiced
          ? `Practiced supporting a roof with ${world.people[lesson.teacherId].name}.`
          : `Watched ${world.people[lesson.teacherId].name} lay a roof.`;
  } else {
    delete when.dataset.hour;
    element("bed-lesson").textContent = "Has yet to learn how to support a roof.";
  }
}

function showWork(world: World, bed: ShelterPlot, prefix: "camp" | "bed") {
  const forks = bed.forks.length ? `Tree forks: ${bed.forks.join(", ")}` : "No tree forks";
  const stock = `${bed.branches} ${bed.branches === 1 ? "bough" : "boughs"} left`;
  element(`${prefix}-stock`).textContent =
    `${forks} · ${stock}${bed.gathered ? " · 1 gathered" : ""}`;
  const rows = bed.parts.map(({ kind, from, to, builderId, tick }) => {
    const row = document.createElement("li");
    const label = document.createElement("b");
    label.textContent = `${kind} · ${from === to ? from : `${from}–${to}`}`;
    const hour = document.createElement("button");
    hour.type = "button";
    hour.dataset.hour = String(tick);
    hour.textContent = `H${tick}`;
    hour.setAttribute("aria-label", `Revisit ${kind.toLowerCase()} at hour ${tick}`);
    row.append(label, world.people[builderId].name, hour);
    return row;
  });
  element(`${prefix}-parts`).replaceChildren(...rows);
}
