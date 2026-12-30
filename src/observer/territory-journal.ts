import { alive, type Camp, type Person, type World } from "./model";
import { plotKey } from "./plot-art";
import {
  address,
  claimants,
  count,
  members,
  standing,
  supportsTerritories,
  territoryIndex,
  together,
} from "./territories";

// The live map draws every claim. A town's record starts with its latest votes.
const recent = 5;

export function showStanding(root: HTMLElement, world: World, person: Person) {
  root.hidden = !supportsTerritories(world);
  if (root.hidden) return;
  const { here, pledge } = standing(world, person);
  function row(term: string, ...content: (string | HTMLElement)[]) {
    const line = document.createElement("div");
    const label = document.createElement("dt");
    label.textContent = term;
    const value = document.createElement("dd");
    value.append(...content);
    line.append(label, value);
    return line;
  }
  function link(text: string, data: { seat?: string; hour?: string }) {
    const button = document.createElement("button");
    button.type = "button";
    button.textContent = text;
    Object.assign(button.dataset, data);
    return button;
  }
  const rows = [
    pledge
      ? row(
          "Belongs to",
          pledge.former ? "Formerly " : "",
          link(pledge.name, { seat: pledge.seat }),
          pledge.former ? "" : pledge.abroad ? " · Abroad" : "",
          " · ",
          link(`Pledged H${pledge.since}`, { hour: String(pledge.since) }),
        )
      : row("Belongs to", "No territory"),
  ];
  if (alive(person)) {
    const places = here.flatMap(({ territory }, i) => [
      i ? " and " : "",
      link(territory.name, { seat: territory.key }),
    ]);
    rows.push(
      row(
        "Currently in",
        ...(here.length ? [here.length > 1 ? "Contested · " : "", ...places] : ["Unclaimed"]),
      ),
    );
  }
  root.replaceChildren(...rows);
}

export function territoryTrace(
  world: World,
  camp: Camp,
  write: (tag: "h3" | "p", text: string) => void,
  link: (label: string, hour: number, id: number, detail?: string) => void,
) {
  if (!camp.territory) return;
  const { name, claims, foundedAt, founderId, witnessId } = camp.territory;
  const key = plotKey(camp.site);
  const people = members(world).get(key) ?? 0;
  const contested = territoryIndex(world).seats.get(key)?.contested ?? 0;
  const voter = (id: number) => world.people[id].name;
  write("h3", `Territory · ${name}`);
  write(
    "p",
    claims.length
      ? `${count(claims.length, "plot")} claimed${contested ? ` · ${contested} contested` : ""} · ` +
          `${count(people, "member")}, at home or abroad`
      : `Claims lapsed · ${count(people, "former member")} still living`,
  );
  link(
    `Named by ${voter(founderId)} · H${foundedAt}`,
    foundedAt,
    founderId,
    `${voter(witnessId)} seconded the vote.`,
  );
  const votes = claims.filter((_, i) => i > 0 || claims[0].markedAt !== foundedAt).reverse();
  for (const claim of votes.slice(0, recent)) {
    const { site, markedAt, personId, secondId } = claim;
    const rivals = claimants(world, site).filter((c) => c.territory.key !== key);
    link(
      `${claim === claims[0] ? "Meeting place reclaimed" : `Claimed ${address(site)}`} · H${markedAt}`,
      markedAt,
      personId,
      `${voter(personId)} proposed it. ${voter(secondId)} seconded.` +
        (rivals.length ? ` Also claimed by ${together(rivals)}.` : ""),
    );
  }
  const older = votes.length - recent;
  if (older > 0)
    write("p", `${count(older, "earlier claim")}. Select a plot on the map to see its vote.`);
}

export function territoryList(world: World, open: (camp: Camp) => void) {
  const people = members(world);
  return territoryIndex(world)
    .list.toSorted((a, b) => b.plots.length - a.plots.length)
    .map(({ key, name, seat, plots, contested, founderId, foundedAt }) => ({
      title: `${name} · ${plots.length ? count(plots.length, "plot") : "Lapsed"}`,
      detail:
        `Meeting place ${address(seat)} · ` +
        `${count(people.get(key) ?? 0, plots.length ? "member" : "former member")} · ` +
        `Named by ${world.people[founderId].name} at H${foundedAt}` +
        (contested ? ` · ${count(contested, "contested plot")}` : ""),
      choose() {
        const camp = world.camps?.find((c) => plotKey(c.site) === key);
        if (camp) open(camp);
      },
    }));
}
