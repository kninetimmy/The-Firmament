import { Container, Sprite, Texture, TilingSprite } from "pixi.js";
import { block, oval, surface, tile } from "./art";
import type { Cell, Ecology, RegionLife, World } from "./model";

function well() {
  const g = surface(22, 20);
  oval(g, "#29493470", 11, 15, 10, 4);
  oval(g, "#453c32", 11, 12, 9, 5);
  oval(g, "#a39376", 11, 11, 8, 5);
  oval(g, "#eddbb0", 11, 9, 9, 5);
  oval(g, "#244457", 11, 9, 6, 3);
  oval(g, "#53b9c4", 11, 10, 5, 2);
  block(g, "#e1fff0", 9, 10, 3);
  for (const x of [3, 17]) block(g, "#67482e", x, 2, 2, 8);
  block(g, "#915a34", 2, 1, 18, 2);
  block(g, "#67482e", 12, 3, 1, 6);
  return g.canvas;
}

function field(stage: "seed" | "green" | "ripe" | "clover") {
  const g = surface(24, 16);
  block(g, "#523b31", 1, 4, 22, 11);
  block(g, "#b17e49", 2, 4, 20, 10);
  for (const y of [7, 12]) {
    block(g, "#764a36", 3, y, 18, 2);
    for (const x of [4, 9, 14, 19]) {
      if (stage === "seed") block(g, "#edc38a", x, y, 1, 1);
      else if (stage === "clover") {
        block(g, "#38643f", x - 1, y - 3, 5, 4);
        block(g, "#91c864", x, y - 4, 2, 3);
        block(g, "#ffd3e2", x + 1, y - 5, 2, 2);
      } else {
        block(g, "#324f34", x, y - 4, 1, 5);
        block(g, "#527839", x - 2, y - 2, 4, 2);
        block(g, stage === "ripe" ? "#ffdb73" : "#aecc59", x, y - 5, 2, 3);
      }
    }
  }
  return g.canvas;
}

function animal(horse: boolean) {
  const g = surface(27, 22);
  const coat = horse ? "#a46034" : "#ede3bf";
  const dark = "#443730";
  oval(g, "#29493470", 13, 18, 11, 3);
  for (const x of [6, 9, 15, 18]) block(g, dark, x, 13, 2, x % 2 ? 6 : 5);
  oval(g, dark, 12, 12, 9, 4);
  oval(g, coat, 12, 11, 8, 4);
  if (horse) {
    block(g, dark, 2, 10, 3, 8);
    block(g, dark, 15, 4, 4, 9);
    block(g, coat, 17, 5, 4, 7);
    block(g, "#d28a4c", 7, 8, 8, 2);
  } else {
    block(g, coat, 3, 7, 2, 3);
    block(g, dark, 22, 10, 2, 4);
    block(g, "#8a7556", 7, 8, 3, 4);
  }
  block(g, dark, 18, 2, 2, 5);
  block(g, dark, 21, 1, 2, 5);
  block(g, coat, 18, 5, 6, 6);
  block(g, dark, 21, 6);
  block(g, dark, 22, 9, 4, 3);
  return g.canvas;
}

type Sky = Exclude<RegionLife["weather"], "Clear">;
const sky = {
  Snow: "#d9eeff42",
  Storm: "#20365c38",
  Hurricane: "#24305560",
  Wildfire: "#b84c1a4d",
  Impact: "#4b283b60",
};

function texture(canvas: HTMLCanvasElement) {
  const t = Texture.from(canvas);
  t.source.scaleMode = "nearest";
  return t;
}

function weatherTile(kind: Sky) {
  const g = surface(96, 96);
  block(g, sky[kind], 0, 0, 96, 96);
  for (let i = 1; i < 22; i++) {
    const x = (i * 37) % 96;
    const y = (i * i * 11 + 7 * i) % 96;
    if (kind === "Snow") block(g, "#fffdf1c2", x, y, 2, 2);
    else if (kind === "Wildfire" || kind === "Impact") block(g, "#f6b950bb", x, y, 2, 1);
    else {
      for (let k = 0; k < 4; k++)
        block(g, "#ccefff77", x - (kind === "Storm" ? k : 2 * k), y + k, 2);
    }
  }
  return texture(g.canvas);
}

// Share textures between sites. A visit to the past can remove herds, undo
// a harvest or change the weather without leaving live sprites on the map.
export function countryside(scene: Container) {
  const layer = scene.addChild(new Container());
  const textures = {
    seed: texture(field("seed")),
    green: texture(field("green")),
    clover: texture(field("clover")),
    ripe: texture(field("ripe")),
    goat: texture(animal(false)),
    horse: texture(animal(true)),
    well: texture(well()),
  };
  const marks: { sprite: Sprite; x: number }[] = [];
  const skies = new Map<Sky, Texture>();
  const clouds: { sprite: TilingSprite; x: number }[] = [];
  let count = 0;

  function mark(site: Cell, kind: keyof typeof textures, offset: number, scale: number) {
    marks[count] ??= { sprite: layer.addChild(new Sprite()), x: 0 };
    const m = marks[count++];
    m.sprite.texture = textures[kind];
    m.sprite.anchor.set(0.5, 0.75);
    m.sprite.visible = true;
    m.sprite.scale.set(scale);
    m.x = (site.x + 0.5) * tile + offset;
    m.sprite.position.set(m.x, (site.y + 0.5) * tile + 9);
  }

  function conditions(grid: Ecology) {
    const span = grid.regionSize * tile;
    let n = 0;
    grid.regions.forEach(({ weather }, i) => {
      if (weather === "Clear") return;
      let ink = skies.get(weather);
      if (!ink) {
        ink = weatherTile(weather);
        skies.set(weather, ink);
      }
      clouds[n] ??= {
        sprite: layer.addChild(new TilingSprite({ texture: ink, width: span, height: span })),
        x: 0,
      };
      const c = clouds[n++];
      c.sprite.texture = ink;
      c.sprite.visible = true;
      c.sprite.anchor.set(0.5, 0);
      c.x = ((i % grid.columns) - grid.columns / 2 + 0.5) * span;
      c.sprite.position.set(
        c.x,
        (Math.floor(i / grid.columns) - grid.regions.length / grid.columns / 2) * span,
      );
    });
    for (let i = n; i < clouds.length; i++) clouds[i].sprite.visible = false;
  }

  function update(world: World, selected: number, plan = false) {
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
    for (let i = count; i < marks.length; i++) marks[i].sprite.visible = false;
    if (world.ecology) conditions(world.ecology);
  }

  function position(wide: boolean, near: (x: number) => number) {
    layer.visible = !wide;
    if (wide) return;
    for (const m of marks) if (m.sprite.visible) m.sprite.x = near(m.x);
    for (const c of clouds) if (c.sprite.visible) c.sprite.x = near(c.x);
  }
  return { update, position };
}
