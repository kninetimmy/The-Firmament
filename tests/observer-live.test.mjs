import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";
import { setImmediate } from "node:timers/promises";
import { read, receive } from "../src/observer/live.ts";
import { monitor } from "../src/observer/metrics.ts";

const rows = (...added) => ({ added, edits: {} });
const start = {
  revision: "one", from: null, world: { tick: 1 }, detail: { id: 0, memory: [1] },
  people: rows({ id: 0, memory: [] }, { id: 1, memory: [] }), moves: [],
  patches: rows({ id: 0, portions: 1 }), shelters: null, camps: null, fellings: rows(), rememberedSites: rows([], []),
};

test("the previous live view stays intact when the next person and hour arrive", () => {
  const old = receive(start);
  const next = receive({
    ...start, from: "one", revision: "two", world: { tick: 2 }, detail: { id: 1, memory: [2] },
    people: rows({id: 2}), moves: [{id: 0, hunger: 42}],
    rememberedSites: { added: [[]], edits: { 1: [{ x: 3, y: 5 }] } },
    patches: { added: [{id: 1}], edits: {0: {id: 0, portions: 0}} },
  }, old);
  assert.deepEqual(old.world.people[0].memory, [1]);
  assert.equal(old.world.patches[0].portions, 1);
  assert.equal(old.world.people.length, 2);
  assert.equal(next.world.people[0].hunger, 42);
  assert.deepEqual(next.world.people[0].memory, []);
  assert.deepEqual(next.world.people[1].memory, [2]);
  assert.equal(next.world.people[2].id, 2);
  assert.deepEqual(next.world.rememberedSites[1], [{ x: 3, y: 5 }]);
  assert.equal(next.world.patches[0].portions, 0);
  assert.equal(next.world.patches[1].id, 1);
  assert.equal(next.world.camps, undefined);
  assert.deepEqual(next.world.fellings, []);
});

test("reject an unrelated delta, accept a replacement host's complete frame", () => {
  const old = receive(start);
  assert.throws(() => receive({ ...start, from: "other" }, old), /map/i);
  assert.throws(() => receive({ ...start, from: "one", moves: [{ id: 22 }] }, old), /map/i);
  assert.equal(receive(start, old).world.people.length, 2);
});

test("each tab sends its own stable viewer ID even without the meter", async (t) => {
  const other = await import("../src/observer/live.ts?second-tab");
  const viewers = [];
  t.mock.method(globalThis, "fetch", async (url) => {
    viewers.push(new URL(url, "http://localhost").searchParams.get("viewer"));
    return mapReply();
  });
  const first = await read(0);
  await other.read(0);
  await read(1, first);
  assert.match(viewers[0], /^[0-9a-f]{32}$/);
  assert.notEqual(viewers[1], viewers[0]);
  assert.equal(viewers[2], viewers[0]);
});

test("the optional meter reports complete and incremental maps without changing the live view", async (t) => {
  const panel = { textContent: "" };
  const meter = monitor(panel);
  const replies = [
    new Response(JSON.stringify({ update: start }), { headers: { ETag: "one" } }),
    new Response(JSON.stringify({
      update: { ...start, from: "one", revision: "two", world: { tick: 6 }, people: rows(), patches: rows() },
    }), { headers: { ETag: "two" } }),
    new Response(null, { status: 304 }),
  ];
  t.mock.method(globalThis, "fetch", async () => replies.shift());
  const first = await read(0, undefined, meter);
  meter.frame(performance.now() + 1000);
  assert.match(panel.textContent, /Full/);
  const next = await read(0, first, meter);
  assert.equal(next.world.tick, 6);
  assert.equal(next.world.people.length, 2);
  assert.equal(await read(0, next, meter), next);
  meter.frame(performance.now() + 2000);
  assert.match(panel.textContent, /Delta/);
  assert.match(panel.textContent, /\+5 h/);
  assert.match(panel.textContent, /unchanged/);
});

function mapReply(clock = {}) {
  const update = {
    ...start,
    world: { tick: 12, seed: 1407, events: [{ tick: 12, personId: 0, kind: "Rested" }] },
    detail: { id: 0, name: "Pia" },
  };
  return Response.json(
    { paused: false, tickMs: 2500, hoursPerSecond: 1, secondsPerDay: 60, update, ...clock },
    { headers: { ETag: "one" } },
  );
}

