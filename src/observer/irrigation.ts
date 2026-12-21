import { coordinates } from "./life-story";
import type { Camp, Cell, World } from "./model";

type CanalWork = { personId: number; tick: number };
export type Canal = {
  site: Cell;
  intake: Cell;
  growerId: number;
  dug: CanalWork;
  opened: CanalWork | null;
};
export type Diversion = {
  canal: Canal;
  tick: number;
  drawn: number;
  seeped: number;
  tail: Cell | null;
  tailGrowerId: number | null;
};

export function canalTrace(
  world: World,
  { site, field }: Camp,
  link: (label: string, hour: number, id: number, site: Cell, detail: string) => void,
) {
  if (!field) return;
  function work({ site, intake, dug, opened }: Canal) {
    link(
      `Canal dug by ${world.people[dug.personId].name} · H${dug.tick}`,
      dug.tick,
      dug.personId,
      site,
      `River at ${coordinates(intake)} · Field at ${coordinates(site)}`,
    );
    if (opened)
      link(
        `Bank opened by ${world.people[opened.personId].name} · H${opened.tick}`,
        opened.tick,
        opened.personId,
        site,
        `Intake at ${coordinates(intake)}`,
      );
  }

  if (field.canal) work(field.canal);
  if (!field.diversion) return;
  const { canal, tick, drawn, seeped, tail, tailGrowerId } = field.diversion;
  const local = canal.site.x === site.x && canal.site.y === site.y;
  const downstream = tail?.x === site.x && tail.y === site.y;
  if (!local) work(canal);
  const outcome =
    !local && !downstream
      ? "No water left for this field"
      : drawn === seeped
        ? "Canal ran dry in the sand"
        : "One measure reached this field";
  link(
    `${outcome} · H${tick}`,
    tick,
    canal.growerId,
    canal.site,
    `${drawn} drawn at ${coordinates(canal.intake)} · ${seeped} lost to seepage`,
  );
  if (tail && tailGrowerId != null)
    link(
      `${world.people[tailGrowerId].name}’s downstream row · H${tick}`,
      tick,
      tailGrowerId,
      tail,
      `One measure ran from ${coordinates(canal.site)} to ${coordinates(tail)}`,
    );
}
