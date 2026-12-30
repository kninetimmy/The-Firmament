import { tile } from "./art";
import { circumference, longitude } from "./frontier";
import { coordinates } from "./life-story";
import { alive, type Camp, campStatus, dependent, type Incident, type World } from "./model";
import { townWork } from "./town-center";

// An observer estimate, independent of zoom. Assign each address once, to the
// nearest active meeting place within 24 grid steps. Older sites win ties.
export function townPopulation(world: World) {
  const counts = new Map<Camp, number>();
  const centers = (world.camps ?? [])
    .filter((c) => c.commons && world.tick - c.lastUsed < c.decayHours)
    .sort((a, b) => a.founded - b.founded);
  if (!centers.length) return counts;
  for (const person of world.people) {
    if (!alive(person)) continue;
    const guardian = person.caregiver?.personId ?? person.parentId;
    const carer =
      guardian !== undefined && dependent(world, person) ? world.people[guardian] : null;
    const resident = carer && alive(carer) ? carer : person;
    const plot = resident.claim && world.shelters?.[resident.claim.plotId];
    const home = resident.base?.site ?? plot?.site ?? resident.home;
    let closest: Camp | undefined;
    let distance = 25;
    for (const camp of centers) {
      const dy = Math.abs(camp.site.y - home.y);
      if (dy >= distance) continue;
      const dx = camp.site.x - home.x;
      const steps = dy + Math.abs(world.wraps ? longitude(dx, circumference / tile) : dx);
      if (steps >= distance) continue;
      closest = camp;
      distance = steps;
    }
    if (closest) counts.set(closest, 1 + (counts.get(closest) ?? 0));
  }
  return counts;
}

export function transportTags({ freight, roadworks, street }: Camp) {
  return [
    freight && "Freight",
    freight?.wheelAt != null && "Wheels",
    freight?.builtAt != null && "Cart",
    roadworks && "Graded road",
    roadworks?.bridge && "Bridge",
    roadworks?.stationAt != null && "Waystation",
    roadworks?.wagonwayAt != null && "Wooden rails",
    street?.pavedAt != null && "Paved lane",
    street?.drainedAt != null && "Drain",
    street?.gateAt != null && "Gate",
    street?.runoffAt != null && "Mud",
  ]
    .filter(Boolean)
    .join(" · ");
}

// The live feed only has recent incidents. Read this address's journal
// before counting births and departures, including at a reclaimed bed.
function afterFounding(
  world: World,
  camp: Camp,
  link: (label: string, hour: number, id: number, detail: string) => void,
  openRecords?: (label: string, detail: string) => void,
) {
  const party = camp.lastClearance?.party ?? camp.origin;
  if (!party?.founders) return;
  const { site } = camp;
  const stays = party.founders.filter((id) => {
    const p = world.people[id];
    return (
      alive(p) &&
      p.base?.site.x === site.x &&
      p.base.site.y === site.y &&
      p.base.since === party.settledAt
    );
  });
  const status = `${stays.length} of ${party.founders.length} founders based here continuously since H${party.settledAt}`;
  if (openRecords) {
    openRecords("After the founding", status);
    return;
  }
  const local = world.events.filter(
    (e) =>
      e.tick >= party.settledAt &&
      e.tick <= world.tick &&
      e.campSite?.x === site.x &&
      e.campSite.y === site.y,
  );
  const born = local.filter((e) => e.code === "Born");
  const localBirths = new Set(born.map((e) => e.personId));
  const departures = local.filter((e) => e.code === "LedParty" && e.tick > party.settledAt);
  link(
    `After the founding · ${born.length} born here · ${departures.length} ${departures.length === 1 ? "party" : "parties"} sent`,
    party.settledAt,
    party.leaderId,
    status,
  );
  function visit(label: string, event?: Incident) {
    if (!event) return;
    const { tick, personId, detail } = event;
    link(`${label} · ${world.people[personId].name} · H${tick}`, tick, personId, detail);
  }
  visit("First birth", born[0]);
  visit(
    "Born here, chose this base",
    local.find((e) => e.code === "Adopt" && localBirths.has(e.personId)),
  );
  visit(
    "Local shortage",
    local.findLast((e) => e.code === "FeltCrowded"),
  );
  visit(
    "Granary loss",
    local.findLast((e) => e.code === "LostGranaryFood"),
  );
  visit(
    "Founder left",
    local.find((e) => e.code === "Leave" && party.founders?.includes(e.personId)),
  );
  visit("Led a new party", departures.at(-1));
}