test("the meter times the first wait before drawing starts, then clears it on failure", async (t) => {
  const panel = { textContent: "" };
  let now = 0;
  t.mock.method(performance, "now", () => now);
  t.mock.timers.enable({ apis: ["setInterval"] });
  const headers = Promise.withResolvers();
  t.mock.method(globalThis, "fetch", () => headers.promise);
  const first = read(0, undefined, monitor(panel));
  now = 5000;
  t.mock.timers.tick(now);
  assert.match(panel.textContent, /Waiting for headers · 5000 ms/);
  headers.reject(new TypeError("offline"));
  await assert.rejects(first, /offline/);
  assert.doesNotMatch(panel.textContent, /Waiting for headers/);
});

test("a slow request shows its current stage beside the last completed map", async (t) => {
  const panel = { textContent: "" };
  let now = 0;
  t.mock.method(performance, "now", () => now);
  const meter = monitor(panel);
  const headers = Promise.withResolvers();
  const body = Promise.withResolvers();
  const replies = [mapReply(), headers.promise, unchanged()];
  t.mock.method(globalThis, "fetch", async () => replies.shift());
  const first = await read(0, undefined, meter);
  const next = read(0, first, meter);
  meter.frame(now = 800);
  assert.match(panel.textContent, /Full/);
  assert.match(panel.textContent, /Waiting for headers · 800 ms/);
  headers.resolve({ ok: true, headers: new Headers(), text: () => body.promise });
  await setImmediate();
  meter.frame(now = 6000);
  assert.match(panel.textContent, /Downloading body · 5200 ms/);
  assert.doesNotMatch(panel.textContent, /Waiting for headers/);
  body.resolve(await mapReply().text());
  await next;
  meter.frame(now = 6600);
  assert.doesNotMatch(panel.textContent, /Downloading body/);
  await read(0, first, meter);
  meter.frame(now = 7300);
  assert.match(panel.textContent, /unchanged/);
  assert.doesNotMatch(panel.textContent, /Waiting for headers|Downloading body/);
});

const unchanged = () => new Response(null, { status: 304 });
const offline = () => { throw new TypeError("Failed to fetch"); };
const stalled = (signal) => new Promise((_, reject) => {
  signal?.addEventListener("abort", () => reject(signal.reason), { once: true });
});

test("a cancelled poll finishing late cannot hide the new download", async (t) => {
  const panel = { textContent: "" };
  const meter = monitor(panel);
  const old = new AbortController();
  const late = Promise.withResolvers();
  const body = Promise.withResolvers();
  const replies = [mapReply(), late.promise, { ok: true, text: () => body.promise }];
  t.mock.method(globalThis, "fetch", async () => replies.shift());
  const first = await read(0, undefined, meter);
  const previous = read(0, first, meter, old.signal);
  old.abort();
  const current = read(0, first, meter);
  await setImmediate();
  late.resolve(unchanged());
  await assert.rejects(previous, { name: "AbortError" });
  meter.frame(performance.now() + 1000);
  assert.match(panel.textContent, /Downloading body/);
  body.reject(new TypeError("connection lost"));
  await assert.rejects(current, /connection lost/);
  meter.frame(performance.now() + 2000);
  assert.doesNotMatch(panel.textContent, /Downloading body|unchanged/);
});

// Run the real observer poll loop and controls without a browser, GPU or server.
async function observe(t, clock = {}) {
  t.mock.timers.enable({ apis: ["setTimeout"] });
  const nodes = new Map();
  function element(id) {
    if (!nodes.has(id)) nodes.set(id, {
      dataset: {}, setAttribute() {}, classList: { toggle() {}, add() {} },
      replaceChildren(...children) { this.children = children; },
    });
    return nodes.get(id);
  }
  globalThis.document = { getElementById: element, createElement: () => ({}) };
  globalThis.location = { search: "", port: "5080" };
  globalThis.window = { setTimeout, addEventListener() {}, matchMedia: () => ({ matches: true }) };
  t.after(() => {
    delete globalThis.window;
    delete globalThis.location;
    delete globalThis.document;
  });
  const replies = [mapReply(clock)];
  const requests = [];
  t.mock.method(globalThis, "fetch", async (url, options) => {
    requests.push({ url, ...options });
    const reply = replies.shift();
    return typeof reply === "function" ? reply(options.signal) : reply;
  });
  const hooks = registerHooks({
    resolve(name, context, next) {
      if (name === "./map")
        return next("data:text/javascript,export function openMap(){return {update(){},stop(){}}}", context);
      const local = context.parentURL?.includes(".ts") && /^\.\/[\w-]+$/.test(name);
      return next(local ? `${name}.ts` : name, context);
    },
  });
  try {
    await import(`../src/observer/main.ts?${encodeURIComponent(t.name)}`);
  } finally {
    hooks.deregister();
  }
  async function advance(ms = 400) {
    t.mock.timers.tick(ms);
    await setImmediate();
  }
  await advance(0);
  assert.equal(element("hour").textContent, "Hour 12", element("status").textContent);
  return { element, status: element("status"), replies, requests, advance };
}

