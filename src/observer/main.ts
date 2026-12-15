import { figure, food } from "./art";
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
  element("portrait").replaceChildren(figure(id));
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

async function read(): Promise<Frame> {
  const reply = await fetch("/api/world", { cache: "no-store" });
  if (!reply.ok) throw new Error(`World unavailable (${reply.status})`);
  return reply.json();
}

async function start() {
  let frame = await read();
  let selected = 0;
  const clock = element("clock") as HTMLButtonElement;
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
  const update = await openMap(frame, select);

  function render(next: Frame) {
    const { world, paused } = next;
    if (
      world.rules !== frame.world.rules ||
      world.seed !== frame.world.seed ||
      world.tick < frame.world.tick
    ) {
      location.reload();
      return;
    }
    frame = next;
    element("seed").textContent = `Seed ${world.seed}`;
    element("day").textContent = `Day ${1 + Math.floor(world.tick / 24)}`;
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
  report();
  clock.disabled = false;
  element("next").onclick = () => select((selected + 1) % frame.world.people.length);
  element("prev").onclick = () =>
    select((selected + frame.world.people.length - 1) % frame.world.people.length);
  element("journal").onclick = () => show(!!inspector.hidden);
  window.addEventListener("keydown", (e) => {
    if (e.key === "j" && !e.ctrlKey && !e.metaKey && !e.altKey) show(!!inspector.hidden);
  });

  let pending: number;
  let generation = 0;
  async function refresh(changeClock = false) {
    const request = ++generation;
    clearTimeout(pending);
    try {
      if (changeClock) {
        clock.disabled = true;
        const response = await fetch(`/api/paused/${!frame.paused}`, {
          method: "POST",
          headers: { "X-Observer": "clock" },
        });
        if (!response.ok) throw new Error(`Clock request failed (${response.status})`);
      }
      const next = await read();
      if (request !== generation) return;
      if (
        next.world.tick !== frame.world.tick ||
        next.paused !== frame.paused ||
        next.world.rules !== frame.world.rules ||
        next.world.seed !== frame.world.seed
      )
        render(next);
      report();
    } catch (err) {
      report(`${err} · Retrying the view…`);
    } finally {
      if (request === generation) {
        clock.disabled = false;
        pending = window.setTimeout(refresh, 400);
      }
    }
  }
  clock.onclick = () => refresh(true);
  pending = window.setTimeout(refresh, 400);
}

start().catch((error) => report(`Cannot open the valley: ${error}`));
