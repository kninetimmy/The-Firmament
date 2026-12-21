import type { CropSource, Incident, World } from "./model";

export type CropLink = { label: string; hour: number; id: number };

// The same row can supply several portions. One person can shelve only one per hour.
export function cropHistory(world: World, events: Incident[]) {
  const key = (crop: CropSource) => `${crop.storedBy}:${crop.storedAt}`;
  const uses = new Map<string, CropLink[]>();
  function trace(crop: CropSource | undefined, event: Incident, label: string) {
    if (!crop) return;
    const portion = key(crop);
    const links = uses.get(portion) ?? [];
    links.push({
      label: `${label} · ${world.people[event.personId].name}`,
      hour: event.tick,
      id: event.personId,
    });
    uses.set(portion, links);
  }
  for (const e of events) {
    if (e.tick > world.tick) continue;
    if (e.code === "PreservedStock" && e.dryingJob) {
      trace(e.dryingJob.stock.food.crop, e, "Dried");
      trace(e.dryingJob.batch?.extra.food.crop, e, "Dried");
      trace(e.dryingJob.wage.food.crop, e, "Drying wage");
    }
    if (e.code === "ShapedPot") trace(e.pot?.job?.wage.food.crop, e, "Potter’s wage");
    if (e.code === "SealedPot") trace(e.pot?.portion?.food.crop, e, "Sealed");
    if (e.code !== "StoredCrop") trace(e.crop, e, e.kind);
  }
  return (event: Incident): CropLink[] | undefined => {
    const crop = event.crop;
    if (!crop || event.tick > world.tick) return;
    if (event.code !== "StoredCrop")
      return [
        {
          label: `Stored crop · ${world.people[crop.storedBy].name}`,
          hour: crop.storedAt,
          id: crop.storedBy,
        },
      ];
    return [
      {
        label: `Earlier loss · ${world.people[crop.storedBy].name}`,
        hour: crop.sawSpoilageAt,
        id: crop.storedBy,
      },
      {
        label: `Row sown · ${world.people[crop.growerId].name}`,
        hour: crop.sownAt,
        id: crop.growerId,
      },
      ...(uses.get(key(crop)) ?? []),
    ];
  };
}
