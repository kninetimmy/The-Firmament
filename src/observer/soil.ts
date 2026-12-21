import type { Camp, World } from "./model";

export function soilTrace(
  world: World,
  { soil, field }: Camp,
  link: (label: string, hour: number, personId: number, detail: string) => void,
) {
  if (!soil) return;
  const { fertility, lastCrop, bareSince, recovery, clover } = soil;
  const condition = clover
    ? "Clover growing in place of food."
    : field
      ? field.portions
        ? "This ripe crop has already drawn on the soil."
        : fertility === 1
          ? "Thin soil cost this row one potential portion."
          : "Food crop growing."
      : bareSince != null && fertility < 3
        ? `Fallow since H${bareSince}. Next recovery at H${bareSince + 72} if left bare.`
        : "Ready for planting.";
  link(
    `Soil fertility · ${fertility}/3`,
    lastCrop.tick,
    lastCrop.personId,
    `${condition} Last crop ripened at H${lastCrop.tick}.`,
  );
  if (clover)
    link(
      `Clover sown by ${world.people[clover.personId].name} · H${clover.tick}`,
      clover.tick,
      clover.personId,
      `One measure of forage used. Ready to dig in at H${clover.tick + 24}.`,
    );
  if (!recovery) return;
  const { code, work, source } = recovery;
  const label = {
    SpreadManure: "Goat manure spread",
    TurnedClover: "Clover dug in",
    FallowRecovery: "Fallow ground recovered",
  }[code];
  link(
    `${label} · H${work.tick}`,
    work.tick,
    work.personId,
    code === "FallowRecovery" ? "Three days without a crop." : world.people[work.personId].name,
  );
  if (source)
    link(
      `${code === "SpreadManure" ? "Goats fed" : "Clover sown"} · H${source.tick}`,
      source.tick,
      source.personId,
      world.people[source.personId].name,
    );
}
