import type { Container } from "pixi.js";
import { tile } from "./art";
import { type Cell, element, type World } from "./model";
import { plotKey } from "./plot-art";
import {
  address,
  claimants,
  claimLabel,
  count,
  type Territory,
  type TerritoryIndex,
  territoryIndex,
} from "./territories";
import { type Box, openTerritoryMap, type Size } from "./territory-map";

export type TerritoryActions = {
  // Bring an area into view, in map units.
  frame: (middle: Cell, width: number, height: number) => void;
  record: (seat: string) => void;
  revisit: (hour: number, id: number, seat: Cell) => void;
  all: () => void;
};
type Pin = { seat: string } | { site: Cell; building?: () => void };

export function swatch(ink: string) {
  const mark = document.createElement("i");
  mark.className = "swatch";
  mark.style.background = ink;
  return mark;
}

// One button turns the borders on. The card below it explains the colors, then
// whichever plot or name the viewer picks.
export function openTerritories(scene: Container, planet: boolean, actions: TerritoryActions) {
  const toggle = element("territories");
  const card = element("territory-card");
  const title = element("territory-title");
  const record = element("territory-record");
  const names = element("territory-names");
  const groups = element("groups");
  const controls = [toggle, card, ...["news", "plus", "minus", "fit"].map(element)];
  element("territory-layer").hidden = false;
  let world: World | undefined;
  let selected = 0;
  let on = false;
  let pin: Pin | undefined;
  let hovered: Cell | undefined;
  let note = "";
  let written: { index: TerritoryIndex; pin?: Pin } | undefined;
  let covered: (Size & { boxes: Box[] }) | undefined;

  const borders = openTerritoryMap(scene, planet, names, (territory, small) => {
    const { seat, box } = territory;
    pin = { seat: territory.key };
    card.hidden = false;
    // Like a people count, a name too small to show its ground zooms to it.
    if (small)
      actions.frame(
        {
          x: (seat.x + (box.left + box.right) / 2) * tile,
          y: (seat.y + (box.top + box.bottom) / 2) * tile,
        },
        (box.right - box.left) * tile,
        (box.bottom - box.top) * tile,
      );
    refresh();
  });

  function paragraph(text: string) {
    const p = document.createElement("p");
    p.textContent = text;
    return p;
  }

  function link(label: string, choose: () => void) {
    const button = document.createElement("button");
    button.type = "button";
    button.textContent = label;
    button.onclick = choose;
    return button;
  }

  function heading(territory: Territory) {
    const name = document.createElement("h3");
    name.append(swatch(territory.ink), territory.name);
    return name;
  }

  function overview({ list, ground }: TerritoryIndex) {
    title.textContent = "Territories";
    if (!list.length)
      return [
        paragraph("Nobody has named a territory yet."),
        paragraph("Borders will appear here after two residents vote to claim their ground."),
      ];
    const all = link("All territories", actions.all);
    const active = list.filter((t) => t.plots.length).length;
    if (!active) return [paragraph("Every territory has lapsed. Nobody claims any ground."), all];
    let contested = 0;
    for (const here of ground.values()) if (here.length > 1) contested++;
    const key = document.createElement("div");
    key.className = "territory-key";
    for (const kind of ["Claimed", "Contested"]) {
      const item = document.createElement("span");
      item.className = kind.toLowerCase();
      item.textContent = kind;
      key.append(item);
    }
    const plots = count(ground.size, "plot");
    return [
      paragraph(
        `${count(active, "territory", "territories")} · ${plots}${contested ? ` · ${contested} contested` : ""}`,
      ),
      key,
      paragraph("Select a name or plot to see who voted."),
      all,
    ];
  }

  function plot(now: World, site: Cell, building?: () => void) {
    const here = claimants(now, site);
    const voter = (id: number) => now.people[id].name;
    title.textContent =
      here.length > 1 ? "Contested plot" : here.length ? "Claimed plot" : "Unclaimed plot";
    const rows: HTMLElement[] = [
      paragraph(here.length ? `At ${address(site)}` : `Nobody claims ${address(site)}.`),
    ];
    for (const { territory, claim } of here) {
      const { markedAt, personId, secondId } = claim;
      rows.push(
        heading(territory),
        paragraph(
          `${voter(personId)} proposed this claim at H${markedAt}. ${voter(secondId)} seconded it.`,
        ),
        link(`Revisit the vote · H${markedAt}`, () =>
          actions.revisit(markedAt, personId, territory.seat),
        ),
        link("Settlement record", () => actions.record(territory.key)),
      );
    }
    if (building) rows.push(link("Inspect this plot", building));
    return rows;
  }

  function town(now: World, territory: Territory) {
    const { claims, contested, foundedAt, founderId, witnessId, key, seat } = territory;
    const voter = (id: number) => now.people[id].name;
    title.textContent = "Territory";
    return [
      heading(territory),
      paragraph(
        claims.length
          ? `${count(claims.length, "plot")} claimed${contested ? ` · ${contested} contested` : ""}`
          : "Claims lapsed. Nobody holds ground in this name.",
      ),
      paragraph(
        `${voter(founderId)} proposed the name at H${foundedAt}. ${voter(witnessId)} seconded it.`,
      ),
      link(`Revisit the naming · H${foundedAt}`, () => actions.revisit(foundedAt, founderId, seat)),
      link("Settlement record", () => actions.record(key)),
    ];
  }

  // Where the controls cover the map, so that names can avoid them.
  function measure({ width, height }: Size) {
    const frame = names.getBoundingClientRect();
    const boxes: Box[] = [];
    for (const control of controls) {
      const box = control.getBoundingClientRect();
      if (!box.width) continue;
      // The ground readout shares the button's row on a narrow map.
      const row = control === toggle && width < 660;
      boxes.push({
        x: row ? width / 2 : (box.left + box.right) / 2 - frame.left,
        y: (box.top + box.bottom) / 2 - frame.top,
        width: row ? width : box.width,
        height: box.height,
      });
    }
    return { width, height, boxes };
  }

  // Rewrite the card only for a new choice or a new claim, so that an hour
  // passing never takes the keyboard focus from one of its links.
  function refresh() {
    if (!on || !world) return;
    covered = undefined;
    const index = territoryIndex(world);
    // An earlier hour may predate the chosen name.
    if (pin && "seat" in pin && !index.seats.has(pin.seat)) pin = undefined;
    const chosen = pin && "seat" in pin ? index.seats.get(pin.seat) : undefined;
    const site = pin && "site" in pin ? pin.site : undefined;
    const own = world.people[selected].allegiance?.seat;
    borders.update(index, chosen?.key, own && plotKey(own), site);
    note = hovered ? claimLabel(world, hovered) : "";
    if (card.hidden || (written?.index === index && written.pin === pin)) return;
    written = { index, pin };
    record.replaceChildren(
      ...(chosen
        ? town(world, chosen)
        : pin && "site" in pin
          ? plot(world, pin.site, pin.building)
          : overview(index)),
    );
  }

  function close() {
    pin = undefined;
    card.hidden = true;
    refresh();
  }

  toggle.onclick = () => {
    on = !on;
    pin = hovered = undefined;
    note = "";
    toggle.setAttribute("aria-pressed", String(on));
    names.hidden = card.hidden = !on;
    groups.classList.toggle("counts", on);
    if (on) refresh();
    else borders.clear();
  };
  element("territory-close").onclick = () => {
    close();
    toggle.focus();
  };
  // Let a short card scroll without zooming the map behind it.
  card.onwheel = (e) => e.stopPropagation();

  return {
    update(next: World, id: number) {
      world = next;
      selected = id;
      refresh();
    },
    draw(scale: number, screen: Size, badges: Cell[]) {
      if (!on) return;
      // Reading a position can force a layout. Do it after a change, not every frame.
      if (covered?.width !== screen.width || covered.height !== screen.height)
        covered = measure(screen);
      borders.draw(scale, screen, badges, covered.boxes);
    },
    hover(point?: Cell) {
      hovered = on && point ? borders.pick(point.x, point.y, 0) : undefined;
      note = hovered && world ? claimLabel(world, hovered) : "";
    },
    // Claims answer before the buildings on them, which stay one tap away.
    tap({ x, y, slack }: Cell & { slack: number }, building?: () => void) {
      if (!on) return false;
      const site = borders.pick(x, y, slack);
      if (!site) {
        if (pin) close();
        return false;
      }
      pin = { site, building };
      card.hidden = false;
      refresh();
      return true;
    },
    get note() {
      return note;
    },
  };
}
