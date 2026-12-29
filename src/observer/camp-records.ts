import {
  campLabel,
  campStatus,
  type Cell,
  element,
  vanished,
  wellState,
  type World,
} from "./model";

export function openCampRecords(current: () => World, locate: (site: Cell) => void) {
  const details = element("camp-records") as HTMLDetailsElement;
  const list = element("camp-list");
  const rows: ReturnType<typeof addRow>[] = [];
  function addRow(site: Cell) {
    const button = document.createElement("button");
    button.type = "button";
    button.onclick = () => locate(site);
    const heading = document.createElement("strong");
    const origin = document.createElement("span");
    const history = document.createElement("span");
    button.append(heading, origin, history);
    list.append(button);
    return { button, heading, origin, history };
  }

  function text(node: HTMLElement, value: string) {
    if (node.textContent !== value) node.textContent = value;
  }

  const key = ({ x, y }: Cell) => `${x},${y}`;
  function addName(groups: Map<string, string>, site: Cell, name: string) {
    const id = key(site);
    const names = groups.get(id);
    groups.set(id, names ? `${names}, ${name}` : name);
  }

  function update() {
    const { camps = [], people, tick, rememberedSites } = current();
    const hidden = camps.every(vanished);
    if (details.hidden !== hidden) details.hidden = hidden;
    if (!details.open) return;
    for (const { button } of rows.slice(camps.length)) {
      if (!button.hidden) button.hidden = true;
    }
    if (hidden) return;

    const bases = new Map<string, string>();
    const memories = new Map<string, string>();
    for (const person of people) {
      if (person.base) addName(bases, person.base.site, person.name);
      const sites = rememberedSites?.[person.id] ?? person.sites?.map((s) => s.site) ?? [];
      for (const site of sites) addName(memories, site, person.name);
    }
    camps.forEach((camp, i) => {
      const { site, lastUsed, uses, well, builderId, founded } = camp;
      rows[i] ??= addRow(site);
      const { button, heading, origin, history } = rows[i];
      const gone = vanished(camp);
      if (button.hidden !== gone) button.hidden = gone;
      if (gone) return;
      const ruins = campStatus(camp, tick, false) === "ruins";
      button.classList.toggle("ruin", ruins);
      if (well && uses === 0) {
        text(heading, `${campLabel(camp, tick)} (${site.x}, ${site.y}) · Locate`);
        text(origin, `Dug by ${people[well.diggerId].name} at H${well.dugAt}`);
        text(history, wellState(well)?.condition ?? "Fresh water");
        return;
      }
      const id = key(site);
      const based = bases.get(id);
      const names = memories.get(id);
      const kind = ruins
        ? "Stone ring"
        : camp.shelter?.covered
          ? "Roofed camp"
          : based
            ? "Base"
            : "Camp";
      text(heading, `${camp.debris ? "Fallen frame" : kind} (${site.x}, ${site.y}) · Locate`);
      text(origin, `First cleared by ${people[builderId].name} at H${founded}`);
      text(
        history,
        `${uses} ${uses === 1 ? "use" : "uses"} · Last used H${lastUsed} · ` +
          (based ? `Base for ${based}` : names ? `Remembered by ${names}` : "Nobody remembers"),
      );
    });
  }
  details.ontoggle = update;
  return update;
}
