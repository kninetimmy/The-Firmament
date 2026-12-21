import type { Camp, World } from "./model";

export function seedTrace(
  world: World,
  { field, twinSeed, lastSeedLoss: loss }: Camp,
  link: (label: string, hour: number, personId: number, detail: string) => void,
) {
  if (field?.twinSeed) {
    const { growerId, keptAt, sownAt } = field.twinSeed;
    const result = field.portions
      ? `Paired fruit added one of the ${field.yield} portions at ripening.`
      : "One extra portion if the crop ripens.";
    link(
      `Paired fruit · Seed selected by ${world.people[growerId].name} · H${keptAt}`,
      keptAt,
      growerId,
      `From the row sown at H${sownAt}. ${result}`,
    );
  }
  if (twinSeed) {
    const { growerId, keptAt, sownAt, seedPatchId } = twinSeed;
    link(
      `Seed kept by ${world.people[growerId].name} · H${keptAt}`,
      keptAt,
      growerId,
      "One portion of paired fruit set aside for planting, not a meal. Frost can ruin it.",
    );
    link(
      `Parent row · H${sownAt}`,
      sownAt,
      growerId,
      `Original stock: ${world.patches[seedPatchId].name}`,
    );
  }
  if (loss) link(`${loss.kind} · H${loss.tick}`, loss.tick, loss.personId, loss.detail);
}
