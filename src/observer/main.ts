import { food } from "./art";
import { portrait } from "./forager";
import { openMap } from "./map";
import { element, type Frame } from "./model";

function text(tag: string, content: string) {
  const item = document.createElement(tag);
  item.textContent = content;
  return item;
}

function inspect({ world }: Frame, id: number) {
  const person = world.people[id];
  const { goal } = person;
  element("number").textContent = `${id + 1} / ${world.people.length}`;
  element("name").textContent = person.name;
  const child = world.people.find((p) => p.parentId === id);
  const kin =
    person.parentId !== undefined
      ? `Adult child of ${world.people[person.parentId].name}`
      : child && `Parent of ${child.name}`;
  element("kin").textContent = kin ? `Forager · ${kin}` : "Forager";
  element("portrait").replaceChildren(portrait(id));
  element("habit").textContent = person.detour
    ? `Will walk up to ${person.detour} extra steps for more fruit based on past sightings.`
    : "Takes the shortest familiar route to food.";
  for (const need of ["hunger", "thirst", "fatigue"] as const) {
    element(`${need}-amount`).textContent = String(person[need]);
    (element(need) as HTMLMeterElement).value = person[need];
  }
  const outcome = ["Ate", "Missed out", "Drank", "Rested"].includes(goal.action);
  element("decision").textContent = `${outcome ? "Outcome" : "Decision"} · H${goal.since}`;
  element("action").textContent = goal.action;
  element("reason").textContent = goal.reason;

  const { lead } = person;
  element("lead").hidden = !lead;
  if (lead) {
    const { from, to, tick, personId } = lead;
    element("crossing").textContent =
      `H${tick} · Saw ${world.people[personId].name} walk from (${from.x}, ${from.y}) ` +
      `to (${to.x}, ${to.y}). Is there food that way?`;
  }

  const memories = person.memory.map((m) => {
    const patch = world.patches[m.patchId];
    const icon = food(m.patchId, m.portions > 0);
    icon.style.width = "29px";
    const quantity = m.portions ? `${m.portions} left` : "Empty";
    const row = document.createElement("li");
    row.append(icon, text("b", patch.name), text("span", quantity), text("time", `H${m.tick}`));
    return row;
  });
  element("memory").replaceChildren(...memories);

  const sites = (person.sites ?? []).map(({ site, tick, ruins }) => {
    const row = document.createElement("li");
    row.append(
      text("b", ruins ? "Stone ring" : "Sleeping place"),
      text("span", `(${site.x}, ${site.y})`),
      text("time", `H${tick}`),
    );
    return row;
  });
  element("sites").hidden = !sites.length;
  element("sightings").replaceChildren(...sites);

  const trail = world.events
    .filter((e) => e.personId === id)
    .slice(-6)
    .reverse()
    .map((event) => {
      const row = document.createElement("li");
      row.append(text("time", `H${event.tick}`), text("b", event.kind));
      if (event.tick !== goal.since || event.kind !== goal.action)
        row.append(text("p", event.detail));
      return row;
    });
  element("trail").replaceChildren(...trail);
}

function report(message = "") {
  element("status").hidden = !message;
  element("status").textContent = message;
}

function saved(name: string, tick: number) {
  const panel = element("status");
  element("view").replaceChildren(panel);
  element("view").classList.add("saved");
  const port = location.port === "5080" ? "" : ` --port ${location.port}`;
  panel.replaceChildren(
    text("h2", `Saved ${name} at hour ${tick}.`),
    text("p", "You can close this tab. To resume, run this from the host folder:"),
    text("code", `.\\Firmament.Host.exe --open ${name}${port}`),
  );
  panel.hidden = false;
  for (const id of ["inspector", "journal", "clock", "suspend"]) element(id).hidden = true;
  element("hour").textContent = `Hour ${tick}`;
  element("day").textContent = `Day ${1 + Math.floor(tick / 24)}`;
}

async function read(): Promise<Frame> {
  const reply = await fetch("/api/world?recent=true", { cache: "no-store" });
  if (!reply.ok) throw new Error(`World unavailable (${reply.status})`);
  return reply.json();
}

