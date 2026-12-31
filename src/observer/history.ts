import { inspectHome, plotLink, plotOrchard, type PlotView } from "./close-up-plots";
import { type CropLink, cropHistory } from "./crop-storage";
import {
  alive,
  type Camp,
  type Cell,
  dependent,
  element,
  hearths,
  type Incident,
  lifeLabel,
  vanished,
  type World,
} from "./model";
import { type ChapterVisit, crew, otherShore, type PortHistory } from "./other-shore";
import { survey } from "./regions";
import { address, inspectSettlement, settlementList } from "./settlements";
import { territoryList } from "./territory-journal";

type Entry = {
  title: string;
  detail: string;
  stranded?: boolean;
  choose: () => void;
  cropLinks?: CropLink[];
};
type Sighting = World["people"][number]["memory"][number];
type FoodMemory = {
  previousTrip: number;
  earlier: Sighting;
  latest: Sighting;
  alternativePatchId: number;
};

export function describeChoice(world: World, event: Incident) {
  const c = event.mealChoice;
  if (!c || event.patchId === null) return event.detail;
  const steps = (n: number) => (n === 1 ? "one step" : `${n} steps`);
  const fruit = `${c.portions} ${c.portions === 1 ? "portion" : "portions"} at ${world.patches[event.patchId].name}`;
  const reason = c.hungerBlocksWalk
    ? "Hunger could stop me before I finish the walk."
    : c.foodFirst
      ? `If I drink first, I'll have to walk ${steps(c.returnSteps)} back for this fruit.`
      : c.returnSteps === 0
        ? "I can reach the fruit from the water."
        : "If I stop for fruit, my thirst could reach 100.";
  const water = c.waterSteps === 0 ? "Water is here" : `Water is ${steps(c.waterSteps)} away`;
  return (
    `I see ${fruit}. ${water}. ${reason} ` +
    `Hunger ${c.hunger}, thirst ${c.thirst}. Estimated thirst before drinking: ` +
    `${c.thirstDirect} if I go now, ${c.thirstAfterStop} if I stop for an hour.`
  );
}