test("a stalled map goes stale, stops claiming a live rate and resumes polling", async (t) => {
  const { element, status, replies, requests, advance } = await observe(t);
  replies.push(stalled, unchanged());
  await advance();
  assert.equal(requests.length, 2);
  assert.equal(status.hidden, true);
  await advance(5000);
  assert.match(status.textContent, /map stale.*last confirmed hour 12/i);
  assert.equal(element("rate").hidden, true);
  for (const id of ["clock", "speed", "suspend", "begin-age"]) assert.equal(element(id).disabled, true);
  await advance(25000);
  assert.equal(requests[1].signal.aborted, true);
  await advance();
  assert.equal(requests[2].headers["If-None-Match"], "one");
  assert.equal(status.hidden, true);
  assert.equal(element("clock").disabled, false);
  assert.equal(element("rate").hidden, false);
});

test("paused map confirmations restore contact without hiding storage or save problems", async (t) => {
  const { element, status, replies, advance } = await observe(t, { paused: true, storageWarning: "Low disk space" });
  for (let i = 0; i < 15; i++) {
    replies.push(unchanged());
    await advance();
    assert.equal(status.textContent, "Low disk space");
    assert.equal(element("pace").textContent, "Resume");
  }
  replies.push(offline, unchanged(), mapReply({ paused: true, failure: "Save failed" }), offline, unchanged());
  await advance();
  assert.match(status.textContent, /map stale.*last confirmed hour 12.*Low disk space/i);
  assert.equal(element("clock").disabled, true);
  await advance();
  assert.equal(status.textContent, "Low disk space");
  assert.equal(element("clock").disabled, false);
  await advance();
  assert.equal(status.textContent, "Save failed");
  await advance();
  assert.match(status.textContent, /map stale.*Save failed/i);
  await advance();
  assert.equal(status.textContent, "Save failed");
  assert.equal(element("clock").disabled, true);
});

test("a clock command without a reply stays uncertain through failed polls and is never replayed", async (t) => {
  const { element, status, replies, requests, advance } = await observe(t);
  replies.push(stalled, offline, mapReply({ paused: true }));
  const command = element("clock").onclick();
  assert.equal(element("clock").disabled, true);
  await advance(5000);
  assert.match(status.textContent, /map stale.*pause.*not yet confirmed/i);
  await advance(25000);
  await command;
  assert.match(status.textContent, /pause outcome unknown/i);
  await advance();
  assert.match(status.textContent, /pause outcome unknown/i);
  assert.equal(element("clock").disabled, true);
  await advance();
  assert.equal(status.hidden, true);
  assert.equal(element("pace").textContent, "Resume");
  assert.equal(element("clock").disabled, false);
  assert.deepEqual(requests.filter(r => r.method === "POST").map(r => r.url), ["/api/paused/true"]);
});

test("a lost map after an acknowledged command is not an unknown command outcome", async (t) => {
  const { element, status, replies, advance } = await observe(t);
  replies.push(new Response(null, { status: 204 }), offline, unchanged());
  await element("clock").onclick();
  assert.match(status.textContent, /map stale/i);
  assert.doesNotMatch(status.textContent, /unknown|not yet confirmed/i);
  await advance();
  assert.equal(status.hidden, true);
});

test("a rejected resume is distinct from losing its reply", async (t) => {
  const { element, status, replies, advance } = await observe(t, { paused: true, storageWarning: "Low disk space" });
  replies.push(new Response(null, { status: 409 }), unchanged());
  await element("clock").onclick();
  assert.match(status.textContent, /Resume failed \(409\).*Low disk space/);
  assert.doesNotMatch(status.textContent, /unknown|stale/i);
  await advance();
  assert.equal(status.textContent, "Low disk space");
});

test("only a confirmed Save & exit replaces the map, even if an old poll replies late", async (t) => {
  const { element, status, replies, requests, advance } = await observe(t, { saveName: "trial" });
  const late = Promise.withResolvers();
  replies.push(late.promise, offline, unchanged(), Response.json({ tick: 13 }));
  await advance();
  await element("suspend").onclick();
  assert.match(status.textContent, /Save & exit outcome unknown/);
  late.resolve(unchanged());
  await advance(0);
  assert.match(status.textContent, /Save & exit outcome unknown/);
  assert.equal(element("hour").textContent, "Hour 12");
  await advance();
  assert.equal(status.hidden, true);
  assert.equal(requests.filter(r => r.method === "POST").length, 1);
  await element("suspend").onclick();
  await advance(30000);
  assert.equal(requests.length, 5);
  assert.equal(status.children[0].textContent, "Saved trial at hour 13.");
});