async function start() {
  let frame = await read();
  let selected = 0;
  const clock = element("clock") as HTMLButtonElement;
  const suspend = element("suspend") as HTMLButtonElement;
  suspend.hidden = !frame.saveName;
  const inspector = element("inspector");
  function show(open: boolean) {
    inspector.hidden = !open;
    element("journal").setAttribute("aria-expanded", String(open));
  }
  function select(id: number) {
    selected = id;
    show(true);
    inspector.scrollTop = 0;
    update(frame, selected);
    inspect(frame, selected);
  }
  const { update, stop } = await openMap(frame, select);

  function render(next: Frame) {
    const { world, paused } = next;
    if (
      next.saveName !== frame.saveName ||
      world.rules !== frame.world.rules ||
      world.seed !== frame.world.seed ||
      world.tick < frame.world.tick
    ) {
      location.reload();
      return;
    }
    frame = next;
    element("seed").textContent = `Seed ${world.seed} · ${next.saveName ?? "Temporary"}`;
    element("seed").title = element("seed").textContent ?? "";
    element("day").textContent = `Day ${1 + Math.floor(world.tick / 24)}`;
    const { season } = world;
    element("season").hidden = !season;
    element("season").textContent = season ?? "";
    element("map").dataset.season = season ?? "";
    const conditions = element("conditions");
    conditions.hidden = !season;
    if (season) {
      let note = "Fruit and thirst follow their usual rhythms.";
      if (season === "Summer") note = "Heat adds one point of thirst each hour.";
      else if (!world.patches[0].regrowHours) note = "Fruit cannot regrow in this valley.";
      else if (season === "Winter") note = "Fruit takes twice as long to regrow.";
      conditions.textContent = `${season} · ${note}`;
    }
    element("hour").textContent = `Hour ${world.tick}`;
    element("play").classList.toggle("stopped", paused);
    element("pace").textContent = paused ? "Resume" : "Pause";
    const last = world.events[world.events.length - 1];
    element("when").textContent = `H${last.tick}`;
    const news = last.kind === "Saw" || last.kind === "Empty" ? last.detail : last.kind;
    element("latest").textContent = `${world.people[last.personId].name} · ${news}`;
    update(next, selected);
    inspect(next, selected);
  }

  render(frame);
  report(frame.failure ?? "");
  clock.disabled = suspend.disabled = !!frame.failure;
  element("next").onclick = () => select((selected + 1) % frame.world.people.length);
  element("prev").onclick = () =>
    select((selected + frame.world.people.length - 1) % frame.world.people.length);
  element("journal").onclick = () => show(!!inspector.hidden);
  window.addEventListener("keydown", (e) => {
    if (!clock.hidden && e.key === "j" && !e.ctrlKey && !e.metaKey && !e.altKey)
      show(!!inspector.hidden);
  });

  let pending: number;
  let generation = 0;
  async function refresh(command?: "pause" | "suspend") {
    const request = ++generation;
    clearTimeout(pending);
    try {
      if (command) {
        clock.disabled = suspend.disabled = true;
        const exiting = command === "suspend";
        const response = await fetch(exiting ? "/api/suspend" : `/api/paused/${!frame.paused}`, {
          method: "POST",
          headers: { "X-Observer": "clock" },
        });
        if (!response.ok) throw new Error(`Clock request failed (${response.status})`);
        if (exiting && frame.saveName) {
          const { tick } = await response.json();
          generation++;
          stop();
          saved(frame.saveName, tick);
          return;
        }
      }
      const next = await read();
      if (request !== generation) return;
      if (
        next.world.tick !== frame.world.tick ||
        next.paused !== frame.paused ||
        next.saveName !== frame.saveName ||
        next.failure !== frame.failure ||
        next.world.rules !== frame.world.rules ||
        next.world.seed !== frame.world.seed
      )
        render(next);
      report(next.failure ?? "");
    } catch (err) {
      report(`${err} · Retrying the view…`);
    } finally {
      if (request === generation) {
        clock.disabled = suspend.disabled = !!frame.failure;
        pending = window.setTimeout(refresh, 400);
      }
    }
  }
  clock.onclick = () => refresh("pause");
  suspend.onclick = () => refresh("suspend");
  pending = window.setTimeout(refresh, 400);
}

start().catch((error) => report(`Cannot open the valley: ${error}`));
