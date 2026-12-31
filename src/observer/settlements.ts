import {
  inspectHome,
  plotLink,
  plotOccupancy,
  plotOrchard,
  type PlotView,
  shelterPieces,
} from "./close-up-plots";
import { windbreakLinks } from "./construction";
import { edgeCondition } from "./copper";
import { seedTrace } from "./crop-selection";
import { canalTrace } from "./irrigation";
import {
  type Camp,
  type Cell,
  campConnections,
  campLabel,
  campStatus,
  dependent,
  householdIndex,
  households,
  lifeLabel,
  type Mandate,
  vanished,
  wellState,
  type World,
} from "./model";
import { soilTrace } from "./soil";
import { territoryTrace } from "./territory-journal";
import { townServices } from "./town-center";
import { townPopulation, townTrace, transportTags } from "./towns";

export function address({ x, y }: Cell) {
  return `(${x}, ${y})`;
}

function quantity(count: number, unit: string) {
  return `${count} ${unit}${count === 1 ? "" : "s"}`;
}

export function potteryShelf(
  world: World,
  camp: Camp,
  link: (label: string, hour: number, personId: number, detail?: string) => void,
) {
  const { workshop, pot, ore, beads, lastSmelt, blade } = camp;
  if (workshop) {
    const { builderId, builtAt, practiceAt, load } = workshop;
    const builder = world.people[builderId].name;
    link(
      `Pottery workshop · ${builder} · H${builtAt}`,
      builtAt,
      builderId,
      load ? "One load of clay ready" : "No clay on the bench",
    );
    link(`${builder}’s earlier firing · H${practiceAt}`, practiceAt, builderId);
    if (workshop.kiln) {
      const { lining, flue, fuel } = workshop.kiln;
      link(
        `Clay-lined kiln · H${lining.dugAt}`,
        lining.dugAt,
        lining.diggerId,
        `Bank at ${address(lining.bank)}`,
      );
      if (flue) link(`Smelter · H${flue.tick}`, flue.tick, flue.personId);
      if (fuel)
        link(
          `Charcoal from a pole stored at H${fuel.pole.storedAt}`,
          fuel.pole.storedAt,
          fuel.pole.supplierId,
          `Pole from ${address(fuel.pole.tree)} · Banked at H${fuel.savedAt}`,
        );
    }
    if (load)
      link(
        `Clay brought by ${world.people[load.diggerId].name} · H${load.dugAt}`,
        load.dugAt,
        load.diggerId,
        `Bank at ${address(load.bank)}`,
      );
  }
  for (const load of ore ?? []) {
    if (load.deliveredAt != null)
      link(
        `Rock delivered by ${world.people[load.diggerId].name} · H${load.deliveredAt}`,
        load.deliveredAt,
        load.diggerId,
        `Waiting at the pit · Dug at ${address(load.sight.site)}`,
      );
  }
  if (lastSmelt) {
    const { makerId, tick, bead } = lastSmelt;
    link(
      `${bead ? "Copper bead" : "No metal"} · ${world.people[makerId].name} · H${tick}`,
      tick,
      makerId,
      `${quantity(beads ?? 0, "bead")} at camp · Trace the rock and charcoal`,
    );
  }
  if (blade) {
    const { made, repair, lastUse } = blade;
    link(
      `Copper blade · ${world.people[made.personId].name} · H${made.tick}`,
      made.tick,
      made.personId,
      edgeCondition(blade),
    );
    if (repair) link(`Edge repaired · H${repair.tick}`, repair.tick, repair.personId);
    if (lastUse) link(`Row thinned · H${lastUse.tick}`, lastUse.tick, lastUse.personId);
  }
  windbreakLinks(world, camp, link);
  if (!pot) return;
  const { makerId, clay, shapedAt, firedAt, fuel, sealedAt, portion, spoilsAt } = pot;
  if (pot.job) {
    const { diggerId, dugAt, wage } = pot.job;
    const hour = wage.tradedAt ?? wage.food.packedAt;
    link(
      `Clay for this pot · ${world.people[diggerId].name} · H${dugAt}`,
      dugAt,
      diggerId,
      `Bank at ${address(clay)}`,
    );
    link(
      `Potter’s wage · ${world.people[wage.gathererId].name} · H${hour}`,
      hour,
      wage.gathererId,
      wage.food.crop
        ? `One portion from the row sown at H${wage.food.crop.sownAt}`
        : `One portion from ${world.patches[wage.food.patchId].name}`,
    );
    if (world.tick > shapedAt)
      link(`Follow ${world.people[makerId].name}’s wage · H${shapedAt + 1}`, shapedAt + 1, makerId);
  }
  link(
    `Clay vessel · Shaped by ${world.people[makerId].name} · H${shapedAt}`,
    shapedAt,
    makerId,
    `Clay from the bank at ${address(clay)}${firedAt === null ? " · Unfired" : ""}`,
  );
  if (firedAt !== null)
    link(`Fired in a pit · H${firedAt}`, firedAt, makerId, portion ? undefined : "Empty");
  if (fuel)
    link(
      `${pot.charcoalAt == null ? "Spare pole burned" : `Charcoal saved at H${pot.charcoalAt}`} · Stored by ${world.people[fuel.supplierId].name} · H${fuel.storedAt}`,
      fuel.storedAt,
      fuel.supplierId,
      `Tree at ${address(fuel.tree)}`,
    );
  if (portion) {
    const { gathererId, tradedAt, food } = portion;
    const hour = tradedAt ?? food.packedAt;
    const source = `${tradedAt == null ? "Gathered" : "Traded"} by ${world.people[gathererId].name} · H${hour}`;
    link(
      food.crop
        ? `1 sealed portion from the row sown at H${food.crop.sownAt}`
        : `1 sealed portion from ${world.patches[food.patchId].name}`,
      hour,
      gathererId,
      source +
        (sealedAt === null ? "" : ` · Sealed H${sealedAt}`) +
        (spoilsAt === null ? "" : ` · Spoils at H${spoilsAt}`),
    );
  }
}

