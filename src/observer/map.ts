import { Application, Container, Graphics, Sprite, Texture } from "pixi.js";
import { figure, food, landscape, margin, tile } from "./art";
import { extent, openFrontier } from "./frontier";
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
  labels.classList.toggle("crowded", initial.world.people.length > 4);
  const app = new Application();
  await app.init({ resizeTo: root, background: "#244c3d", preference: "webgl" });
  root.append(app.canvas);
  new ResizeObserver(() => app.resize()).observe(root);
  const scene = app.stage.addChild(new Container());
  const frontier = initial.world.rules === "frontier-1" ? openFrontier(scene) : null;
  const land = scene.addChild(sprite(landscape(initial.world)));
  const width = land.width - 2 * margin;
  const height = land.height - 2 * margin;
  land.position.set(-margin, -margin);
  let frame = initial;
  let selected = 0;
  let following = false;
  let focus = { x: width / 2, y: height / 2 };
  const fit = frontier ? 0.75 : 1;
  let zoom = fit;
  let movedAt = 0;
  const scale = () =>
    zoom * Math.min(app.screen.width / (width - tile * 3), app.screen.height / (height - tile * 2));
  const ring = scene
    .addChild(new Graphics())
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0x794c26, width: 3 })
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0xffeb87, width: 2 });

  const groves = scene.addChild(new Container());
  function addPatch(patch: Frame["world"]["patches"][number]) {
    const shapes = [false, true].map((full) => {
      const bush = groves.addChild(sprite(food(patch.id, full)));
      bush.anchor.set(0.5, 0.8);
      bush.position.set(center(patch.site.x), center(patch.site.y));
      return bush;
    });
    const label = document.createElement("span");
    label.className = "patch";
    labels.append(label);
    return { shapes, label };
  }
  const patches = initial.world.patches.map(addPatch);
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
    tag.onclick = (event) => {
      if (event.detail === 0 || p.id !== selected) return select(p.id);
      const here = occupants(selected);
      select((here.find((q) => q.id > selected) ?? here[0]).id);
    };
    labels.append(tag);
    return { poses, tag, from: p.at };
  });

  function occupants(id: number) {
    const { at } = frame.world.people[id];
    return frame.world.people.filter((p) => p.at.x === at.x && p.at.y === at.y);
  }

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
      if (!patches[patch.id]) patches[patch.id] = addPatch(patch);
      const { shapes, label } = patches[patch.id];
      shapes[0].visible = patch.portions === 0;
      shapes[1].visible = patch.portions > 0;
      label.textContent = `${patch.name} · ${patch.portions || "empty"}`;
    }
    walkers.forEach(({ tag, poses }, i) => {
      const others = occupants(i).length - 1;
      tag.children[0].textContent = frame.world.people[i].name + (others ? ` +${others}` : "");
      tag.setAttribute("aria-pressed", String(i === selected));
      for (const pose of poses) pose.zIndex = i === selected ? 1 : 0;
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
    zoom = clamp(zoom * factor, frontier ? 0.1 : 0.8, 3.5);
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
  element("region").hidden = !frontier;
  element("region").onclick = () => {
    follow(false);
    zoom = 0.14;
  };
  element("fit").onclick = () => {
    follow(false);
    focus = { x: width / 2, y: height / 2 };
    zoom = fit;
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
      case "r":
        if (frontier) element("region").click();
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
    const positions = frame.world.people.map((p) => position(p.id, progress));
    if (following) focus = positions[selected];
    if (frontier) {
      const maxX = extent - app.screen.width / (2 * s);
      const maxY = extent - app.screen.height / (2 * s);
      focus.x = clamp(focus.x, -maxX, maxX);
      focus.y = clamp(focus.y, -maxY, maxY);
    }
    const offset = (size: number, extent: number, coordinate: number) => {
      if (frontier) return Math.round(size / 2 - coordinate * s);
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
    frontier?.(app.screen.width, app.screen.height, s);
    const wide = frontier != null && zoom < 0.55;
    labels.classList.toggle("wide", wide);
    ring.scale.set(wide ? Math.max(1, 0.65 / s) : 1);
    const place = (label: HTMLElement, x: number, y: number) => {
      label.style.transform = `translate(${Math.round(scene.x + x * s)}px, ${Math.round(scene.y + y * s)}px) translateX(-50%)`;
    };
    for (const patch of frame.world.patches) {
      if (wide) break;
      const { label } = patches[patch.id];
      const site = center(patch.site.x);
      const y = center(patch.site.y);
      const half = label.offsetWidth / (2 * s);
      const left = -scene.x / s;
      const right = left + app.screen.width / s;
      const x =
        frontier && site >= left && site <= right
          ? clamp(site, left + half + 4, right - half - 4)
          : site;
      const height = label.offsetHeight / s;
      const clear = (cx: number, top: number) =>
        positions.every(
          (p) => Math.abs(p.x - cx) > half + 10 || p.y + 6 < top || p.y - 21 > top + height,
        );
      if (clear(x, y - 48)) place(label, x, y - 48);
      else if (clear(x, y + 10)) place(label, x, y + 10);
      else if (clear(x + tile + half, y - 32)) place(label, x + tile + half, y - 32);
      else place(label, x - tile - half, y - 32);
    }
    for (const p of frame.world.people) {
      const { poses, tag, from } = walkers[p.id];
      const { x, y } = positions[p.id];
      const moving = from.x !== p.at.x || from.y !== p.at.y;
      const step = moving && progress < 1 && Math.floor(now / 190) % 2 === 0;
      for (const [index, pose] of poses.entries()) {
        if (frontier) pose.scale.set(wide ? Math.max(1.25, 0.55 / s) : 1.25);
        pose.visible = index === Number(step);
        pose.position.set(x, y - Number(step));
      }
      if (selected === p.id) ring.position.set(x, y + 5);
      tag.style.setProperty("--body", `${32 * s}px`);
      place(tag, x, y - 21);
    }
  });
  return { update, stop: () => app.stop() };
}
