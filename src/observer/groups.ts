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
  function nearby(at: Cell) {
    const match = groups.find((g) => {
      const dx = g.at.x - at.x;
      const gap = isPlanet(world) ? longitude(dx, circumference / tile) : dx;
      return Math.abs(gap) * pixels < 128 && Math.abs(g.at.y - at.y) * pixels < 72;
    });
    if (match) return match;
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
    const sites = (world.camps ?? []).map((camp) => ({
      site: camp.site,
      status:
        camp.well && camp.uses === 0
          ? ("wells" as const)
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
  let markers: { at: Cell; button: HTMLButtonElement }[] = [];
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
      const groups = groupNearby(world, selected, pixels, distant);
      for (const marker of markers.slice(groups.length)) marker.button.remove();
      markers = groups.map(({ at, names, selected, inhabited, camps, ruins, wells, ships }, i) => {
        const button = markers[i]?.button ?? document.createElement("button");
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
        button.textContent = people;
        for (const line of [vessels, homes, other, water, relics]) {
          if (!line) continue;
          const label = document.createElement("small");
          label.textContent = line;
          button.append(label);
        }
        button.onclick = () => visit(at);
        if (!button.isConnected) layer.append(button);
        return { at, button };
      });
    }
    for (const { at, button } of markers) {
      let left = Math.round(origin.x + (at.x + 0.5) * pixels);
      if (isPlanet(world))
        left = screen.width / 2 + longitude(left - screen.width / 2, circumference * scale);
      const top = Math.round(origin.y + (at.y + 0.5) * pixels);
      button.hidden = left < 0 || top < 0 || left > screen.width || top > screen.height;
      button.style.transform = `translate(${left}px, ${top}px) translate(-50%, -50%)`;
    }
  };
}
