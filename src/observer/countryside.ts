import { Container, Sprite, type Texture, TilingSprite } from "pixi.js";
import { block, oval, surface, tile } from "./art";
import type { Cell, Ecology, RegionLife, World } from "./model";
import { pixelTexture } from "./pixel-texture";
import { grain } from "./vegetation";

const ink = "#40362f";
const shadow = "#293d3268";

function well() {
  const g = surface(24, 23);
  oval(g, shadow, 13, 18, 10, 4);
  oval(g, ink, 11, 16, 9, 5);
  oval(g, "#8b826b", 11, 15, 8, 5);
  block(g, "#b5a68a", 4, 16, 5, 2);
  block(g, "#b5a68a", 9, 18, 5);
  block(g, "#625c51", 15, 17, 4, 2);
  block(g, "#625c51", 8, 18, 1, 2);
  block(g, "#625c51", 14, 19);
  oval(g, "#50493b", 11, 12, 9, 5);
  oval(g, "#d5c6a4", 11, 11, 8, 4);
  oval(g, "#314b4d", 11, 11, 6, 3);
  oval(g, "#468a8f", 11, 12, 5, 2);
  block(g, "#a5d7cc", 8, 12, 4);
  block(g, "#ebedce", 8, 11, 2);
  block(g, "#f4e5bc", 5, 8, 4);
  block(g, "#f4e5bc", 7, 14, 5);
  block(g, "#a1957c", 15, 14, 2);

  for (const x of [3, 17]) {
    block(g, ink, x, 3, 3, 9);
    block(g, "#ab7349", x + 1, 4, 1, 7);
  }
  block(g, ink, 2, 1, 19, 4);
  block(g, "#936342", 3, 2, 17, 2);
  block(g, "#d9a66c", 3, 2, 13);
  block(g, "#674e37", 12, 4, 1, 7);
  block(g, "#e0be82", 11, 4, 3, 2);
  return g.canvas;
}

function field(stage: "seed" | "green" | "ripe" | "clover") {
  const g = surface(26, 19);
  const clover = stage === "clover";
  const edge = clover ? "#344736" : "#5a4031";
  const soil = clover ? "#63784c" : "#aa794e";
  oval(g, shadow, 14, 14, 11, 4);
  block(g, edge, 4, 4, 18, 13);
  block(g, edge, 2, 6, 22, 10);
  block(g, soil, 4, 5, 18, 10);
  block(g, soil, 3, 7, 20, 7);
  block(g, clover ? "#95a968" : "#d5a472", 5, 5, 15);
  block(g, clover ? "#51603f" : "#825a40", 5, 15, 16);

  for (let row = 0; row < 3; row++) {
    const y = 7 + row * 4;
    block(g, clover ? "#4c633d" : "#7f5239", 4, y, 18);
    for (let x = 5 + (row % 2); x <= 21; x += 5) {
      if (stage === "seed") {
        block(g, "#e3b981", x, y, row % 2 ? 1 : 2);
      } else if (stage === "green") {
        block(g, "#364f31", x, y - 3, 1, 4);
        block(g, "#546d38", x - 1, y - 2, 3, 2);
        block(g, "#adbd6a", x - 1, y - 2);
        block(g, "#d0d88c", x + 1, y - 3);
      } else if (stage === "ripe") {
        block(g, "#654a2b", x, y - 5, 1, 6);
        block(g, "#a57639", x - 1, y - 5, 3, 4);
        block(g, "#ecc570", x, y - 5, 2, 3);
        block(g, "#fae2a1", x, y - 6, 1, 2);
        block(g, "#b4974c", x - 1, y - 2);
      } else {
        oval(g, "#365737", x, y - 1, 2, 1);
        block(g, "#87a45a", x - 2, y - 2, 2, 2);
        block(g, "#a9bd76", x + 1, y - 2, 2);
        if ((x + row) % 2) {
          block(g, "#af8295", x - 1, y - 4, 3, 2);
          block(g, "#efd2b9", x, y - 4, 2);
        }
      }
    }
  }
  return g.canvas;
}

function goat(flick: boolean) {
  const g = surface(25, 21);
  oval(g, shadow, 13, 17, 10, 3);
  block(g, ink, 2, flick ? 7 : 5, 2, 4);
  block(g, "#d2c3a0", 2, flick ? 7 : 5, 2);
  block(g, ink, 4, 8, 3, 3);
  for (const x of [7, 10, 15, 18]) {
    block(g, ink, x, 12, 2, x % 2 ? 5 : 6);
    block(g, "#a29579", x, 13, 1, 3);
  }

  oval(g, ink, 12, 10, 8, 4);
  oval(g, "#ad9a7b", 12, 10, 7, 3);
  oval(g, "#dfd2ae", 11, 9, 6, 2);
  block(g, "#f6ebcf", 7, 8, 6);
  block(g, "#c5b496", 7, 10, 2);

  // Recurved horns, a broad ear and a hanging beard distinguish the goat.
  block(g, ink, 15, 2, 3, 2);
  block(g, ink, 16, 3, 3, 4);
  block(g, ink, 20, 2, 2, 4);
  block(g, "#b9aa88", 16, 2, 1, 2);
  block(g, "#b9aa88", 17, 4, 1, 2);
  block(g, "#e3cf9c", 20, 2, 1, 3);
  block(g, ink, 14, flick ? 5 : 6, 4, 2);
  block(g, "#c7b493", 14, flick ? 5 : 6, 3);
  block(g, ink, 17, 5, 5, 6);
  block(g, ink, 20, 8, 4, 4);
  block(g, "#e6daba", 18, 6, 3, 4);
  block(g, "#c6b79a", 21, 9, 2, 2);
  block(g, ink, 20, 7);
  block(g, ink, 21, 12, 2, 2);
  block(g, "#d3c3a3", 21, 11, 1, 2);
  return g.canvas;
}

