import { tile } from "./art";
import { circumference, longitude } from "./frontier";
import { coordinates } from "./life-story";
import { alive, type Camp, campStatus, dependent, type Incident, type World } from "./model";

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

export function transportTags({ freight, roadworks }: Camp) {
  return [
    freight && "Freight",
    freight?.wheelAt != null && "Wheels",
    freight?.builtAt != null && "Cart",
    roadworks && "Graded road",
    roadworks?.bridge && "Bridge",
    roadworks?.stationAt != null && "Waystation",
  ]
    .filter(Boolean)
    .join(" · ");
}

export function townTrace(
  world: World,
  camp: Camp,
  link: (label: string, hour: number, id: number, detail: string) => void,
  openRecords?: (label: string, detail: string) => void,
) {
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
  const { freight, roadworks, site } = camp;
  if (!freight && !roadworks) return;
  const ruined = campStatus(camp, world.tick, false) === "ruins";
  const covered = !ruined && camp.shelter?.covered;
  const condition = [];
  if (freight) {
    const { trips, wheelAt, builtAt, loads } = freight;
    // Ruts stop accumulating after the third delivery.
    condition.push(`${trips === 3 ? "3+" : trips} ${trips === 1 ? "delivery" : "deliveries"}`);
    if (builtAt != null) {
      condition.push(`${loads}/3 loads on this axle`);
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
  if (ruined && roadworks) condition.push("Road out of use");
  if (openRecords) {
    openRecords(transportTags(camp), condition.join(" · "));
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
  function work(label: string, code: string, hour: number | null, detail?: string) {
    if (hour == null) return;
    const event = events.find((e) => e.tick === hour && e.code === code);
    visit(label, event, detail);
  }
  if (freight) {
    const { wheelAt, builtAt, repairedAt } = freight;
    visit("Founding cart arrived", latest("DeliveredFoundingCart"));
    visit("Founding cart departed", latest("LoadedFoundingCart"));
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
    const { gradedAt, bridge, stationAt } = roadworks;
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
      visit("Crossed the bridge", latest("CrossedBridge"));
    }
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
