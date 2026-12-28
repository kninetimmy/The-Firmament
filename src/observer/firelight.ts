import { Container, Sprite, type Texture } from "pixi.js";
import { block, oval, surface, tile } from "./art";
import { fireStage, skyAt } from "./lighting";
import { type Frame, hearths, type World } from "./model";
import { pixelTexture } from "./pixel-texture";

function firelight(state: ReturnType<typeof fireStage>, frame = 0) {
  const g = surface(48, 48);
  const cold = state === "ash";
  const high = state === "flame";
  const pulse = [0, 1, 2, 1, -1, 0, 2, 3, 1, 0, -1, 1][frame];
  g.translate(24, 32);
  if (!cold) {
    const radius = high ? 21 + pulse : 12 + pulse;
    const pool = g.createRadialGradient(0, -2, 1, 0, -2, radius);
    pool.addColorStop(0, "#fff291b8");
    pool.addColorStop(0.45, "#ffae4170");
    pool.addColorStop(1, "#ff822600");
    g.fillStyle = pool;
    g.fillRect(-24, -28, 48, 44);
    oval(g, "#ffb7404d", 0, 0, high ? 13 : 8, high ? 6 : 4);
  }
  oval(g, "#302630", 0, 0, 7, 3);
  oval(g, cold ? "#908677" : "#b83422", 0, 0, 6, 2);
  for (const side of [-1, 1]) {
    for (let i = 0; i < 5; i++) {
      const x = side * (i + 1);
      block(g, "#45282a", x, i - 2, 3, 2);
      block(g, cold ? "#c6b6a0" : "#f58b34", x, i - 2, 2);
    }
  }
  if (cold) return pixelTexture(g.canvas);
  for (let i = -4; i <= 4; i += 2) {
    block(g, (frame + i) % 3 ? "#ff8230" : "#fff19b", i, (i + 4) % 3, 2);
  }
  if (high) {
    // Two separate curls rise through the smoke, shedding a spark at the tip.
    for (let i = 0; i < 2; i++) {
      const age = (frame + 6 * i) % 12;
      const x = Math.round(1.5 * Math.sin(age * 0.6)) + Math.floor(age / 2);
      block(g, age < 7 ? "#fff4daad" : "#e2e8dc68", x - 2, -13 - age, age < 6 ? 3 : 5, 2);
      if (age < 8) block(g, "#ffe183", 3 - x, -11 - age, 1, 2);
    }
    for (const [x, h, lean] of [
      [-4, 7 + pulse, -1],
      [4, 8 - pulse, 1],
      [0, 12 + pulse, frame % 6 < 3 ? 1 : -1],
    ]) {
      for (let i = 0; i < h; i++) {
        const radius = Math.floor(3.6 * (1 - i / h));
        const mid = x + Math.round(lean * (i / h) ** 2 * 2);
        block(g, "#b03d1c", mid - radius, -i, 2 * radius + 1);
        if (radius) block(g, "#ff8b17", mid - radius + 1, -i, 2 * radius - 1);
      }
    }
    for (let j = 0; j < 7; j++) {
      const w = 5 - Math.round(0.8 * j);
      block(g, "#ffdb37", -w, -j, 2 * w + 1);
      if (w > 1) block(g, "#fffab4", 1 - w, -j, w + 1);
    }
  }
  return pixelTexture(g.canvas);
}

function sky(top: string, bottom: string) {
  const g = surface(1, 96);
  const tint = g.createLinearGradient(0, 0, 0, 96);
  tint.addColorStop(0, top);
  tint.addColorStop(1, bottom);
  g.fillStyle = tint;
  g.fillRect(0, 0, 1, 96);
  return new Sprite(pixelTexture(g.canvas));
}

export function openFirelight(scene: Container, stage: Container) {
  const dusk = scene.addChild(sky("#ffb6423d", "#e876441c"));
  const night = scene.addChild(sky("#625eb020", "#13244940"));
  const layer = stage.addChild(new Container());
  const lights: { body: Sprite; x: number; offset: number; frames: Texture[] }[] = [];
  const frames = {
    flame: Array.from({ length: 12 }, (_, i) => firelight("flame", i)),
    embers: Array.from({ length: 12 }, (_, i) => firelight("embers", i)),
    ash: [firelight("ash")],
  };
  let count = 0;
  function update(world: World) {
    const fires = hearths(world);
    fires.forEach((fire, i) => {
      const site = fire.campSite ?? world.people[fire.plotId].home;
      lights[i] ??= {
        body: layer.addChild(new Sprite()),
        x: 0,
        offset: 0,
        frames: frames.ash,
      };
      const light = lights[i];
      light.body.anchor.set(0.5, 2 / 3);
      light.x = (site.x + 0.5) * tile + 14;
      light.body.y = (site.y + 0.5) * tile + 6;
      light.offset = Math.abs(site.x * 7 + site.y * 5);
      light.frames = frames[fireStage(fire.outAt - world.tick)];
    });
    for (let i = fires.length; i < count; i++) lights[i].body.visible = false;
    count = fires.length;
  }

  function draw(
    frame: Frame,
    screen: { width: number; height: number },
    near: (x: number) => number,
    hidden: boolean,
    beat: number,
    reduced: boolean,
    progress: number,
  ) {
    layer.visible = !hidden;
    dusk.visible = night.visible = !hidden;
    if (hidden) {
      scene.tint = 0xffffff;
      return;
    }
    // Keep the flames above the dusk tint and anchored to the same plot.
    layer.position.copyFrom(scene.position);
    layer.scale.copyFrom(scene.scale);
    const s = scene.scale.x;
    const left = -scene.x / s;
    const top = -scene.y / s;
    const width = screen.width / s;
    const height = screen.height / s;
    const light = skyAt(frame.world.tick - 1 + progress, frame, reduced);
    const red = Math.round(255 - 106 * light.night);
    const green = Math.round(255 - 81 * light.night);
    scene.tint = (red << 16) | (green << 8) | 255;
    dusk.alpha = light.dusk;
    night.alpha = light.night;
    for (const wash of [dusk, night]) {
      wash.position.set(left, top);
      wash.setSize(width, height);
    }
    for (let i = 0; i < count; i++) {
      const { body, x, offset, frames } = lights[i];
      body.x = near(x);
      body.visible =
        body.x >= left - 24 &&
        body.x <= left + width + 24 &&
        body.y >= top - 16 &&
        body.y <= top + height + 32;
      if (body.visible) body.texture = frames[(beat + offset) % frames.length];
    }
  }
  return { update, draw, ember: frames.embers[0] };
}