function horse(flick: boolean) {
  const g = surface(30, 24);
  const coat = "#aa693f";
  oval(g, shadow, 15, 21, 13, 3);
  block(g, ink, 4, 10, 4, 3);
  block(g, ink, flick ? 1 : 3, 11, 4, flick ? 3 : 7);
  block(g, "#79513c", flick ? 1 : 3, 11, 3);
  if (flick) block(g, ink, 1, 14, 2, 2);
  for (const x of [8, 11, 17, 20]) {
    block(g, ink, x, 13, 2, x % 2 ? 7 : 8);
    block(g, "#825136", x, 14, 1, 5);
    block(g, ink, x, x % 2 ? 19 : 20, 3);
  }

  oval(g, ink, 14, 12, 9, 5);
  oval(g, "#844d35", 14, 12, 8, 4);
  oval(g, coat, 13, 11, 7, 3);
  block(g, "#d49357", 9, 9, 7);
  block(g, "#bf804c", 7, 10, 4);
  block(g, ink, 16, 7, 8, 7);
  block(g, ink, 18, 4, 7, 6);
  block(g, "#664536", 17, 7, 3, 6);
  block(g, coat, 20, 6, 4, 7);
  block(g, "#d49357", 21, 8, 2, 4);
  block(g, ink, 20, flick ? 2 : 1, 2, 5);
  block(g, ink, 23, 2, 2, 5);
  block(g, "#ce935f", 23, 3, 1, 2);
  block(g, ink, 22, 5, 5, 6);
  block(g, ink, 25, 7, 4, 5);
  block(g, coat, 22, 5, 4, 4);
  block(g, "#dca266", 24, 5, 1, 3);
  block(g, ink, 24, 6);
  block(g, "#eee2bd", 26, 7, 1, 2);
  block(g, "#a38770", 26, 9, 2, 2);
  block(g, ink, 27, 9);
  return g.canvas;
}

type Sky = Exclude<RegionLife["weather"], "Clear">;
const weatherSize = 128;
const sky = {
  Snow: { tint: "#d9e7de22", dx: 1, dy: 1 },
  Storm: { tint: "#334e6322", dx: -2, dy: 2 },
  Hurricane: { tint: "#3548592d", dx: -3, dy: 1 },
  Wildfire: { tint: "#79503c26", dx: 1, dy: -1 },
  Impact: { tint: "#4b41552b", dx: 1, dy: 2 },
};

function weatherTile(kind: Sky) {
  const g = surface(weatherSize, weatherSize);
  block(g, sky[kind].tint, 0, 0, weatherSize, weatherSize);
  // Suggest regional air, not an unrecorded fire front, funnel or crater.
  for (let i = 0; i < 28; i++) {
    const x = 9 + Math.floor(grain(31, i, 1) * 110);
    const y = 5 + Math.floor(grain(31, i, 2) * 116);
    if (kind === "Snow") {
      block(g, "#fbf6ddbf", x, y, i % 3 ? 1 : 2, i % 3 ? 1 : 2);
      if (i % 3 === 0) block(g, "#e7ede48a", x - 1, y + 1, 4);
    } else if (kind === "Storm") {
      for (let j = 0; j < 4; j++) block(g, j === 3 ? "#d6eeea91" : "#a6c7cb60", x - j, y + j);
    } else if (kind === "Hurricane") {
      for (let j = 0; j < 3; j++)
        block(g, j === 1 ? "#dce9dc85" : "#a3c0bb60", x - 3 * j, y + j, 3);
    } else if (kind === "Wildfire") {
      block(g, "#ef9e637e", x, y, i % 3 ? 1 : 2);
      if (i % 3 === 0) {
        block(g, "#fce0a6a4", x + 1, y - 1);
        block(g, "#443e442e", x - 5, y + 3, 8, 2);
      }
    } else {
      block(g, "#ded5c47e", x, y, i % 3 ? 1 : 2);
      if (i % 3 === 0) block(g, "#a999a64b", x - 1, y - 2, 4);
    }
  }
  return pixelTexture(g.canvas);
}

