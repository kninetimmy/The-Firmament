import { coordinates } from "./life-story";
import type { Camp, KilnBatch, MasonryWork, World } from "./model";

export function windbreakLinks(
  world: World,
  { shelter, windbreak }: Camp,
  link: (label: string, hour: number, personId: number, detail?: string) => void,
) {
  if (!windbreak) return;
  const { clay, water, bricks, cement, footing, wall, sand, glass, fitted, lastBreak } = windbreak;
  const bank = coordinates(clay.bank);
  function work(label: string, { personId, tick }: MasonryWork, detail?: string) {
    link(`${label} · ${world.people[personId].name} · H${tick}`, tick, personId, detail);
  }
  function firing(label: string, batch: KilnBatch) {
    const { supplierId, storedAt, tree } = batch.fuel;
    work(label, batch);
    work(
      "Spare pole burned",
      { personId: supplierId, tick: storedAt },
      `Tree at ${coordinates(tree)}`,
    );
    work("Earlier pottery firing", { personId: batch.personId, tick: batch.practiceAt });
  }

  work(
    "Clay bricks moulded",
    { personId: clay.diggerId, tick: clay.dugAt },
    `Clay and shells from ${bank}`,
  );
  if (bricks) firing("Bricks and shell lime fired", bricks);
  if (cement) work("Cement ground", cement, "Shell lime and one crushed brick");
  if (footing)
    work("Concrete poured", footing, `Gravel from ${bank} · Water from ${coordinates(water)}`);
  if (wall) work("Brick windbreak built", wall);
  if (lastBreak) work("Pane shattered", lastBreak, "Concrete footing and brick wall survived");
  if (sand) work("Sand gathered", sand, `Bank at ${bank}`);
  if (glass) firing("Glass pane cast", glass);
  if (fitted) {
    const roof = shelter?.parts.at(-1);
    const sealed = roof?.kind === "Roof" && roof.tick <= fitted.tick;
    work(
      "Window sealed",
      fitted,
      sealed ? "Sheltered sleep · 16 fatigue per hour" : "New roof · Needs resealing",
    );
  }
}
