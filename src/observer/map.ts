import { Application, Container, Graphics, Sprite, Texture } from "pixi.js";
import { figure, food, landscape, margin, tile } from "./art";
import { type Cell, element, type Frame } from "./model";

function sprite(canvas: HTMLCanvasElement) {
  const texture = Texture.from(canvas);
  texture.source.scaleMode = "nearest";
  return new Sprite(texture);
}

const center = (coord: number) => (coord + 0.5) * tile;
const clamp = (n: number, low: number, high: number) => Math.max(low, Math.min(n, high));

export async function openMap(initial: Frame, select: (id: number) => void) {
  const root = element("map");
  const labels = element("markers");
  const app = new Application();
  await app.init({ resizeTo: root, background: "#244c3d", preference: "webgl" });
  root.append(app.canvas);
  new ResizeObserver(() => app.resize()).observe(root);
  const scene = app.stage.addChild(new Container());
  const land = scene.addChild(sprite(landscape(initial.world)));
  land.position.set(-margin, -margin);
  const width = land.width - 2 * margin;
  const height = land.height - 2 * margin;
  let frame = initial;
  let selected = 0;
  let following = false;
  let focus = { x: width / 2, y: height / 2 };
  let zoom = 1;
  let movedAt = 0;
  const scale = () =>
    zoom * Math.min(app.screen.width / (width - tile * 3), app.screen.height / (height - tile * 2));
  const ring = scene
    .addChild(new Graphics())
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0x794c26, width: 3 })
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0xffeb87, width: 2 });

  const patches = initial.world.patches.map((patch) => {
    const shapes = [false, true].map((full) => {
      const bush = scene.addChild(sprite(food(patch.id, full)));
      bush.anchor.set(0.5, 0.8);
      bush.position.set(center(patch.site.x), center(patch.site.y));
      return bush;
    });
    const label = document.createElement("span");
    label.className = "patch";
    labels.append(label);
    return { shapes, label };
  });
  const walkers = initial.world.people.map((p) => {
    const poses = [false, true].map((step) => {
      const pose = scene.addChild(sprite(figure(p.id, step)));
      pose.anchor.set(0.5, 0.75);
      pose.scale.set(1.25);
      return pose;
    });
    const tag = document.createElement("button");
    tag.type = "button";
    tag.className = "tag";
    tag.append(document.createElement("span"));
    tag.children[0].textContent = p.name;
    tag.onclick = () => select(p.id);
    labels.append(tag);
    return { poses, tag, from: p.at };
  });

  function update(next: Frame, id: number) {
    selected = id;
    if (next.world.tick !== frame.world.tick) {
      movedAt = performance.now();
      for (const p of next.world.people) {
        const previous = frame.world.people[p.id].at;
        walkers[p.id].from = next.world.tick === frame.world.tick + 1 ? previous : p.at;
      }
    }
    frame = next;
    if (frame.paused) movedAt = -Infinity;
    for (const patch of frame.world.patches) {
      const { shapes, label } = patches[patch.id];
      shapes[0].visible = patch.portions === 0;
      shapes[1].visible = patch.portions > 0;
      label.textContent = `${patch.name} · ${patch.portions || "empty"}`;
    }
    walkers.forEach(({ tag }, i) => {
      tag.setAttribute("aria-pressed", String(i === selected));
    });
  }

  function follow(value: boolean) {
    following = value;
    const button = element("follow");
    button.setAttribute("aria-pressed", String(value));
    button.children[1].textContent = value ? "Following" : "Follow";
    if (value) zoom = Math.max(1.5, zoom);
  }

  function magnify(factor: number, x = app.screen.width / 2, y = app.screen.height / 2) {
    const before = scale();
    zoom = clamp(zoom * factor, 0.8, 3.5);
    if (!following) {
      focus.x += (x - app.screen.width / 2) * (1 / before - 1 / scale());
      focus.y += (y - app.screen.height / 2) * (1 / before - 1 / scale());
    }
  }

  function pan(x: number, y: number) {
    follow(false);
    focus.x += x / scale();
    focus.y += y / scale();
  }

  element("follow").onclick = () => follow(!following);
  element("plus").onclick = () => magnify(1.25);
  element("minus").onclick = () => magnify(0.8);
  element("fit").onclick = () => {
    follow(false);
    focus = { x: width / 2, y: height / 2 };
    zoom = 1;
  };
  root.onpointerdown = (e) => root.setPointerCapture(e.pointerId);
  root.onpointermove = (e) => {
    if (root.hasPointerCapture(e.pointerId)) pan(-e.movementX, -e.movementY);
  };
  element("view").onwheel = (e) => {
    e.preventDefault();
    const box = root.getBoundingClientRect();
    magnify(e.deltaY < 0 ? 1.15 : 1 / 1.15, e.clientX - box.left, e.clientY - box.top);
  };
  window.addEventListener("keydown", (e) => {
    if (e.altKey || e.ctrlKey || e.metaKey) return;
    switch (e.key) {
      case "+":
      case "=":
        magnify(1.25);
        break;
      case "-":
        magnify(0.8);
        break;
      case "Home":
        element("fit").click();
        break;
      case "ArrowLeft":
        pan(-60, 0);
        break;
      case "ArrowRight":
        pan(60, 0);
        break;
      case "ArrowUp":
        pan(0, -60);
        break;
      case "ArrowDown":
        pan(0, 60);
        break;
      default:
        return;
    }
    e.preventDefault();
  });

  function position(id: number, progress: number): Cell {
    const { from } = walkers[id];
    const { at } = frame.world.people[id];
    return {
      x: center(from.x + progress * (at.x - from.x)),
      y: center(from.y + progress * (at.y - from.y)),
    };
  }

  app.ticker.maxFPS = 30;
  app.ticker.add(() => {
    const now = performance.now();
    const progress = Math.min(1, (now - movedAt) / (frame.tickMs * 0.7));
    const s = scale();
    const target = position(selected, progress);
    if (following) focus = target;
    const offset = (size: number, extent: number, coordinate: number) => {
      const range = Math.max(0, (extent / 2 + margin) * s - size / 2);
      return Math.round(
        (size - extent * s) / 2 + clamp((extent / 2 - coordinate) * s, -range, range),
      );
    };
    scene.scale.set(s);
    scene.position.set(
      offset(app.screen.width, width, focus.x),
      offset(app.screen.height, height, focus.y),
    );
    const place = (label: HTMLElement, x: number, y: number, centered = true) => {
      label.style.transform = `translate(${Math.round(scene.x + x * s)}px, ${Math.round(scene.y + y * s)}px)${centered ? " translateX(-50%)" : ""}`;
    };
    for (const patch of frame.world.patches) {
      const { label } = patches[patch.id];
      const x = center(patch.site.x);
      const y = center(patch.site.y);
      const occupied = frame.world.people.some((p) => {
        const at = position(p.id, progress);
        return Math.abs(at.x - x) < tile && at.y < y && at.y > y - 4 * tile;
      });
      if (occupied) place(label, x + tile + 4, y - 32, false);
      else place(label, x, y - 48);
    }
    for (const p of frame.world.people) {
      const { poses, tag, from } = walkers[p.id];
      const { x, y } = position(p.id, progress);
      const moving = from.x !== p.at.x || from.y !== p.at.y;
      const step = moving && progress < 1 && Math.floor(now / 190) % 2 === 0;
      for (const [index, pose] of poses.entries()) {
        pose.visible = index === Number(step);
        pose.position.set(x, y - Number(step));
      }
      if (selected === p.id) ring.position.set(x, y + 5);
      tag.style.setProperty("--body", `${32 * s}px`);
      place(tag, x, y - 21);
    }
  });
  return update;
}
