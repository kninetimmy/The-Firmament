import { plotLink } from "./close-up-plots";
import { type Camp, type Cell, households, type Incident, type World } from "./model";
import { address } from "./settlements";

export type PortHistory = {
  site: Cell;
  origin: NonNullable<Camp["origin"]> & { partnerId: number };
  events: Incident[];
};

export type ChapterVisit = { personId: number; resume: () => void };

export function crew(world: World, { origin }: PortHistory) {
  return `${world.people[origin.leaderId].name} and ${world.people[origin.partnerId].name}`;
}

export function otherShore(
  root: HTMLElement,
  world: World,
  port: PortHistory,
  visit: (hour: number, site: Cell, chapter: ChapterVisit) => void,
  reopen: () => HTMLButtonElement[],
  directory: () => void,
) {
  const { site, origin, events } = port;
  function write(tag: "h3" | "p", text: string) {
    const node = document.createElement(tag);
    node.textContent = text;
    root.append(node);
  }
  const names = crew(world, port);
  write("h3", "The crossing");
  write("p", `${names} · From ${address(origin.from)} to ${address(site)}`);
  const labels: Record<string, string> = {
    PlannedCrossing: "Agreed to try",
    BoardedShip: "Boarded",
    Elected: "First council vote",
    Born: "First birth",
    LaidRoof: "First roof",
    SuppliedPort: "First delivery by sea",
  };
  const buttons = events.map(({ tick, personId, code, detail, kind }, index) => {
    if (tick >= origin.settledAt && (!index || events[index - 1].tick < origin.settledAt))
      write("h3", "The port");
    const launch = code === "PlannedCrossing" || code === "BoardedShip";
    const title = `${labels[code] ?? kind} · ${world.people[personId].name} · H${tick}`;
    return plotLink(
      root,
      title,
      () => {
        const scroll = root.scrollTop;
        visit(tick, launch ? origin.from : site, {
          personId,
          resume() {
            const buttons = reopen();
            root.scrollTop = scroll;
            buttons[index].focus({ preventScroll: true });
          },
        });
      },
      code === "FoundedPort" ? `${names} cleared a bed here.` : detail,
    );
  });
  write("p", `Residents at H${world.tick}: ${households(world, site).length}`);
  plotLink(root, "All ports", directory);
  return buttons;
}