export function townTrace(
  world: World,
  camp: Camp,
  link: (label: string, hour: number, id: number, detail: string) => void,
  openRecords?: (label: string, detail: string) => void,
) {
  townWork(world, camp, link, openRecords);
  if (camp.granary) {
    const { builderId, builtAt, stock } = camp.granary;
    const dried = stock.filter((row) => row.food.driedAt != null).length;
    const expiry = stock.length ? ` · First loss due H${stock[0].food.spoilsAt}` : "";
    link(
      `Granary · ${stock.length} stored · ${dried} dried`,
      builtAt,
      builderId,
      `Built by ${world.people[builderId].name} at H${builtAt}${expiry}`,
    );
  }
  if (camp.commons) {
    const { organizerId, openedAt, crowdedAt, sickAt, cleanedAt } = camp.commons;
    const residents = townPopulation(world).get(camp) ?? 0;
    link(
      `Meeting place · ${residents} nearby · H${openedAt}`,
      openedAt,
      organizerId,
      `Opened by ${world.people[organizerId].name}. Counts homes closest to this meeting place within 24 grid steps.`,
    );
    if (camp.commons.foodTally) {
      const { markerId, markedAt, portions, until } = camp.commons.foodTally;
      const status = world.tick < until ? `Recount by H${until}` : `Outdated since H${until}`;
      link(
        `Food tally · ${portions} counted at H${markedAt}`,
        markedAt,
        markerId,
        `${world.people[markerId].name} marked the granary stock. ${status}. Someone may have taken a meal since.`,
      );
    }
    if (crowdedAt != null || sickAt != null || cleanedAt != null) {
      const record = [
        crowdedAt != null && `Waste reported H${crowdedAt}`,
        sickAt != null && `Illness H${sickAt}`,
        cleanedAt != null && `Cleared H${cleanedAt}`,
      ];
      const detail = record.filter(Boolean).join(" · ");
      if (openRecords) openRecords("Drinking place", detail);
      else {
        const hour = Math.max(crowdedAt ?? 0, sickAt ?? 0, cleanedAt ?? 0);
        const witness = world.events.findLast(
          (e) =>
            e.tick === hour &&
            e.campSite?.x === camp.site.x &&
            e.campSite.y === camp.site.y &&
            ["CrowdedCommons", "FellIll", "CleanedCommons"].includes(e.code),
        );
        if (witness)
          link(
            `Drinking place · ${world.people[witness.personId].name} · H${hour}`,
            hour,
            witness.personId,
            detail,
          );
      }
    }
  }
  if (camp.proposal) {
    const { scoutId, reportedAt, seenAt, course } = camp.proposal;
    const goal = course[course.length - 1];
    link(
      `Proposed settlement · H${reportedAt}`,
      reportedAt,
      scoutId,
      `${world.people[scoutId].name} saw food at H${seenAt}. Reported route: ${course.length} steps to (${goal.x}, ${goal.y}).`,
    );
  }
  afterFounding(world, camp, link, openRecords);
  const { freight, roadworks, street, site } = camp;
  if (!freight && !roadworks && !camp.granary) return;
  const ruined = campStatus(camp, world.tick, false) === "ruins";
  const covered = !ruined && camp.shelter?.covered;
  const condition = [];
  if (freight) {
    const { trips, wheelAt, builtAt, loads, tendedAt } = freight;
    // Ruts stop accumulating after the third delivery.
    condition.push(`${trips === 3 ? "3+" : trips} ${trips === 1 ? "delivery" : "deliveries"}`);
    if (builtAt != null) {
      // Turning the axle gives it a fresh face and restarts the count.
      condition.push(
        `${loads}/3 loads ${tendedAt != null ? `since axle service H${tendedAt}` : "on this axle"}`,
      );
      if (loads === 3) condition.push("Split axle needs timber");
      else if (!covered) condition.push("Cart work needs a roof");
      else if (
        world.reserveCapacity != null &&
        world.reserveCapacity - (camp.reserve?.length ?? 0) < 2
      )
        condition.push("Not enough shelf space for two portions");
    } else if (wheelAt != null) condition.push("Still needs an axle and frame");
    else if (trips >= 2) condition.push("Wheels need a practiced builder and timber");
  }
  if (roadworks?.stationAt != null && !covered) condition.push("Waystation has no shelter");
  if (roadworks?.bridge?.bracedAt != null)
    condition.push(`Bridge braced H${roadworks.bridge.bracedAt}`);
  if (roadworks?.wagonwayAt != null) condition.push(`Wooden rails laid H${roadworks.wagonwayAt}`);
  if (street) {
    condition.push(
      `${street.trips} ${street.trips === 1 ? "trip" : "trips"} from ${coordinates(street.approach)} · Last H${street.lastTripAt}`,
    );
    if (street.siltAt != null) condition.push(`Drain silted H${street.siltAt}`);
    if (street.runoffAt != null) condition.push(`Runoff left mud H${street.runoffAt}`);
  }
  if (ruined && roadworks) condition.push("Road out of use");
  if (openRecords) {
    openRecords(transportTags(camp) || "Granary records", condition.join(" · "));
    return;
  }

  // The camp retains hours, not workers. Match only the site's own journal.
  const events = world.events.filter(
    (e) => e.tick <= world.tick && e.campSite?.x === site.x && e.campSite.y === site.y,
  );
  const latest = (code: string) => events.findLast((e) => e.code === code);
  function visit(label: string, event: Incident | undefined, detail?: string) {
    if (!event) return;
    const { tick, personId } = event;
    link(
      `${label} · ${world.people[personId].name} · H${tick}`,
      tick,
      personId,
      detail ?? event.detail,
    );
  }
  function work(label: string, code: string, hour: number | null | undefined, detail?: string) {
    if (hour == null) return;
    const event = events.find((e) => e.tick === hour && e.code === code);
    visit(label, event, detail);
  }
  visit("Dried a ration", latest("DriedRation"));
  visit("Stayed for stores", latest("StayedForStores"));
  if (street?.pavedAt != null) {
    work("Paved lane", "PavedLane", street.pavedAt);
    work("Cart detour", "CartDetour", street.detourAt);
    work("Gate", "OpenedGate", street.gateAt);
    work("Dug the drain", "DugDrain", street.drainedAt);
    work("Cleared the drain", "ClearedDrain", street.clearedAt);
    visit("Used the lane", latest("UsedLane"));
  }
  if (freight) {
    const { wheelAt, builtAt, repairedAt, tendedAt } = freight;
    visit("Founding cart arrived", latest("DeliveredFoundingCart"));
    visit("Founding cart departed", latest("LoadedFoundingCart"));
    visit("Founding cart lost", latest("LostFoundingCart"));
    const delivery = events.find((e) => {
      if (e.code === "StoredPole") return true;
      if (e.code !== "StockedCamp" || e.patchId == null) return false;
      const tree = world.patches[e.patchId].site;
      return tree.x !== site.x || tree.y !== site.y;
    });
    visit("First delivery", delivery, `Now: ${condition.join(" · ")}`);
    work("Wheels", "MadeWheel", wheelAt);
    work("Cart", "BuiltCart", builtAt);
    work("Axle replaced", "RepairedCart", repairedAt);
    work("Axle serviced", "TendedAxle", tendedAt);
    const haul = latest("HauledFreight");
    const hitch = latest("HitchedCart");
    const outcome =
      hitch &&
      events.findLast(
        (e) =>
          (e.code === "HauledFreight" || e.code === "NoSurplus") &&
          e.tick === hitch.tick &&
          e.personId === hitch.personId,
      );
    if (haul !== outcome) visit("Freight delivered", haul);
    if (hitch && outcome)
      visit(
        outcome.code === "NoSurplus" ? "Empty cart" : "Freight delivered",
        outcome,
        `${hitch.detail} ${outcome.detail}`,
      );
    if (freight.loads === 3) visit("Split axle", latest("WornCart"));
  }
  if (roadworks) {
    const { gradedAt, bridge, stationAt, wagonwayAt } = roadworks;
    work(
      "Graded road",
      "ImprovedRoad",
      gradedAt,
      ruined
        ? "No benefit while the camp is in ruins."
        : `Carts and departing caravans save one fatigue from H${gradedAt + 1}.`,
    );
    if (bridge) {
      work(
        "Bridge",
        "BuiltBridge",
        bridge.builtAt,
        `Over ${coordinates(bridge.deck)} to ${coordinates(bridge.landing)} · Both ways from H${bridge.builtAt + 1}, even after the camp falls to ruin.`,
      );
      work("Bridge braced", "BracedBridge", bridge.bracedAt);
      visit("Crossed the bridge", latest("CrossedBridge"));
    }
    work("Wooden rails", "LaidWagonway", wagonwayAt);
    if (stationAt != null) {
      work(
        "Waystation",
        "BuiltWaystation",
        stationAt,
        covered
          ? `Travelers can rest under cover from H${stationAt + 1}.`
          : "No rest here until the roof is back.",
      );
      visit("Rested at the waystation", latest("UsedWaystation"));
    }
  }
}
