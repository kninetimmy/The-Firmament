import { Container, Sprite, type Texture, TilingSprite } from "pixi.js";
import { block, surface, tile } from "./art";
import { wash } from "./grove";
import { illustration } from "./illustration";
import { alive, type Camp, type Cell, type Ecology, type RegionLife, type World } from "./model";
import { pixelTexture } from "./pixel-texture";
import { plotKey, rowDepth, yardSlot } from "./plot-art";
import { grain } from "./vegetation";

const ink = "#3e3131";
const shadow = "#46314c45";

function field(stage: "seed" | "green" | "ripe" | "clover") {
  const g = illustration(26, 19);
  const clover = stage === "clover";
  wash(g, shadow, 14, 14, 11, 4);
  block(g, clover ? "#475538" : "#674337", 2, 4, 22, 13);
  block(g, clover ? "#a3b669" : "#deb383", 3, 5, 20, 11);
  for (let row = 0; row < 3; row++) {
    const y = 7 + row * 4;
    block(g, clover ? "#66824c" : "#976b46", 3, y, 20, 0.85);
    block(g, clover ? "#c9d67c" : "#ffddb4", 3, y + 1, 20, 0.5);
    for (let x = 5 + (row % 2); x <= 21; x += 4) {
      if (stage === "seed") {
        wash(g, "#ffe6af", x, y, 0.85, 0.48);
      } else if (stage === "ripe") {
        block(g, "#8f5324", x, y - 4, 0.7, 4);
        wash(g, "#a56626", x, y - 3, 1.5, 2.6);
        wash(g, "#ffcf49", x - 0.2, y - 3.5, 1.2, 2);
        wash(g, "#fff2af", x - 0.5, y - 4.5, 0.7, 0.4);
      } else {
        wash(g, "#37583c", x, y - 1, 1.75, 1.2);
        wash(g, "#78a343", x - 0.8, y - 1.8, 1, 1.2);
        wash(g, "#bbd765", x + 0.6, y - 1.9, 1.1, 0.83);
        if (clover && (x + row) % 3) {
          wash(g, "#9a4670", x, y - 2.8, 1.15, 1);
          wash(g, "#faaeca", x - 0.25, y - 3.3, 0.8, 0.65);
        }
      }
    }
  }
  return g.canvas;
}

