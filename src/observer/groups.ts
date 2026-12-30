import { tile } from "./art";
import { crewAtSea } from "./boat";
import { circumference, longitude } from "./frontier";
import { alive, campStatus, type Cell, element, isPlanet, type World } from "./model";

type Group = {
  at: Cell;
  names: string[];
  selected: boolean;
  inhabited: number;
  camps: number;
  ruins: number;
  wells: number;
  ships: number;
};

// Anchor a count to a real site or forager, never to an invented settlement.
export function groupNearby(world: World, selected: number, pixels: number, distant: boolean) {
  const groups: Group[] = [];
  // A matching anchor must be in this bin or one of its eight neighbours.
  // Whole columns around the planet keep the two sides of the seam adjacent.
  const period = circumference / tile;
  const wrap = isPlanet(world);
  const columns = Math.max(1, Math.floor((period * pixels) / 128));
  const width = wrap ? period / columns : 128 / pixels;
  const bins = new Map<number, Map<number, number[]>>();
  const column = (x: number) => (wrap ? ((x % columns) + columns) % columns : x);
  function nearby(at: Cell) {
    const x = Math.floor((at.x + period / 2) / width);
    const y = Math.floor((at.y * pixels) / 72);
    let first = groups.length;
    for (let row = y - 1; row <= y + 1; row++) {
      const cells = bins.get(row);
      if (!cells) continue;
      for (let col = x - 1; col <= x + 1; col++) {
        const candidates = cells.get(column(col));
        if (!candidates) continue;
        for (const index of candidates) {
          if (index >= first) break;
          const anchor = groups[index].at;
          const dx = anchor.x - at.x;
          const gap = wrap ? longitude(dx, period) : dx;
          if (Math.abs(gap) * pixels < 128 && Math.abs(anchor.y - at.y) * pixels < 72)
            first = index;
        }
      }
    }
    if (first < groups.length) return groups[first];
    const row = bins.get(y) ?? new Map<number, number[]>();
    bins.set(y, row);
    const bucket = row.get(column(x)) ?? [];
    bucket.push(groups.length);
    row.set(column(x), bucket);
    const group: Group = {
      at,
      names: [],
      selected: false,
      inhabited: 0,
      camps: 0,
      ruins: 0,
      wells: 0,
      ships: 0,
    };
    groups.push(group);
    return group;
  }
  const key = ({ x, y }: Cell) => `${x},${y}`;
  const homes = new Set<string>();
  for (const p of world.people) {
    if (!alive(p)) continue;
    if (p.base) homes.add(key(p.base.site));
    const group = nearby(p.at);
    group.names.push(p.name);
    if (crewAtSea(p, world.people)?.captainId === p.id) group.ships++;
    if (p.id === selected) group.selected = true;
  }
  // Let people and living settlements anchor badges before old ruins do.
  if (!distant) {
    const sites = (world.camps ?? [])
      // A water hole soon fills in. It never marks a region.
      .filter((camp) => camp.uses !== 0 || (camp.well && camp.well.stage !== "hole"))
      .map((camp) => ({
        site: camp.site,
        status:
          camp.well && camp.uses === 0
            ? camp.well.stage === "silted"
              ? ("ruins" as const)
              : ("wells" as const)
            : campStatus(camp, world.tick, homes.has(key(camp.site))),
      }));
    for (const { site, status } of sites) if (status !== "ruins") nearby(site)[status]++;
    for (const { site, status } of sites) if (status === "ruins") nearby(site).ruins++;
  }
  return groups;
}

export function openGroups(visit: (at: Cell) => void) {
  const layer = element("groups");
  let previous: World | undefined;
  let lastSelected = -1;
  let lastScale = 0;
  let lastDistant = false;
  let groups: Group[] = [];
  const markers: { group: Group; button: HTMLButtonElement }[] = [];
  // Where the badges stand on the screen, so that territory names can avoid them.
  const spots: Cell[] = [];
  return (
    world: World,
    selected: number,
    scale: number,
    origin: Cell,
    screen: { width: number; height: number },
    distant: boolean,
  ) => {
    const pixels = tile * scale;
    if (
      world !== previous ||
      selected !== lastSelected ||
      scale !== lastScale ||
      distant !== lastDistant
    ) {
      previous = world;
      lastSelected = selected;
      lastScale = scale;
      lastDistant = distant;
      groups = groupNearby(world, selected, pixels, distant);
    }
    let shown = 0;
    spots.length = 0;
    for (const group of groups) {
      const { at } = group;
      let left = Math.round(origin.x + (at.x + 0.5) * pixels);
      if (isPlanet(world))
        left = screen.width / 2 + longitude(left - screen.width / 2, circumference * scale);
      const top = Math.round(origin.y + (at.y + 0.5) * pixels);
      if (left < 0 || top < 0 || left > screen.width || top > screen.height) continue;
      const marker = markers[shown];
      const button = marker?.button ?? document.createElement("button");
      if (marker?.group !== group) {
        const { names, selected, inhabited, camps, ruins, wells, ships } = group;
        button.type = "button";
        button.className = selected ? "group selected" : "group";
        const count = names.length;
        const people = count ? `${count} ${count === 1 ? "person" : "people"}` : "";
        const homes = inhabited ? `${inhabited} home ${inhabited === 1 ? "camp" : "camps"}` : "";
        const other = camps
          ? `${camps} ${inhabited ? "other " : ""}${camps === 1 ? "camp" : "camps"}`
          : "";
        const relics = ruins ? `${ruins} ${ruins === 1 ? "ruin" : "ruins"}` : "";
        const water = wells ? `${wells} ${wells === 1 ? "well" : "wells"}` : "";
        const vessels = ships ? `${ships} ${ships === 1 ? "ship" : "ships"}` : "";
        const description = [
          people,
          vessels,
          homes,
          camps && `${camps} ${camps === 1 ? "camp" : "camps"} without residents`,
          water,
          relics,
        ]
          .filter(Boolean)
          .join(", ");
        button.title = [description, names.join(", ")].filter(Boolean).join(" · ");
        button.setAttribute("aria-label", `${description} near ${at.x}, ${at.y}. Zoom in`);
        button.classList.toggle("ruins", !count && !inhabited && !camps && !wells);
        button.classList.toggle("populated", !!count);
        button.dataset.count = String(count);
        button.textContent = people;
        for (const line of [vessels, homes, other, water, relics]) {
          if (!line) continue;
          const label = document.createElement("small");
          label.textContent = line;
          button.append(label);
        }
        button.onclick = () => visit(at);
        if (!button.isConnected) layer.append(button);
        markers[shown] = { group, button };
      }
      button.style.transform = `translate(${left}px, ${top}px) translate(-50%, -50%)`;
      if (group.names.length) spots.push({ x: left, y: top });
      shown++;
    }
    while (markers.length > shown) markers.pop()?.button.remove();
    return spots;
  };
}
