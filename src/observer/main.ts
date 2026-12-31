import { copperStory } from "./copper";
import { portrait } from "./forager";
import { foodWalkTarget } from "./fruit";
import { describeChoice, openJournal } from "./history";
import { showLifeStory } from "./life-story";
import { read } from "./live";
import { openMap } from "./map";
import { openMemoryList } from "./memory-list";
import { monitor } from "./metrics";
import { alive, dependent, element, type Frame, lifeLabel, residents } from "./model";
import { plotKey } from "./plot-art";
import { inspectBed } from "./shelters";
import { showStanding } from "./territory-journal";

const showMemory = openMemoryList();

function text(tag: string, content: string) {
  const item = document.createElement(tag);
  item.textContent = content;
  return item;
}

function inspect({ world }: Frame, id: number) {
  const person = world.people[id];
  const outdoors = element("outdoors");
  const details = [];
  for (let i = world.events.length - 1; i >= 0 && world.events[i].tick === world.tick; i--) {
    const event = world.events[i];
    if (
      event.personId === id &&
      ["SkirtedPlot", "UsedMainRoad", "UsedStreet"].includes(event.code)
    ) {
      details.push(`H${world.tick} · ${event.detail}`);
      break;
    }
  }
  if (person.illness) details.push(`Ill since H${person.illness.since} · Tires faster`);
  if (person.trek?.march) {
    const { step, drinks, adults } = person.trek.march;
    const role = adults
      ? `Leading ${adults.length} adults`
      : `With ${world.people[person.trek.leaderId].name}`;
    details.push(`${role} · ${step} steps · ${drinks} drinks`);
  }
  if (person.localWeather) details.push(`Local conditions: ${person.localWeather}`);
  if (person.farming) {
    const { harvests, avoidAutumn } = person.farming;
    details.push(`Crops harvested: ${harvests}`);
    if (harvests >= 2) details.push("Spaces seeds apart");
    if (avoidAutumn) details.push("Avoids autumn sowing");
    if (person.farming.pickFirst) details.push("Picks ripe crops before using reserves");
  }
  if (person.mount) {
    const { tamedAt, practicedAt, learnedAt } = person.mount;
    details.push(
      learnedAt
        ? `Riding since H${learnedAt}`
        : practicedAt
          ? "Practicing riding"
          : `Horse tamed H${tamedAt}`,
    );
  }
  outdoors.hidden = !details.length || !alive(person);
  outdoors.textContent = details.join(" · ");
  const { goal } = person;
  element("number").textContent = `${id + 1} / ${world.people.length}`;
  element("name").textContent = person.name;
  const children = world.people.filter((p) => p.parentId === id);
  const young = dependent(world, person);
  const kin =
    person.parentId !== undefined
      ? `${person.bornAt && person.bornAt > 0 ? "Child" : "Adult child"} of ${world.people[person.parentId].name}`
      : children.length && `Parent of ${children.map((p) => p.name).join(", ")}`;
  const life = lifeLabel(world, person);
  element("kin").textContent = kin ? `${life} · ${kin}` : life;
  const living = alive(person);
  element("population").hidden = !world.hoursPerYear;
  if (world.hoursPerYear) {
    const here = world.people.filter(alive);
    const builders = here.filter((p) => p.lesson).length;
    const away = here.filter((p) => p.base).length;
    element("population").textContent = here.length
      ? `Living: ${here.length} · Know roofing: ${builders} · Migrants: ${away}`
      : "No living inhabitants · The journal remains open";
  }
  showStanding(element("standing"), world, person);
  element("needs").hidden = element("follow").hidden = !living;
  const last = element("last-hour");
  last.hidden = living;
  if (!living) {
    last.dataset.hour = String(goal.since - 1);
    last.textContent = `Revisit the previous hour · H${goal.since - 1}`;
  }
  element("portrait").replaceChildren(portrait(id, young));
  const links = element("relations");
  links.replaceChildren();
  if (world.careHours) {
    if (person.parentId !== undefined && person.bornAt && person.bornAt > 0) {
      const birth = text("button", `Born · H${person.bornAt}`);
      birth.dataset.hour = String(person.bornAt);
      const meals = text("button", "Shared meals");
      meals.dataset.history = "Received food";
      links.append(birth, meals);
    }
    function relation(title: string, relativeId: number) {
      const relative = world.people[relativeId];
      const link = text("button", `${title} · ${relative.name}${alive(relative) ? "" : " (died)"}`);
      link.dataset.relative = String(relative.id);
      links.append(link);
    }
    if (person.parentId !== undefined) relation("Parent", person.parentId);
    for (const child of children) relation("Child", child.id);
    if (person.caregiver) {
      const { personId, since } = person.caregiver;
      const active = living && young && alive(world.people[personId]);
      relation(active ? "Caregiver" : "Former caregiver", personId);
      const handoff = text("button", `Taken in · H${since}`);
      handoff.dataset.hour = String(since);
      links.append(handoff);
    }
    for (const child of world.people) {
      if (child.caregiver?.personId !== id) continue;
      const active = living && alive(child) && dependent(world, child);
      relation(active ? "Caring for" : "Cared for", child.id);
    }
  }
  element("family").hidden = !links.childElementCount;
  const encounters = element("encounters");
  encounters.replaceChildren();
  if (person.custom) {
    const { teacherId, learnedAt, keeperId, voteAt, shareLast } = person.custom;
    const rule = shareLast ? "Share the last portion" : "Contributor first";
    const lesson = text(
      "button",
      `${rule} · ${world.people[teacherId].name} taught me at H${learnedAt}`,
    );
    lesson.dataset.hour = String(learnedAt);
    const vote = text("button", `Original vote · H${voteAt}`);
    vote.dataset.relative = String(keeperId);
    vote.dataset.hour = String(voteAt);
    encounters.append(lesson, vote);
  }
  for (const e of person.encounters?.toReversed() ?? []) {
    const link = text("button", `H${e.tick} · ${world.people[e.otherId].name} ${e.action}`);
    link.dataset.hour = String(e.tick);
    encounters.append(link);
  }
  element("trust").hidden = !encounters.childElementCount;
  element("habit").textContent = person.detour
    ? `Will walk up to ${person.detour} extra steps for more fruit based on past sightings.`
    : "Takes the shortest familiar route to food.";
  for (const need of ["hunger", "thirst", "fatigue"] as const) {
    element(`${need}-amount`).textContent = String(person[need]);
    (element(need) as HTMLMeterElement).value = person[need];
  }
  element("habit").hidden = !living || young;
  const outcome = [
    "Born",
    "Reclaimed",
    "ClearedRuin",
    "Dismantled",
    "Repaired",
    "SavedShare",
    "Offer",
    "Gave",
    "Received",
    "Fed",
    "Ate",
    "TrailMeal",
    "Packed",
    "NoSurplus",
    "Stored",
    "AteStored",
    "Voted",
    "MarkedTally",
    "Refused",
    "StockedCamp",
    "StoredCrop",
    "CampMeal",
    "CampShare",
    "PreservedStock",
    "LearnedDrying",
    "NoDryingWork",
    "SplitRackPole",
    "BuiltRack",
    "LearnedRack",
    "StudiedRack",
    "LostRack",
    "OpenedWorkshop",
    "DugClay",
    "LostWorkshop",
    "ShapedPot",
    "FiredPot",
    "SealedPot",
    "BrokePot",
    "ExaminedRock",
    "DugRock",
    "SpentOutcrop",
    "DeliveredRock",
    "LostRock",
    "SmeltedCopper",
    "FailedSmelt",
    "TaughtSmelting",
    "LearnedSmelting",
    "CutReeds",
    "WoveCloak",
    "SavedForNeighbor",
    "FedNeighbor",
    "ReceivedNeighborShare",
    "StoredShare",
    "Tended",
    "TookEmber",
    "Kindled",
    "LostEmber",
    "ToldRoute",
    "HeardRoute",
    "CheckedRoute",
    "MissedOut",
    "Hunted",
    "HerdMeal",
    "MissedHunt",
    "TamedHorse",
    "LearnedRiding",
    "CaughtGoat",
    "FedHerd",
    "Sowed",
    "SowedClover",
    "TurnedClover",
    "SpreadManure",
    "KeptSeed",
    "Replanted",
    "Harvested",
    "TendedCrop",
    "CropFailed",
    "TaughtSkill",
    "LearnedSkill",
    "AteRation",
    "RestedOnTrail",
    "AbandonedTrek",
    "SettledTogether",
    "LostRation",
    "BuiltBoat",
    "LaunchedBoat",
    "LandedBoat",
    "Fished",
    "LearnedSailing",
    "BoatLost",
    "WentAshore",
    "LoadedBoat",
    "Reboarded",
    "DeliveredCargo",
    "Drank",
    "Rested",
  ].includes(goal.code);
  element("decision").textContent =
    `${!living ? "Last entry" : outcome ? "Outcome" : young ? "Care" : "Decision"} · H${goal.since}`;
  element("action").textContent = goal.action;
  element("reason").textContent = goal.reason;
  showLifeStory(element("life-story"), world, person, living, copperStory(world, person));
  element("food-memory").hidden = foodWalkTarget(goal) === undefined;
  const choice = world.events.findLast(
    (e) => e.personId === id && e.tick === world.tick && e.mealChoice,
  );
  element("meal-choice").hidden = !choice;
  if (choice) {
    element("meal-order").textContent = `Why · ${choice.detail} · H${choice.tick}`;
    element("meal-estimate").textContent = describeChoice(world, choice);
  }
  const ember = element("ember");
  ember.hidden = !person.ember;
  if (person.ember) {
    const { takenAt, coldAt } = person.ember;
    ember.textContent = `Ember taken H${takenAt} · Cold at H${coldAt}`;
    ember.dataset.hour = String(takenAt);
  }
  const partner = element("meal-partner");
  partner.hidden = goal.mealPartnerId === undefined;
  if (goal.mealPartnerId !== undefined) {
    partner.dataset.relative = String(goal.mealPartnerId);
    partner.textContent = `Read ${world.people[goal.mealPartnerId].name}’s account`;
  }
  const { base } = person;
  element("camp-base").hidden = !base;
  element("bed-heading").textContent = young
    ? "Learning shelter"
    : base
      ? "Original shelter"
      : "Shelter at home";
  if (base) {
    const { site, patchId, since } = base;
    element("locate-base").textContent = `Locate camp (${site.x}, ${site.y})`;
    element("base-since").textContent = `Adopted H${since}`;
    element("base-since").dataset.hour = String(since);
    const sight = person.memory.find((m) => m.patchId === patchId);
    element("base-food").textContent = sight
      ? `${world.patches[patchId].name} · Last saw ${sight.portions} at H${sight.tick}`
      : "";
    const names = residents(world, site).map((p) => p.name);
    element("base-residents").textContent = `Observer’s record · Base for ${names.join(", ")}`;
  }
  inspectBed(world, id);

  const route = person.directions;
  element("directions").hidden = !route;
  if (route) {
    const teacher = world.people[route.teacherId];
    const seen = person.memory.some((m) => m.patchId === route.patchId);
    element("reported-place").textContent =
      `${teacher.name} described ${route.course.length} bank cells to fresh water near ` +
      `${world.patches[route.patchId].name}. ${seen ? "Now seen in person." : "Fruit unconfirmed."}`;
    const lesson = element("route-lesson");
    lesson.textContent = `Learned · H${route.tick}`;
    lesson.dataset.hour = String(route.tick);
    const source = element("route-source");
    source.textContent = `${teacher.name}’s journey · H${route.since}`;
    source.dataset.hour = String(route.since);
    source.dataset.relative = String(teacher.id);
  }

  const { lead } = person;
  element("lead").hidden = !lead;
  if (lead) {
    const { from, to, tick, personId } = lead;
    element("crossing").textContent =
      `H${tick} · Saw ${world.people[personId].name} walk from (${from.x}, ${from.y}) ` +
      `to (${to.x}, ${to.y}). Is there food that way?`;
  }

  showMemory(person.memory, world.patches);

  const sites = (person.sites ?? []).map(({ site, tick, ruins, roofed }) => {
    const row = document.createElement("li");
    row.append(
      text("b", ruins ? "Stone ring" : roofed ? "Roofed bed" : "Sleeping place"),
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
      const hour = text("button", `H${event.tick}`);
      hour.dataset.hour = String(event.tick);
      hour.setAttribute("aria-label", `Revisit ${event.kind} at hour ${event.tick}`);
      row.append(hour, text("b", event.kind));
      if (event.tick !== goal.since || event.code !== goal.code)
        row.append(text("p", event.detail));
      return row;
    });
  element("trail").replaceChildren(...trail);
}

function report(message = "") {
  const panel = element("status");
  panel.hidden = !message;
  if (panel.textContent !== message) panel.textContent = message;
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
  for (const id of ["inspector", "journal", "playback"]) element(id).hidden = true;
  element("hour").textContent = `Hour ${tick}`;
  element("rate").hidden = true;
  element("day").textContent = `Day ${1 + Math.floor(tick / 24)}`;
}

async function start() {
  const params = new URLSearchParams(location.search);
  const requested = params.get("person");
  const meter = params.get("perf") === "1" ? monitor(element("performance")) : undefined;
  element("performance").hidden = !meter;
  const initial = requested && /^(0|[1-9]\d{0,8})$/.test(requested) ? Number(requested) : undefined;
  let live = await read(initial, undefined, meter);
  if (live.world.coastalFounders) {
    const place = "Coastal village";
    element("place-name").textContent = place;
    document.title = `The Firmament · ${place}`;
    const view = element("view");
    view.ariaLabel = view.ariaLabel?.replace("Alder Vale", place) ?? place;
  }
  let past: Frame | undefined;
  let selected = live.focus;
  let wanted = selected;
  const begin = element("begin-age") as HTMLButtonElement;
  const clock = element("clock") as HTMLButtonElement;
  const speed = element("speed") as HTMLSelectElement;
  const rate = element("rate");
  const suspend = element("suspend") as HTMLButtonElement;
  const back = element("return-live");
  const chapter = element("return-chapter");
  const inspector = element("inspector");
  let stale = "";
  let awaiting = "";
  let commandError = "";
  let staleTimer: number;

  function clockStatus(note = "") {
    const waiting = !!stale || !!awaiting;
    clock.disabled = speed.disabled = suspend.disabled = begin.disabled = waiting || !!live.failure;
    rate.hidden = !!stale || !!past || live.paused || live.hoursPerSecond == null;
    element("play").hidden = waiting;
    const pace = element("pace");
    const label = stale ? "Stale" : awaiting ? "Waiting…" : live.paused ? "Resume" : "Pause";
    if (pace.textContent !== label) pace.textContent = label;
    if (past) {
      const target = stale ? "last view" : live.paused ? "paused" : "live";
      back.textContent = `Return to ${target} · H${live.world.tick}`;
    }
    report(
      [
        stale && `Map stale · Last confirmed hour ${live.world.tick}. ${stale}`,
        stale && awaiting && `${awaiting} not yet confirmed.`,
        commandError,
        live.failure,
        live.storageWarning,
        note,
      ]
        .filter(Boolean)
        .join(" "),
    );
  }

  // A conditional 304 confirms contact just as well as a new hour.
  function confirmed() {
    stale = commandError = "";
    clearTimeout(staleTimer);
    staleTimer = window.setTimeout(() => {
      stale = "Waiting for the host.";
      clockStatus();
    }, 5000);
  }

  function show(open: boolean) {
    inspector.hidden = !open;
    element("journal").setAttribute("aria-expanded", String(open));
  }
  function toggleJournal() {
    show(!!inspector.hidden);
    if (!inspector.hidden) inspect(past ?? live, selected);
  }
  function select(id: number) {
    wanted = id;
    if (!past && live.focus !== id) {
      if (clock.disabled && !live.failure) return;
      clockStatus(`Reading ${live.world.people[id].name}'s journal…`);
      void refresh();
      return;
    }
    const frame = past ?? live;
    selected = id;
    show(true);
    inspector.scrollTop = 0;
    update(frame, selected);
    inspect(frame, selected);
  }
  function openSeat(seat: string) {
    const { world } = past ?? live;
    const camp = world.camps?.find((c) => plotKey(c.site) === seat);
    if (camp) journal.settlements(world, camp);
  }
  show(!window.matchMedia("(max-width: 700px)").matches);
  const plotView = (memory: boolean) => ({
    memory: memory ? (past ?? live).world.people[selected].memory : undefined,
  });
  const { update, follow, locate, stop } = await openMap(
    live,
    select,
    (camp, memory) => journal.settlements((past ?? live).world, camp, plotView(memory)),
    (group, memory) => journal.find((past ?? live).world, group, plotView(memory)),
    meter,
    (site, memory) => journal.plot((past ?? live).world, site, plotView(memory)),
    {
      all: () => journal.territories((past ?? live).world),
      record: openSeat,
      revisit(hour, id, seat) {
        select(id);
        journal.jump(hour, seat);
      },
    },
  );

  if (initial === selected) follow(true);
  else if (selected) locate(live.world.people[selected].home);

  function render() {
    const start = meter ? performance.now() : 0;
    const next = past ?? live;
    const { world, paused } = next;
    element("settlements").hidden = !world.camps?.length;
    element("regions").hidden = !world.ecology;
    const { newAges, extinctAt } = world;
    element("ages").hidden = !newAges;
    if (newAges) {
      const age = newAges.length + 1;
      element("age-title").textContent =
        extinctAt === undefined ? `Age ${age}` : `Age ${age} ended · H${extinctAt}`;
      element("extinction").hidden = !!past || extinctAt === undefined;
      const history = element("age-history");
      history.replaceChildren();
      const last = newAges.at(-1);
      if (last) {
        const end = text("button", `End of age ${age - 1} · H${last.extinctAt}`);
        end.dataset.hour = String(last.extinctAt);
        const start = text("button", `Founding · H${last.foundedAt}`);
        start.dataset.hour = String(last.foundedAt);
        history.append(end, start);
      }
    }
    const fire = element("first-fire");
    fire.hidden = !world.fire;
    if (world.fire)
      fire.textContent = world.hasEmbers
        ? "Fire journal"
        : world.tick < world.fire.outAt
          ? "First fire"
          : "Cold ashes";
    back.hidden = !past;
    if (!past) chapter.onclick = null;
    chapter.hidden = !chapter.onclick;
    element("playback").hidden = !!past;
    suspend.hidden = !live.saveName;
    speed.value = String(live.secondsPerDay ?? "geological");
    const measured = next.hoursPerSecond;
    if (measured != null) rate.textContent = `${measured < 0.1 ? "<0.1" : measured.toFixed(1)} h/s`;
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
      else if (season === "Winter") note = "Pears and currants regrow at half speed.";
      conditions.textContent = `${season} · ${note}`;
    }
    element("hour").textContent = past ? `History · H${world.tick}` : `Hour ${world.tick}`;
    element("play").classList.toggle("stopped", paused);
    const last = world.events[world.events.length - 1];
    element("when").textContent = `H${last.tick}`;
    const news = last.code === "Saw" || last.code === "Empty" ? last.detail : last.kind;
    element("latest").textContent = `${world.people[last.personId].name} · ${news}`;
    update(next, selected);
    if (!inspector.hidden) inspect(next, selected);
    meter?.applied(start);
  }

  const journal = openJournal(
    (id) => {
      select(id);
      follow(true);
    },
    (world, site, entry) => {
      if (world.seed !== live.world.seed || world.rules !== live.world.rules)
        throw new Error("The world changed. Refresh the viewer.");
      chapter.onclick = entry?.resume ?? null;
      if (entry) wanted = entry.personId;
      // A related person's history can arrive before their live details.
      if (entry || selected !== wanted) show(true);
      selected = wanted;
      if (!world.people[selected])
        selected = world.people.find((p) => p.goal.since === world.extinctAt)?.id ?? 0;
      wanted = selected;
      past = { ...live, world, paused: true };
      inspector.scrollTop = 0;
      if (site) locate(site);
      else follow(true);
      clockStatus();
      render();
    },
    locate,
  );
  back.onclick = () => {
    const founded = live.world.newAges?.at(-1);
    wanted = selected;
    if (past && founded && past.world.tick < founded.foundedAt) {
      wanted = founded.firstId;
      locate(live.world.people[wanted].at);
    }
    if (live.focus !== wanted) {
      void refresh(undefined, true);
      return;
    }
    selected = wanted;
    past = undefined;
    clockStatus();
    render();
  };
  element("find").onclick = () => journal.find((past ?? live).world);
  element("history").onclick = () => journal.history(live.world, selected);
  element("settlements").onclick = () => journal.settlements((past ?? live).world);
  element("regions").onclick = () => journal.regions((past ?? live).world, selected);
  element("food-memory").onclick = () => journal.foodMemory((past ?? live).world, selected);
  element("first-fire").onclick = () => journal.fire((past ?? live).world);
  element("migrations").hidden = !live.world.camps;
  element("migrations").onclick = () => journal.camps((past ?? live).world);
  element("councils").hidden = !live.world.hasCouncils;
  element("councils").onclick = () => journal.camps((past ?? live).world, true);
  inspector.onclick = (event) => {
    if (!(event.target instanceof HTMLElement)) return;
    const { hour, relative, history, seat, treeX, treeY } = event.target.dataset;
    if (hour) {
      const site = treeX && treeY ? { x: Number(treeX), y: Number(treeY) } : undefined;
      journal.jump(Number(hour), site);
    }
    if (relative) {
      select(Number(relative));
      follow(true);
    }
    if (history) journal.history((past ?? live).world, selected, history);
    if (seat) openSeat(seat);
  };
  render();
  confirmed();
  clockStatus();
  function cycle(step: number) {
    const count = (past ?? live).world.people.length;
    select(((past ? selected : wanted) + count + step) % count);
  }
  element("next").onclick = () => cycle(1);
  element("prev").onclick = () => cycle(-1);
  element("journal").onclick = toggleJournal;
  window.addEventListener("keydown", (e) => {
    if (e.altKey || e.ctrlKey || e.metaKey || element("journal").hidden) return;
    if (e.target instanceof Element && e.target.closest("dialog, select")) return;
    if (e.key === "j") toggleJournal();
    if (e.key === "/") {
      e.preventDefault();
      element("find").click();
    }
  });

  function poll() {
    const delay = live.paused || past ? 400 : Math.min(400, Math.max(100, live.tickMs / 3));
    return window.setTimeout(refresh, delay);
  }
  let pending = poll();
  let active: AbortController | undefined;
  async function refresh(command?: "pause" | "pace" | "suspend" | "begin", returning = false) {
    if (awaiting || (command && (past || clock.disabled))) return;
    const editingPace = command === "pace" && document.activeElement === speed;
    clearTimeout(pending);
    active?.abort();
    const request = new AbortController();
    active = request;
    // Allow a slow host to finish, but never let a hung request stop map polling indefinitely.
    const timeout = window.setTimeout(() => request.abort(), 30_000);
    try {
      if (command) {
        const [action, url] = {
          pause: [live.paused ? "Resume" : "Pause", `/api/paused/${!live.paused}`],
          pace: ["Pace change", `/api/pace/${speed.value}`],
          suspend: ["Save & exit", "/api/suspend"],
          begin: ["Begin a New Age", `/api/ages/${(live.world.newAges?.length ?? 0) + 1}/begin`],
        }[command];
        awaiting = action;
        clockStatus();
        const response = await fetch(url, {
          method: "POST",
          headers: { "X-Observer": "clock" },
          signal: request.signal,
        });
        if (response.ok && command === "suspend" && live.saveName) {
          const { tick } = await response.json();
          if (!Number.isSafeInteger(tick) || tick < 0) throw new Error("Invalid saved hour.");
          active = undefined;
          clearTimeout(staleTimer);
          stop();
          saved(live.saveName, tick);
          return;
        }
        awaiting = "";
        if (stale) clockStatus();
        if (command === "begin" && response.status === 409)
          element("age-error").textContent = await response.json();
        else if (!response.ok) {
          commandError = `${action} failed (${response.status}).`;
          return;
        }
      }
      let next = await read(wanted, live, meter, request.signal);
      if (request !== active) return;
      const founding = next.world.newAges?.at(-1);
      const founded = founding && founding.foundedAt > live.world.tick && (!past || returning);
      if (founded) wanted = founding.firstId;
      if (next.focus !== wanted && next.world.people[wanted]) {
        next = await read(wanted, next, meter, request.signal);
        if (request !== active) return;
      }
      if (
        next.saveName !== live.saveName ||
        next.world.rules !== live.world.rules ||
        next.world.seed !== live.world.seed ||
        next.world.tick < live.world.tick
      ) {
        location.reload();
        return;
      }
      confirmed();
      if (returning) past = undefined;
      if (
        returning ||
        next.focus !== live.focus ||
        next.tag !== live.tag ||
        next.world.tick !== live.world.tick ||
        next.paused !== live.paused ||
        next.secondsPerDay !== live.secondsPerDay ||
        next.failure !== live.failure ||
        next.storageWarning !== live.storageWarning
      ) {
        if (founded) {
          element("age-error").textContent = "";
          locate(next.world.people[next.focus].home);
          inspector.scrollTop = 0;
        }
        live = next;
        if (!past) {
          if (!returning && !founded && selected !== live.focus) {
            show(true);
            inspector.scrollTop = 0;
          }
          selected = wanted = live.focus;
          render();
        }
      }
    } catch (err) {
      if (request !== active) return;
      clearTimeout(staleTimer);
      if (awaiting) {
        commandError = `${awaiting} outcome unknown. Not retried.`;
        awaiting = "";
      }
      const reason = request.signal.aborted
        ? "Host response timed out"
        : `No update from the host (${err instanceof Error ? err.message : err})`;
      stale = `${reason}. Retrying the map…`;
    } finally {
      clearTimeout(timeout);
      if (request === active) {
        active = undefined;
        if (command === "pace") speed.value = String(live.secondsPerDay ?? "geological");
        clockStatus();
        if (editingPace && document.activeElement === document.body) speed.focus();
        pending = poll();
      }
    }
  }
  clock.onclick = () => refresh("pause");
  speed.onchange = () => refresh("pace");
  suspend.onclick = () => refresh("suspend");
  begin.onclick = () => refresh("begin");
}

start().catch((error) => report(`Cannot open the valley: ${error}`));