function voteResult(vote: Mandate) {
  const rule = vote.open ? "Share the last portion" : "Contributor first";
  return `${rule} · ${vote.forSharing} for sharing, ${vote.against} against`;
}

function founding(world: World, camp: Camp) {
  if (camp.well && camp.uses === 0)
    return `Dug by ${world.people[camp.well.diggerId].name} · H${camp.well.dugAt}`;
  if (!camp.origin) return `Founded by ${world.people[camp.builderId].name} · H${camp.founded}`;
  const { from, settledAt } = camp.origin;
  return `Settled by ${founders(world, camp.origin)} from ${address(from)} · H${settledAt}`;
}

function founders(world: World, { leaderId, partnerId, founders }: NonNullable<Camp["origin"]>) {
  const leader = world.people[leaderId].name;
  if (founders) return `${leader} and ${quantity(founders.length - 1, "other adult")}`;
  return partnerId == null ? leader : `${leader} and ${world.people[partnerId].name}`;
}

export function settlementList(world: World, open: (camp: Camp) => void, view?: PlotView) {
  const population = townPopulation(world);
  const at = householdIndex(world);
  const orchards = new Set<string>();
  if (!view?.memory) {
    for (const patch of world.patches) if (patch.orchard) orchards.add(address(patch.site));
  }
  return (world.camps ?? [])
    .filter((camp) => !vanished(camp))
    .map((camp) => ({ camp, members: at(camp.site) }))
    .sort(
      (a, b) =>
        (population.get(b.camp) ?? 0) - (population.get(a.camp) ?? 0) ||
        b.members.length - a.members.length,
    )
    .map(({ camp, members }) => ({
      title: `${campLabel(camp, world.tick)} ${address(camp.site)} · ${quantity(members.length, "resident")}`,
      detail:
        (camp.territory
          ? `Territory of ${camp.territory.name}${camp.territory.claims.length ? "" : " (lapsed)"} · `
          : "") +
        (camp.commons ? `Meeting place · ${population.get(camp) ?? 0} nearby · ` : "") +
        townServices(camp) +
        (camp.granary ? `Granary · ${quantity(camp.granary.stock.length, "portion")} · ` : "") +
        (camp.proposal ? "Proposed settlement · " : "") +
        (camp.origin?.founders || camp.lastClearance?.party ? "Group settlement · " : "") +
        (camp.origin?.returnHeading != null ? "Charted port · " : "") +
        (camp.freighter ? "Shipyard · " : "") +
        (camp.freight || camp.roadworks ? `${transportTags(camp)} · ` : "") +
        founding(world, camp) +
        (orchards.has(address(camp.site)) ? " · Orchard" : "") +
        (camp.tally ? " · Council tally" : "") +
        (camp.lastClearance ? " · Reclaimed" : "") +
        (camp.field ? " · Field" : "") +
        (camp.soil?.clover ? " · Clover" : "") +
        (camp.herd ? ` · ${quantity(camp.herd.count, "goat")}` : "") +
        (members.length ? ` · ${members.map((p) => p.name).join(", ")}` : ""),
      choose: () => open(camp),
    }));
}