// Share textures between sites. A visit to the past can remove herds, undo
// a harvest or change the weather without leaving live sprites on the map.
export function countryside(scene: Container) {
  const layer = scene.addChild(new Container());
  const air = layer.addChild(new Container());
  const land = layer.addChild(new Container());
  const textures = {
    seed: pixelTexture(field("seed")),
    green: pixelTexture(field("green")),
    clover: pixelTexture(field("clover")),
    ripe: pixelTexture(field("ripe")),
    goat: pixelTexture(goat(false)),
    horse: pixelTexture(horse(false)),
    well: pixelTexture(well()),
  };
  const flicks = { goat: pixelTexture(goat(true)), horse: pixelTexture(horse(true)) };
  const marks: { sprite: Sprite; x: number; phase: number; still: Texture; flick?: Texture }[] = [];
  const skies = new Map<Sky, Texture>();
  const clouds: { sprite: TilingSprite; x: number; weather: Sky }[] = [];
  let count = 0;
  let weatherCount = 0;
  let lastBeat = -1;

  function mark(site: Cell, kind: keyof typeof textures, offset: number, scale: number) {
    const still = textures[kind];
    marks[count] ??= { sprite: land.addChild(new Sprite()), x: 0, phase: 0, still };
    const m = marks[count++];
    m.still = still;
    m.flick = kind === "goat" || kind === "horse" ? flicks[kind] : undefined;
    // Stagger the flicks so a pasture never moves in unison.
    m.phase = (site.x * 7 + site.y * 11) & 31;
    m.sprite.texture = still;
    m.sprite.anchor.set(0.5, 0.75);
    m.sprite.visible = true;
    m.sprite.scale.set(scale);
    m.x = (site.x + 0.5) * tile + offset;
    m.sprite.position.set(m.x, (site.y + 0.5) * tile + 9);
  }

  function conditions(grid: Ecology | undefined) {
    const previous = weatherCount;
    weatherCount = 0;
    if (grid) {
      const span = grid.regionSize * tile;
      grid.regions.forEach(({ weather }, i) => {
        if (weather === "Clear") return;
        let ink = skies.get(weather);
        if (!ink) {
          ink = weatherTile(weather);
          skies.set(weather, ink);
        }
        clouds[weatherCount] ??= {
          sprite: air.addChild(new TilingSprite({ texture: ink, width: span, height: span })),
          x: 0,
          weather,
        };
        const c = clouds[weatherCount++];
        c.weather = weather;
        c.sprite.texture = ink;
        c.sprite.visible = true;
        c.sprite.anchor.set(0.5, 0);
        c.sprite.width = span;
        c.sprite.height = span;
        c.x = ((i % grid.columns) - grid.columns / 2 + 0.5) * span;
        c.sprite.position.set(
          c.x,
          (Math.floor(i / grid.columns) - grid.regions.length / grid.columns / 2) * span,
        );
      });
    }
    for (let i = weatherCount; i < previous; i++) clouds[i].sprite.visible = false;
  }

  function update(world: World, selected: number, plan = false) {
    const previous = count;
    count = 0;
    for (const camp of world.camps ?? []) {
      if (camp.well && camp.uses === 0) {
        mark(camp.site, "well", 0, 1);
        continue;
      }
      for (const plot of camp.farmland ?? []) {
        const germinated = world.tick - plot.sownAt >= 4;
        mark(plot.site, world.tick >= plot.ripeAt ? "ripe" : germinated ? "green" : "seed", 0, 1);
      }
      if (camp.soil?.clover) mark(camp.site, "clover", -14, 0.9);
      else if (camp.field) {
        const { portions, tendedAt } = camp.field;
        mark(camp.site, portions ? "ripe" : tendedAt ? "green" : "seed", -14, 0.9);
      }
      if (camp.herd && !plan) mark(camp.site, "goat", 16, 0.74);
    }
    if (!plan)
      for (const a of world.wildlife ?? [])
        mark(a.site, a.horse ? "horse" : "goat", a.horse ? -13 : 13, 0.65);
    const rider = world.people[selected];
    if (!plan && rider.mount)
      mark(rider.voyage && rider.boat ? rider.boat.launch : rider.at, "horse", -15, 0.94);
    for (let i = count; i < previous; i++) marks[i].sprite.visible = false;
    conditions(world.ecology);
    lastBeat = -1;
  }

  function position(wide: boolean, near: (x: number) => number, beat = 0) {
    layer.visible = !wide;
    if (wide) return;
    const changed = beat !== lastBeat;
    const drift = beat % weatherSize;
    for (let i = 0; i < count; i++) {
      const m = marks[i];
      m.sprite.x = near(m.x);
      if (changed && m.flick) {
        const image = beat !== 0 && ((beat + m.phase) & 31) < 3 ? m.flick : m.still;
        if (m.sprite.texture !== image) m.sprite.texture = image;
      }
    }
    for (let i = 0; i < weatherCount; i++) {
      const c = clouds[i];
      c.sprite.x = near(c.x);
      if (changed) {
        const { dx, dy } = sky[c.weather];
        c.sprite.tilePosition.set(drift * dx, drift * dy);
      }
    }
    lastBeat = beat;
  }
  return { update, position };
}
