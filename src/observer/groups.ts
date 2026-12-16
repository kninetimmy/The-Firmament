import { tile } from "./art";
import { circumference, longitude } from "./frontier";
import { alive, type Cell, element, isPlanet, type World } from "./model";

type Group = {
  at: Cell;
  names: string[];
  selected: boolean;
  camps: number;
  rings: number;
};

// Anchor a count to a real site or forager, never to an invented settlement.
function groupNearby(world: World, selected: number, pixels: number, distant: boolean) {
  const groups: Group[] = [];
  function nearby(at: Cell) {
    const match = groups.find((g) => {
      const dx = g.at.x - at.x;
      const gap = isPlanet(world) ? longitude(dx, circumference / tile) : dx;
      return Math.abs(gap) * pixels < (distant ? 128 : 62) && Math.abs(g.at.y - at.y) * pixels < 52;
    });
    if (match) return match;
    const group: Group = { at, names: [], selected: false, camps: 0, rings: 0 };
    groups.push(group);
    return group;
  }
  if (!distant) {
    for (const camp of world.camps ?? []) {
      const group = nearby(camp.site);
      if (world.tick - camp.lastUsed >= camp.decayHours) group.rings++;
      else group.camps++;
    }
  }
  for (const p of world.people) {
    if (!alive(p)) continue;
    const group = nearby(p.at);
    group.names.push(p.name);
    if (p.id === selected) group.selected = true;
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
      markers = groups.map(({ at, names, selected, camps, rings }, i) => {
        const button = markers[i]?.button ?? document.createElement("button");
        button.type = "button";
        button.className = selected ? "group selected" : "group";
        const count = names.length;
        const people = `${count} ${count === 1 ? "forager" : "foragers"}`;
        const sites = [
          camps && `${camps} camp${camps > 1 ? "s" : ""}`,
          rings && `${rings} stone ring${rings > 1 ? "s" : ""}`,
        ].filter(Boolean);
        const description = [count && people, ...sites].filter(Boolean).join(", ");
        button.title = [description, names.join(", ")].filter(Boolean).join(" · ");
        button.setAttribute("aria-label", `${description} near ${at.x}, ${at.y}. Zoom in`);
        button.textContent = count ? (distant ? people : String(count)) : "";
        if (sites.length) {
          const label = document.createElement("small");
          const site = camps && rings ? "site" : camps ? "camp" : "ring";
          label.textContent = `${camps + rings} ${site}${camps + rings > 1 ? "s" : ""}`;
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