export function openJournal(
  locate: (id: number) => void,
  revisit: (world: World, site?: Cell, chapter?: ChapterVisit) => void,
  focusSite: (site: Cell) => void,
) {
  const dialog = element("lookup") as HTMLDialogElement;
  const title = element("lookup-title");
  const query = element("query") as HTMLInputElement;
  const stranded = element("stranded");
  const results = element("matches");
  const count = element("match-count");
  let request: AbortController | undefined;

  element("dismiss").onclick = () => dialog.close();
  dialog.onclose = () => {
    if (!dialog.open) request?.abort();
  };

  function show(heading: string, hint: string) {
    title.textContent = heading;
    query.value = "";
    query.oninput = null;
    query.onkeydown = null;
    query.placeholder = hint;
    query.setAttribute("aria-label", hint);
    results.replaceChildren();
    count.textContent = "";
    stranded.hidden = true;
    stranded.setAttribute("aria-pressed", "false");
    element("filters").hidden = !hint;
    dialog.showModal();
    if (hint) query.focus();
  }

  function list(entries: Entry[], through: number) {
    function filter() {
      const term = query.value.trim().toLowerCase();
      const onlyStranded = stranded.getAttribute("aria-pressed") === "true";
      const matches = entries.filter(
        (entry) =>
          (!onlyStranded || entry.stranded) &&
          `${entry.title} ${entry.detail}`.toLowerCase().includes(term),
      );
      const label = matches.length === 1 ? "1 match" : `${matches.length} matches`;
      count.textContent = `Through H${through} · ${label}`;
      results.replaceChildren();
      results.scrollTop = 0;
      function append(start: number) {
        const batch = matches.slice(start, start + 40);
        for (const entry of batch) {
          const button = document.createElement("button");
          button.type = "button";
          const name = document.createElement("strong");
          name.textContent = entry.title;
          const detail = document.createElement("span");
          detail.textContent = entry.detail;
          button.append(name, detail);
          button.onclick = entry.choose;
          results.append(button);
          if (entry.cropLinks) {
            const links = document.createElement("div");
            links.className = "crop-links";
            for (const { label, hour, id } of entry.cropLinks) {
              const link = document.createElement("button");
              link.type = "button";
              link.textContent = `${label} · H${hour}`;
              link.onclick = () => {
                locate(id);
                jump(hour);
              };
              links.append(link);
            }
            results.append(links);
          }
        }
        if (start + batch.length < matches.length) {
          const more = document.createElement("button");
          more.type = "button";
          more.textContent = "Show more";
          more.onclick = () => {
            more.remove();
            append(start + batch.length);
          };
          results.append(more);
        }
      }
      append(0);
    }
    query.oninput = filter;
    query.onkeydown = (event) => {
      if (event.key === "Enter") results.querySelector("button")?.click();
    };
    stranded.onclick = () => {
      stranded.setAttribute(
        "aria-pressed",
        String(stranded.getAttribute("aria-pressed") !== "true"),
      );
      filter();
    };
    filter();
  }

  function find(world: World, group?: World["people"], view?: PlotView) {
    show(group ? `${group.length} people here` : "Find a forager", group ? "" : "Name or activity");
    stranded.hidden = !!group;
    const entries = (group ?? world.people).map((person) => ({
      title: person.name,
      stranded: person.goal.code === "OutOfLeads",
      detail: alive(person)
        ? `${person.goal.action} · Hunger ${person.hunger} · Thirst ${person.thirst}` +
          (person.base ? ` · Base (${person.base.site.x}, ${person.base.site.y})` : "")
        : lifeLabel(world, person),
      choose() {
        dialog.close();
        locate(person.id);
      },
    }));
    list(entries, world.tick);
    if (group) {
      const { x, y } = group[0].at;
      count.textContent = `At (${x}, ${y}) · H${world.tick} · Choose whom to follow`;
      const here = ({ site }: { site: Cell }) => site.x === x && site.y === y;
      const camp = world.camps?.find((c) => here(c) && !vanished(c));
      if (
        view &&
        (camp || world.shelters?.some((bed, i) => here(bed) && !dependent(world, world.people[i])))
      ) {
        const button = document.createElement("button");
        button.type = "button";
        button.textContent = "Inspect this plot";
        button.onclick = () =>
          camp ? settlements(world, camp, view) : plot(world, { x, y }, view);
        results.prepend(button);
      }
    }
  }

  async function load<T>(path: string, message: string, display: (value: T) => void) {
    request?.abort();
    request = new AbortController();
    const { signal } = request;
    count.textContent = message;
    try {
      const response = await fetch(path, { cache: "no-store", signal });
      if (response.status === 409) throw new Error("Replay disagrees with the recorded history.");
      if (!response.ok) throw new Error(`History unavailable (${response.status}).`);
      const data: T = await response.json();
      if (dialog.open && !signal.aborted) display(data);
    } catch (error) {
      if (!signal.aborted) count.textContent = String(error);
    }
  }

  function jump(hour: number, site?: Cell, chapter?: ChapterVisit) {
    if (!dialog.open) show("Revisit an hour", "");
    element("filters").hidden = true;
    element("dismiss").focus();
    results.replaceChildren();
    void load<World>(`/api/history/${hour}`, `Replaying hour ${hour}…`, (world) => {
      if (chapter) revisit(world, site, chapter);
      else revisit(world, site);
      dialog.close();
    });
  }

  function history(world: World, id: number, initial = "") {
    show(`${world.people[id].name} · History`, "Hour, event or detail");
    query.value = initial;
    void load<{ tick: number; events: World["events"] }>(
      `/api/people/${id}/events`,
      "Reading the journal…",
      ({ events }) => {
        const entries = events
          .filter((event) => event.tick <= world.tick)
          .reverse()
          .map((event) => ({
            title: `H${event.tick} · ${event.kind}`,
            detail: event.mealChoice
              ? `${event.detail}. ${describeChoice(world, event)}`
              : event.detail,
            choose: () => jump(event.tick),
          }));
        list(entries, world.tick);
      },
    );
  }

  function foodMemory(world: World, id: number) {
    const { name, goal } = world.people[id];
    show(`${name} · Memory · H${goal.since}`, "");
    void load<{ comparison: FoodMemory; reason: null } | { comparison: null; reason: string }>(
      `/api/people/${id}/food-memory/${goal.since}`,
      "Replaying the decision…",
      ({ comparison, reason: unavailable }) => {
        if (!comparison) {
          count.textContent = unavailable;
          return;
        }
        const { earlier, latest, previousTrip, alternativePatchId } = comparison;
        const patch = world.patches[latest.patchId].name;
        const target = world.patches[alternativePatchId].name;
        const portions = (n: number) => `${n} ${n === 1 ? "portion" : "portions"}`;
        const still = alternativePatchId === goal.patchId ? "still " : "";
        count.textContent =
          "Only the remembered count changes. Needs and surroundings stay the same.";
        const decision = document.createElement("h3");
        decision.textContent = `Recorded · ${goal.action}`;
        const reason = document.createElement("p");
        reason.textContent = goal.reason;
        const whatIf = document.createElement("h3");
        whatIf.textContent = `What if ${name} remembered ${earlier.portions} instead of ${latest.portions} at ${patch}?`;
        const outcome = document.createElement("p");
        outcome.textContent = `${name} would ${still}head for ${target}.`;
        results.append(decision, reason, whatIf, outcome);
        function revisit(hour: number, label: string) {
          const link = document.createElement("button");
          link.textContent = `H${hour} · ${label}`;
          link.onclick = () => jump(hour);
          results.append(link);
        }
        revisit(latest.tick, `${portions(latest.portions)} at ${patch}`);
        revisit(previousTrip, `Previous walk to ${patch}`);
        revisit(earlier.tick, `${portions(earlier.portions)} at ${patch}`);
      },
    );
  }

  function plot(world: World, site: Cell, { memory }: PlotView) {
    request?.abort();
    show(`Plot ${address(site)}`, "");
    count.textContent = `Observer’s record · H${world.tick}`;
    results.scrollTop = 0;
    element("dismiss").focus();
    inspectHome(results, world, site, (id) => {
      dialog.close();
      locate(id);
    });
    plotOrchard(
      results,
      world,
      site,
      (hour, id) => {
        locate(id);
        jump(hour, site);
      },
      memory,
    );
  }

  function ports(world: World, selected?: Camp) {
    show("The Other Shore", "");
    void load<PortHistory[]>(
      `/api/ports?through=${world.tick}`,
      "Reading the crossings…",
      (data) => {
        function directory() {
          show("The Other Shore", "");
          count.textContent = data.length
            ? `Ports founded across the sea · Through H${world.tick}`
            : `No port foundings in the record through H${world.tick}.`;
          for (const port of data) {
            plotLink(
              results,
              `${crew(world, port)} · H${port.origin.settledAt}`,
              () => chapter(port),
              `From ${address(port.origin.from)} to ${address(port.site)}`,
            );
          }
          plotLink(results, "All settlements", () => settlements(world));
        }
        function chapter(port: PortHistory): HTMLButtonElement[] {
          show(`The Other Shore · ${address(port.site)}`, "");
          count.textContent = `Observer’s record · H${world.tick}`;
          element("dismiss").focus();
          return otherShore(results, world, port, jump, () => chapter(port), directory);
        }
        const match =
          selected &&
          data.find((p) => p.site.x === selected.site.x && p.site.y === selected.site.y);
        if (match) chapter(match);
        else directory();
      },
    );
  }

  function settlements(world: World, camp?: Camp, view?: PlotView, records?: Incident[]) {
    if (!records) request?.abort();
    if (!camp) {
      show("Settlements", "Coordinates, founder or resident");
      const entries = settlementList(world, (site) => settlements(world, site, view), view);
      if (world.camps?.some((c) => c.origin?.partnerId != null))
        entries.unshift({
          title: "The Other Shore",
          detail: "Ports founded across the sea",
          choose: () => ports(world),
        });
      list(entries, world.tick);
      return;
    }
    const { site } = camp;
    const label = `Settlement ${address(site)}`;
    show(label, "");
    count.textContent = `Observer’s record · H${world.tick}`;
    results.scrollTop = 0;
    element("dismiss").focus();
    function visit(hour: number, id: number, place = site) {
      locate(id);
      jump(hour, place);
    }
    function readRecords(display: (events: Incident[]) => void) {
      if (records) return display(records);
      void load<Incident[]>(
        `/api/camps/${site.x}/${site.y}/events?through=${world.tick}`,
        "Reading settlement records…",
        display,
      );
    }
    inspectSettlement(
      results,
      records ? { ...world, events: records } : world,
      camp,
      {
        locate() {
          dialog.close();
          focusSite(site);
        },
        person(id) {
          dialog.close();
          locate(id);
        },
        revisit: visit,
        chapter: () => ports(world, camp),
        records: records
          ? undefined
          : () => readRecords((events) => settlements(world, camp, view, events)),
        settlement: (other) => settlements(world, other, view),
        back: () => settlements(world, undefined, view),
        history() {
          show(`${label} · History`, "Hour, person or event");
          readRecords((events) => {
            const cropLinks = cropHistory(world, events);
            list(
              events.toReversed().map((e) => ({
                title: `H${e.tick} · ${world.people[e.personId].name} · ${e.kind}`,
                detail: e.detail,
                cropLinks: cropLinks(e),
                choose: () => visit(e.tick, e.personId),
              })),
              world.tick,
            );
          });
        },
      },
      view,
    );
  }

  function territories(world: World) {
    show("Territories", "Name, place or founder");
    list(
      territoryList(world, (camp) => settlements(world, camp)),
      world.tick,
    );
  }

  function regions(world: World, selected: number) {
    show("Regional survey", "");
    survey(results, count, world, world.people[selected].at, (hour) => jump(hour));
  }

  function camps(world: World, council = false) {
    show(
      council ? "Camp councils" : "Migration journal",
      council ? "Name, day, place or reason" : "Name, hour, journey or reason",
    );
    const path = council ? "/api/councils" : "/api/migrations";
    void load<World["events"]>(
      path,
      council ? "Reading camp records…" : "Reading travel records…",
      (events) => {
        const entries = events
          .filter((e) => e.tick <= world.tick)
          .reverse()
          .map((e) => ({
            title: `Day ${1 + Math.floor(e.tick / 24)} · H${e.tick} · ${world.people[e.personId].name} · ${e.kind}`,
            detail: e.detail,
            choose() {
              locate(e.personId);
              jump(e.tick);
            },
          }));
        list(entries, world.tick);
      },
    );
  }

  function fire(world: World) {
    const hearth = world.fire;
    if (!hearth) return;
    const { plotId, litAt } = hearth;
    const site = world.people[plotId].home;
    // The selected person may not have been born when the lightning struck.
    function visit(hour: number, id: number, place?: Cell) {
      locate(id);
      jump(hour, place);
    }
    show(`First fire · (${site.x}, ${site.y})`, "");
    void load<World["events"]>("/api/fire", "Reading the fire record…", (events) => {
      const entries: (Entry & { hour: number })[] = [
        {
          hour: litAt,
          title: `H${litAt} · Lightning`,
          detail: "A fallen limb caught fire. Enough wood for four hours.",
          choose: () => visit(litAt, plotId, site),
        },
      ];
      for (const { outAt, plotId, campSite, woodAtBurnout } of hearths(world)) {
        if (world.tick < outAt) continue;
        const place = campSite ?? world.people[plotId].home;
        entries.push({
          hour: outAt,
          title: `H${outAt} · Cold ashes at (${place.x}, ${place.y})`,
          detail: woodAtBurnout
            ? "Loose wood remained, but nobody fed the last embers in time."
            : "The last bough burned through. No loose wood remained here.",
          choose: () => visit(outAt, plotId, place),
        });
      }
      for (const e of events) {
        if (e.tick > world.tick) break;
        entries.push({
          hour: e.tick,
          title: `H${e.tick} · ${world.people[e.personId].name} · ${e.kind}`,
          detail: e.detail,
          choose: () => visit(e.tick, e.personId),
        });
      }
      const ordered = entries.sort((a, b) => a.hour - b.hour);
      list(ordered, world.tick);
    });
  }

  return { find, history, jump, foodMemory, camps, settlements, territories, plot, regions, fire };
}