export function inspectSettlement(
  root: HTMLElement,
  world: World,
  camp: Camp,
  actions: {
    locate: () => void;
    history: () => void;
    chapter: () => void;
    records?: () => void;
    person: (id: number) => void;
    revisit: (hour: number, id: number, site?: Cell) => void;
    settlement: (camp: Camp) => void;
    back: () => void;
  },
  view?: PlotView,
) {
  const node = (tag: string, label: string) => {
    const item = document.createElement(tag);
    item.textContent = label;
    return item;
  };
  function link(label: string, onclick: () => void, detail?: string) {
    plotLink(root, label, onclick, detail);
  }
  function orchard() {
    plotOrchard(root, world, camp.site, actions.revisit, view?.memory);
  }
  function livestock() {
    if (!camp.herd) return;
    const { count, keeperId, fedAt, milkedAt } = camp.herd;
    link(
      `${view ? "Livestock · " : ""}${quantity(count, "goat")} · ${world.people[keeperId].name}`,
      () => actions.revisit(fedAt, keeperId),
      `Fed H${fedAt}${milkedAt ? ` · Milked H${milkedAt}` : ""}`,
    );
  }

  const members = households(world, camp.site);
  const here = members.filter((p) => p.at.x === camp.site.x && p.at.y === camp.site.y);
  const stock = camp.reserve ?? (camp.store ? [camp.store] : []);
  const roofers = members.filter((p) => p.lesson);
  const standalone = camp.well && camp.uses === 0;
  const source = camp.well?.stage === "hole" ? "Water hole" : "Well";
  const ruined = campStatus(camp, world.tick, false) === "ruins";
  const label = (view && (ruined || camp.debris) ? "Ruin · " : "") + campLabel(camp, world.tick);
  root.append(
    node("h3", standalone ? label : `${label} · ${quantity(members.length, "resident")}`),
  );
  if (!standalone)
    root.append(
      node(
        "p",
        (view
          ? plotOccupancy(camp.site, members)
          : `${here.length} here · ${members.length - here.length} away`) +
          ` · ${quantity(roofers.length, "roofer")}`,
      ),
    );
  if (view) {
    if (!standalone) {
      const pieces = camp.debris
        ? `${quantity(camp.debris.pieces, "piece")} of timber under the stones`
        : !ruined && camp.shelter
          ? shelterPieces(camp.shelter)
          : "No standing shelter";
      root.append(node("p", pieces));
    }
    inspectHome(root, world, camp.site, actions.person);
    livestock();
    orchard();
  }
  link("Locate on map", actions.locate);
  if (camp.freighter) {
    const { builderId, startedAt, hull } = camp.freighter;
    root.append(node("h3", "Shipyard"));
    link(
      `Hold framed · H${startedAt}`,
      () => actions.revisit(startedAt, builderId, camp.site),
      `${world.people[builderId].name} set aside timber for a six-portion hold.`,
    );
    if (hull)
      link(
        `Hull fitted · H${hull.fittedAt}`,
        () => actions.revisit(hull.fittedAt, hull.fitterId, camp.site),
        `${world.people[hull.fitterId].name} fitted the hull. The crew still needs two meals.`,
      );
    else root.append(node("p", "Waiting for a hull or shore wood."));
  }
  const { records } = actions;
  townTrace(
    world,
    camp,
    (label, hour, id, detail) => link(label, () => actions.revisit(hour, id), detail),
    records && ((label, detail) => link(label, records, detail)),
  );
  if (camp.well) {
    const { dugAt, diggerId } = camp.well;
    link(
      `${source} dug by ${world.people[diggerId].name} · H${dugAt}`,
      () => actions.revisit(dugAt, diggerId),
      wellState(camp.well)?.condition,
    );
  }
  if (!view) orchard();
  if (standalone) {
    link(`${source} history`, actions.history);
    link("All settlements", actions.back);
    return;
  }
  link(
    "Settlement history",
    actions.history,
    `First cleared by ${world.people[camp.builderId].name} at H${camp.founded} · Last used H${camp.lastUsed}`,
  );
  const ruin = camp.debris ?? camp.lastClearance?.ruin;
  if (ruin) {
    const { frame, tick, pieces } = ruin;
    const builder = frame?.builderId ?? camp.builderId;
    if (frame)
      link(`${frame.kind} by ${world.people[builder].name} · H${frame.tick}`, () =>
        actions.revisit(frame.tick, builder),
      );
    link(
      `Fell to ruin · H${tick}`,
      () => actions.revisit(tick, builder),
      `${quantity(pieces, "piece")} of timber under the stones`,
    );
  }
  if (camp.lastClearance) {
    const { personId, tick, ruin } = camp.lastClearance;
    link(
      `Reclaimed by ${world.people[personId].name} · H${tick}`,
      () => actions.revisit(tick, personId),
      `One hour clearing the site · ${quantity(ruin.pieces, "piece")} recovered`,
    );
    const roof = camp.shelter?.parts.find((part) => part.kind === "Roof" && part.tick > tick);
    if (roof)
      link(`Roof by ${world.people[roof.builderId].name} · H${roof.tick}`, () =>
        actions.revisit(roof.tick, roof.builderId),
      );
  }
  if (camp.lastDamage) {
    const { tick, cause, roofLost } = camp.lastDamage;
    link(
      `${cause} · H${tick}`,
      () => actions.revisit(tick, camp.builderId),
      roofLost ? "Roof torn away" : "Site struck",
    );
  }
  if (camp.field) {
    const { sownAt, growerId, seedPatchId, tendedAt, ripeAt, portions } = camp.field;
    const stage = portions
      ? `${quantity(portions, "portion")} ripe`
      : tendedAt
        ? `Tended H${tendedAt} · Due H${ripeAt}`
        : "Needs tending";
    link(
      `Field · ${stage}`,
      () => actions.revisit(sownAt, growerId),
      camp.field.twinSeed
        ? `${world.people[growerId].name} replanted selected seed at H${sownAt}.`
        : `${world.people[growerId].name} sowed seed from ${world.patches[seedPatchId].name} at H${sownAt}.`,
    );
    canalTrace(world, camp, (label, hour, id, site, detail) =>
      link(label, () => actions.revisit(hour, id, site), detail),
    );
  }
  soilTrace(world, camp, (label, hour, id, detail) =>
    link(label, () => actions.revisit(hour, id), detail),
  );
  seedTrace(world, camp, (label, hour, id, detail) =>
    link(label, () => actions.revisit(hour, id), detail),
  );
  if (!view) livestock();
  const vote = camp.mandate;
  if (vote) {
    link(
      `Keeper: ${world.people[vote.keeperId].name} · H${vote.since}`,
      () => actions.revisit(vote.since, vote.keeperId),
      voteResult(vote),
    );
  } else root.append(node("p", "No elected keeper."));
  if (camp.tally) {
    const { markedAt, vote: recorded } = camp.tally;
    link(
      `Council tally · ${world.people[recorded.keeperId].name} · H${markedAt}`,
      () => actions.revisit(markedAt, recorded.keeperId),
      `Vote H${recorded.since} · ${voteResult(recorded)}`,
    );
  }

  territoryTrace(
    world,
    camp,
    (tag, text) => root.append(node(tag, text)),
    (label, hour, id, detail) => link(label, () => actions.revisit(hour, id), detail),
  );

  const { branches } = campConnections(world, camp);
  if (camp.origin || camp.lastClearance?.party || branches.length)
    root.append(node("h3", "Founding journeys"));
  if (camp.origin?.returnHeading != null)
    link("The Other Shore", actions.chapter, "Revisit the crossing and the founding of this port.");
  for (const journey of [camp.origin, camp.lastClearance?.party]) {
    if (!journey) continue;
    const { from, departedAt, settledAt, leaderId } = journey;
    const source = world.camps?.find((c) => c.site.x === from.x && c.site.y === from.y);
    if (source)
      link(
        `Source camp ${address(from)}`,
        () => actions.settlement(source),
        `${campLabel(source, world.tick)} at H${world.tick}`,
      );
    link(
      `Departed ${address(from)} · H${departedAt}`,
      () => actions.revisit(departedAt, leaderId, from),
      founders(world, journey),
    );
    link(`Settled here · H${settledAt}`, () => actions.revisit(settledAt, leaderId));
    if (journey.returnHeading != null) {
      const bearing = ["east", "south", "west", "north"][journey.returnHeading];
      link(
        `Return chart · ${bearing} to ${address(from)}`,
        () => actions.revisit(settledAt, leaderId, camp.site),
        `${world.people[leaderId].name} marked this crossing at H${settledAt}. Supplies depend on the next harvest.`,
      );
    }
    for (const id of journey.founders ?? [])
      link(`Founder · ${world.people[id].name}`, () => actions.person(id));
  }
  for (const branch of branches) {
    for (const journey of [branch.origin, branch.lastClearance?.party]) {
      if (!journey || journey.from.x !== camp.site.x || journey.from.y !== camp.site.y) continue;
      const next =
        journey.founders &&
        [camp.origin, camp.lastClearance?.party].some(
          (start) => start?.founders && start.settledAt < journey.departedAt,
        );
      link(
        `${next ? "Second-generation settlement" : "Founded from here"} · ${address(branch.site)}`,
        () => actions.settlement(branch),
        `${founders(world, journey)} · Left H${journey.departedAt} · Settled H${journey.settledAt}`,
      );
    }
  }

  root.append(
    node("h3", "Stores"),
    node(
      "p",
      `${quantity(stock.length, "food portion")} · ${quantity(camp.woodpile?.length ?? 0, "pole")} · Loose wood: ${camp.shelter?.branches ?? 0}`,
    ),
  );
  for (const { food, tradedAt, gathererId, goatPack } of stock) {
    if (food.millerId != null && food.driedAt != null) {
      const { millerId, driedAt } = food;
      link(
        `Milled cake · H${driedAt}`,
        () => actions.revisit(driedAt, millerId),
        `${world.people[millerId].name} ground and dried a portion · Spoils H${food.spoilsAt}`,
      );
    }
    if (food.farmCrop) {
      const { site, growerId, sownAt, ripeAt } = food.farmCrop;
      link(
        `Harvest from ${address(site)} · H${food.packedAt}`,
        () => actions.revisit(sownAt, growerId, site),
        `${world.people[growerId].name} sowed at H${sownAt} · Ripe H${ripeAt} · Spoils H${food.spoilsAt}`,
      );
      continue;
    }
    if (food.crop) {
      const { storedAt, storedBy, growerId, sownAt, ripeAt } = food.crop;
      link(
        `Crop stored by ${world.people[storedBy].name} · H${storedAt}`,
        () => actions.revisit(storedAt, storedBy),
        `Sown by ${world.people[growerId].name} at H${sownAt} · Ripe H${ripeAt} · ${food.driedAt != null ? `Dried H${food.driedAt} · ` : ""}Spoils at H${food.spoilsAt}`,
      );
      continue;
    }
    const hour = tradedAt ?? food.packedAt;
    const method = goatPack ? "Pack goat led" : tradedAt ? "Traded" : "Stocked";
    const source = goatPack ? `Extra portion from ${world.patches[food.patchId].name} · ` : "";
    link(
      `${method} by ${world.people[gathererId].name} · H${hour}`,
      () => actions.revisit(hour, gathererId),
      `${source}Spoils at H${food.spoilsAt}`,
    );
    if (goatPack) {
      const { keeperId, fedAt, grewAt } = goatPack;
      link(
        `Herd fed by ${world.people[keeperId].name} · H${fedAt}`,
        () => actions.revisit(fedAt, keeperId),
        `Kid born H${grewAt} · One extra ration of browse for the trip`,
      );
    }
  }
  potteryShelf(world, camp, (label, hour, id, detail) =>
    link(label, () => actions.revisit(hour, id), detail),
  );
  if (camp.rack) {
    const { makerId, builtAt, batches, pole } = camp.rack;
    link(
      `Drying rack by ${world.people[makerId].name} · H${builtAt}`,
      () => actions.revisit(builtAt, makerId),
      `${quantity(batches, "double load")} dried`,
    );
    link(`Rack pole from ${world.people[pole.supplierId].name} · H${pole.storedAt}`, () =>
      actions.revisit(pole.storedAt, pole.supplierId),
    );
  }
  for (const pole of camp.woodpile ?? []) {
    link(
      `Pole from ${world.people[pole.supplierId].name} · H${pole.storedAt}`,
      () => actions.revisit(pole.storedAt, pole.supplierId),
      `Tree at (${pole.tree.x}, ${pole.tree.y})`,
    );
  }

  root.append(node("h3", "Households and relationships"));
  if (!members.length) root.append(node("p", "Nobody has a base here."));
  for (const p of members) {
    const facts = [lifeLabel(world, p), p.goal.action];
    if (p.parentId !== undefined) facts.push(`Child of ${world.people[p.parentId].name}`);
    if (p.caregiver && dependent(world, p))
      facts.push(`In ${world.people[p.caregiver.personId].name}’s care`);
    if (p.custom)
      facts.push(
        `${world.people[p.custom.teacherId].name} taught ${p.custom.shareLast ? "sharing" : "contributor priority"}`,
      );
    link(p.name, () => actions.person(p.id), facts.join(" · "));
    for (const e of p.encounters ?? []) {
      link(`${p.name}: ${world.people[e.otherId].name} ${e.action} · H${e.tick}`, () =>
        actions.revisit(e.tick, p.id),
      );
    }
  }
  link("All settlements", actions.back);
}
