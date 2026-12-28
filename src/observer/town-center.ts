import { coordinates } from "./life-story";
import type { Camp, World } from "./model";

export function townServices(camp: Camp) {
  const plots = camp.farmland?.length ?? 0;
  return (
    (camp.hall ? "Town hall · " : "") +
    (camp.mainRoad?.openedAt != null ? "Main road · " : "") +
    (plots ? `Farmland · ${plots} ${plots === 1 ? "plot" : "plots"} · ` : "") +
    (camp.plough ? "Plough · " : "") +
    (camp.handMill ? "Hand mill · " : "") +
    (camp.herd?.butcheredAt != null ? "Herd meal · " : "")
  );
}

export function townWork(
  world: World,
  camp: Camp,
  link: (label: string, hour: number, id: number, detail: string) => void,
  openRecords?: (label: string, detail: string) => void,
) {
  // The live map carries just the recent events. Request the site's own
  // account before identifying who did the work from an older entry.
  function evidence(label: string, code: string, detail: string, hour?: number) {
    if (openRecords) return openRecords(label, detail);
    const event = world.events.findLast(
      (e) =>
        e.code === code &&
        e.campSite?.x === camp.site.x &&
        e.campSite.y === camp.site.y &&
        (hour == null || hour === e.tick),
    );
    if (event) link(`${label} · H${event.tick}`, event.tick, event.personId, event.detail);
  }
  if (camp.hall) {
    const {
      builderId,
      helperId,
      builtAt,
      roadApprovedAt,
      roadApproverId,
      roadBackedAt,
      roadBackerId,
    } = camp.hall;
    const condition = camp.shelter?.covered ? "Under cover" : "Roof needs repair";
    const vote = roadApprovedAt == null ? "" : ` · Main road approved H${roadApprovedAt}`;
    link(
      `Town hall · H${builtAt}`,
      builtAt,
      builderId,
      `Built by ${world.people[builderId].name} and ${world.people[helperId].name} · ${condition}${vote}`,
    );
    if (roadBackedAt != null && roadBackerId != null)
      link(
        `Proposed a road · H${roadBackedAt}`,
        roadBackedAt,
        roadBackerId,
        `${world.people[roadBackerId].name} put the first mark on the post.`,
      );
    if (roadApprovedAt != null && roadApproverId != null)
      link(
        `Road vote · H${roadApprovedAt}`,
        roadApprovedAt,
        roadApproverId,
        `${world.people[roadApproverId].name} added the second mark.`,
      );
  }
  if (camp.mainRoad) {
    const { course, trips, builderId, openedAt } = camp.mainRoad;
    const journey = `${coordinates(course[0])} to ${coordinates(course[course.length - 1])}`;
    const use = `${trips} ${trips === 1 ? "trip" : "trips"} to establish this path · ${journey}`;
    if (openedAt != null && builderId != null) {
      link(`Main road · ${course.length - 1} steps · H${openedAt}`, openedAt, builderId, use);
    } else {
      evidence("Worn path", "WorePath", use);
    }
  }
  for (const [label, tool] of [
    ["Plough", camp.plough],
    ["Hand mill", camp.handMill],
  ] as const) {
    if (!tool) continue;
    link(
      `${label} · H${tool.builtAt}`,
      tool.builtAt,
      tool.builderId,
      `Made by ${world.people[tool.builderId].name} · ${tool.uses} ${tool.uses === 1 ? "use" : "uses"}`,
    );
  }
  for (const field of camp.farmland ?? []) {
    const { site, growerId, sownAt, ripeAt, ploughedAt, portions } = field;
    const status = world.tick < ripeAt ? `Due H${ripeAt}` : `Ripe since H${ripeAt}`;
    const work = ploughedAt == null ? "" : ` Ploughed H${ploughedAt}.`;
    const crop =
      world.tick < ripeAt
        ? `Expected harvest: ${field.yield} portions.`
        : `${portions} of ${field.yield} portions left.`;
    link(
      `Farmland ${coordinates(site)} · ${status}`,
      sownAt,
      growerId,
      `${world.people[growerId].name} sowed this plot at H${sownAt}.${work} ${crop}`,
    );
  }
  if (camp.herd?.butcheredAt != null)
    evidence(
      "Herd meal",
      "ButcheredGoat",
      `Meat taken at H${camp.herd.butcheredAt}`,
      camp.herd.butcheredAt,
    );
}