function animal(horse: boolean, flick: boolean) {
  const g = horse ? illustration(30, 24) : illustration(25, 21);
  const x = horse ? 14 : 12;
  const y = horse ? 12 : 10;
  const r = horse ? 8.6 : 7.5;
  const coat = horse ? "#b46636" : "#ffefcf";
  const shade = horse ? "#82432d" : "#cfb79b";
  const leg = horse ? 9 : 7;
  wash(g, shadow, x, y + leg, r + 2, 2.3);
  g.lineWidth = horse ? 2.3 : 1.35;
  g.strokeStyle = ink;
  g.beginPath();
  g.moveTo(x - r + 1, y);
  g.quadraticCurveTo(x - r - 3, y - 1, 2, horse ? (flick ? 13 : 18) : flick ? 6 : 4);
  g.stroke();
  for (const dx of [-5.5, -3, 3, 5]) {
    const foot = y + leg - (Math.abs(dx) === 3 ? 1 : 0);
    block(g, ink, x + dx, y, 1.5, foot - y);
    block(g, shade, x + dx, y + 1, 0.9, foot - y - 2);
    block(g, ink, x + dx, foot, 2, 0.8);
  }
  wash(g, ink, x, y, r + 0.7, 5);
  wash(g, shade, x, y, r, 4.4);
  wash(g, coat, x - 0.3, y - 1, r - 0.45, 3.4);
  wash(g, horse ? "#e1a563" : "#fffef1", x - 2, y - 2.8, 3.4, 0.65);
  const head = horse ? 24 : 19;
  if (horse) {
    g.beginPath();
    g.moveTo(16, 10);
    g.lineTo(19, 4);
    g.lineTo(24, 3);
    g.lineTo(22.5, 13);
    g.strokeStyle = ink;
    g.fillStyle = coat;
    g.fill();
    g.stroke();
    wash(g, coat, 20, 10, 2.8, 4);
    wash(g, ink, 22, flick ? 4 : 3, 0.9, 2.6);
  } else {
    for (const h of [16, 20]) {
      g.beginPath();
      g.moveTo(h + 1, 6);
      g.quadraticCurveTo(h + 1, 2, h - 2, 2);
      g.stroke();
    }
    wash(g, ink, 21, 12.5, 0.85, 1.7);
    wash(g, shade, 15.5, flick ? 5.4 : 6.7, 2.5, 0.8);
  }
  wash(g, ink, head, 7.5, 3.1, 3.9);
  wash(g, coat, head, 7.5, 2.55, 3.3);
  wash(g, ink, head + 2, 10, 2.75, 1.95);
  wash(g, shade, head + 2, 9.8, 2.1, 1.4);
  wash(g, ink, head + 0.75, 6.8, 0.8, 0.8);
  wash(g, ink, head + 3, 9.6, 0.35, 0.4);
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
    goat: pixelTexture(animal(false, false)),
    horse: pixelTexture(animal(true, false)),
  };
  const flicks = {
    goat: pixelTexture(animal(false, true)),
    horse: pixelTexture(animal(true, true)),
  };
  const marks: { sprite: Sprite; x: number; phase: number; still: Texture; flick?: Texture }[] = [];
  const skies = new Map<Sky, Texture>();
  const clouds: { sprite: TilingSprite; x: number; weather: Sky }[] = [];
  let count = 0;
  let weatherCount = 0;
  let lastBeat = -1;
  let visitors = new Map<string, number>();

  function mark(
    site: Cell,
    kind: keyof typeof textures,
    offset: number,
    scale: number,
    y?: number,
  ) {
    const still = textures[kind];
    marks[count] ??= { sprite: land.addChild(new Sprite()), x: 0, phase: 0, still };
    const m = marks[count++];
    m.still = still;
    m.flick = kind === "goat" || kind === "horse" ? flicks[kind] : undefined;
    // Stagger the flicks so a pasture never moves in unison.
    m.phase = (site.x * 7 + site.y * 11) & 31;
    m.sprite.texture = still;
    m.sprite.anchor.set(0.5, y === undefined ? 0.75 : 0.5);
    m.sprite.visible = true;
    m.sprite.scale.set(scale);
    m.x = (site.x + 0.5) * tile + offset;
    m.sprite.position.set(m.x, (site.y + 0.5) * tile + (y ?? 9));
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
    const animals: { site: Cell; kind: "horse" | "goat"; index: number }[] = [];
    visitors = new Map();
    const wells = new Map<string, Camp>();
    function visit(site: Cell, kind: "horse" | "goat") {
      const id = plotKey(site);
      const index = visitors.get(id) ?? 0;
      animals.push({ site, kind, index });
      visitors.set(id, index + 1);
    }
    if (!plan) {
      for (const a of world.wildlife ?? []) visit(a.site, a.horse ? "horse" : "goat");
      const rider = world.people[selected];
      if (rider.mount && alive(rider))
        visit(rider.voyage && rider.boat ? rider.boat.launch : rider.at, "horse");
    }
    for (const camp of world.camps ?? []) {
      const guests = visitors.size && camp.well ? visitors.get(plotKey(camp.site)) : undefined;
      if (guests) wells.set(plotKey(camp.site), camp);
      if (camp.well && camp.uses === 0) continue;
      for (const plot of camp.farmland ?? []) {
        const germinated = world.tick - plot.sownAt >= 4;
        const kind = world.tick >= plot.ripeAt ? "ripe" : germinated ? "green" : "seed";
        if (plan) mark(plot.site, kind, 0, 1);
        else mark(plot.site, kind, 0, 0.9, 1);
      }
      if (camp.soil?.clover || camp.field) {
        const kind = camp.soil?.clover
          ? "clover"
          : camp.field?.portions
            ? "ripe"
            : camp.field?.tendedAt
              ? "green"
              : "seed";
        if (plan) mark(camp.site, kind, -14, 0.9);
        else {
          const slot = yardSlot(camp, "field", textures[kind], guests);
          mark(camp.site, kind, slot.x, slot.scale, slot.y);
        }
      }
      if (camp.herd && !plan) {
        const slot = yardSlot(camp, "goat", textures.goat, guests);
        mark(camp.site, "goat", slot.x, slot.scale, slot.y);
      }
    }
    for (const { site, kind, index } of animals) {
      const key = plotKey(site);
      const camp = wells.get(key);
      if (camp) {
        const slot = yardSlot(camp, index, textures[kind], visitors.get(key));
        mark(site, kind, slot.x, slot.scale, slot.y);
      } else {
        const x = kind === "horse" ? -8.5 : 8.5;
        mark(site, kind, x, rowDepth / textures[kind].height, (tile - rowDepth) / 2);
      }
    }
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
  return {
    update,
    position,
    get visitors() {
      return visitors;
    },
  };
}
