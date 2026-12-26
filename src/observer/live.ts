import type { Monitor } from "./metrics";
import type { Cell, Frame, Person, World } from "./model";

type Rows<T> = { added: T[]; edits: Record<number, T> };
type Update = {
  revision: string;
  from: string | null;
  world: Omit<World, "people" | "patches" | "shelters" | "camps" | "fellings">;
  detail: Person;
  people: Rows<Person>;
  rememberedSites: Rows<Cell[]>;
  moves: (Pick<Person, "id" | "hunger" | "thirst" | "fatigue"> &
    Partial<Pick<Person, "at" | "goal">>)[];
  patches: Rows<World["patches"][number]>;
  camps: Rows<NonNullable<World["camps"]>[number]> | null;
  shelters: Rows<NonNullable<World["shelters"]>[number]> | null;
  fellings: Rows<NonNullable<World["fellings"]>[number]> | null;
};

function merge<T>(rows: Rows<T>, previous?: T[]) {
  const result = previous ? previous.concat(rows.added) : rows.added;
  for (const [index, value] of Object.entries(rows.edits)) {
    const i = Number(index);
    if (!Number.isInteger(i) || i < 0 || i >= (previous?.length ?? 0))
      throw new Error("Invalid map edit.");
    result[i] = value;
  }
  return result;
}

type View = { world: World; roster: Person[]; revision: string; focus: number };

export function receive(update: Update, previous?: View): View {
  if (update.from !== null && update.from !== previous?.revision)
    throw new Error("Missing map revision.");
  const prior = update.from === null ? undefined : previous;
  const old = prior?.world;
  const roster = merge(update.people, prior?.roster);
  for (const move of update.moves) {
    if (roster[move.id]?.id !== move.id) throw new Error("Unknown map traveller.");
    roster[move.id] = { ...roster[move.id], ...move };
  }
  // Keep the roster independent of the open journal, including when switching people while paused.
  const { detail, revision } = update;
  if (roster[detail.id]?.id !== detail.id) throw new Error("Unknown map selection.");
  const people = roster.slice();
  people[detail.id] = detail;
  const world = {
    ...update.world,
    people,
    rememberedSites: merge(update.rememberedSites, old?.rememberedSites),
    patches: merge(update.patches, old?.patches),
    camps: update.camps ? merge(update.camps, old?.camps) : undefined,
    shelters: update.shelters ? merge(update.shelters, old?.shelters) : undefined,
    fellings: update.fellings ? merge(update.fellings, old?.fellings) : undefined,
  };
  return { world, roster, revision, focus: detail.id };
}

type LiveFrame = Frame & View & { tag: string | null };

// A fresh ID per page load. getRandomValues also works on private HTTP links.
const viewer = Array.from(crypto.getRandomValues(new Uint32Array(4)), (word) =>
  word.toString(16).padStart(8, "0"),
).join("");

export async function read(
  person?: number,
  previous?: LiveFrame,
  meter?: Monitor,
  signal?: AbortSignal,
): Promise<LiveFrame> {
  const params = new URLSearchParams({ viewer });
  if (person !== undefined) params.set("person", String(person));
  if (previous) params.set("from", previous.revision);
  const tag = previous?.focus === person ? previous?.tag : null;
  const start = meter ? performance.now() : 0;
  const response = fetch(`/api/map?${params}`, {
    signal,
    cache: "no-store",
    headers: tag ? { "If-None-Match": tag } : {},
  });
  const reply = await (meter ? meter.wait("Waiting for headers", response) : response);
  signal?.throwIfAborted();
  if (reply.status === 304 && previous && tag) {
    meter?.unchanged(start);
    return previous;
  }
  if (!reply.ok) throw new Error(`World unavailable (${reply.status})`);
  const headers = meter ? performance.now() : 0;
  const text = meter ? await meter.wait("Downloading body", reply.text()) : undefined;
  const body = meter ? performance.now() : 0;
  const { update, ...clock } = text === undefined ? await reply.json() : JSON.parse(text);
  signal?.throwIfAborted();
  const parsed = meter ? performance.now() : 0;
  const view = receive(update, previous);
  meter?.map(reply.url, {
    start,
    headers,
    body,
    parsed,
    merged: performance.now(),
    full: update.from === null,
    hours: view.world.tick - (previous?.world.tick ?? view.world.tick),
    characters: text?.length ?? 0,
  });
  return { ...clock, ...view, tag: reply.headers.get("ETag") };
}
