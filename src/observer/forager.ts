import { Rectangle, Sprite, Texture } from "pixi.js";
import { bundle, figure, type View } from "./figure";
import { illustration } from "./illustration";
import type { Cell } from "./model";
import { box, dusk, ellipse, fade, openPen, type Point } from "./pen";
import { pixelTexture } from "./pixel-texture";
import { outfitCount, outfits } from "./wardrobe";

// Three views share one sheet. The west profile mirrors the east one.
const size = 32;
const views: View[] = ["south", "side", "north"];
const blinkColumn = 9;
// Figures are drawn 38 units tall. Their soles rest 29 pixels down the frame.
const height = 0.7;

const outfitOf = (id: number) => outfits[id % outfitCount];

function stand(g: CanvasRenderingContext2D, x: number, y: number, scale: number, draw: () => void) {
  g.save();
  g.translate(x, y);
  g.scale(scale, scale);
  draw();
  g.restore();
}

// Head and shoulders for the field journal.
export function portrait(id: number, infant = false) {
  const g = illustration(20, 20, 8);
  const p = openPen(g, id % outfitCount, 0.6);
  if (infant) stand(g, 10, 19.4, 0.74, () => bundle(p, outfitOf(id)));
  else stand(g, 10, 35.6, 0.91, () => figure(p, outfitOf(id), "south", { step: -1, blink: false }));
  return g.canvas;
}

// Somebody is home: the upper door is open and they lean on the lower one.
// The taller frame puts the threshold on the doorstep at each seated scale.
function doorway(id: number, infant: boolean) {
  const g = illustration(20, 28, 6);
  const p = openPen(g, id % outfitCount, 0.6);
  const arch = (inset: number): Point[] => [
    [4.6 + inset, 28],
    [4.6 + inset, 15.4],
    [7.4 + inset / 2, 12.2 + inset],
    [12.6 - inset / 2, 12.2 + inset],
    [15.4 - inset, 15.4],
    [15.4 - inset, 28],
  ];
  p.shape(arch(0), "#a87650", 0.5);
  p.wash(arch(0.9), "#4a3044");
  if (infant) stand(g, 10, 24.6, 0.62, () => bundle(p, outfitOf(id)));
  else stand(g, 10, 33.8, 0.62, () => figure(p, outfitOf(id), "south", { step: -1, blink: false }));
  p.shape(box(5.4, 22.6, 9.2, 5.4), "#c98c55", 0.5);
  for (const x of [7.7, 10, 12.3]) p.tick([x, 23.2], [x, 27.6], 0.36, fade("#4a2a2c", 0.6));
  p.shape(box(4.4, 21.8, 11.2, 1.3), "#f0c78c", 0.45);
  return g.canvas;
}

function drawWalker(style: number) {
  const sheet = illustration(size * (blinkColumn + 1), size * views.length);
  const outfit = outfits[style];
  const columns = views.map((view) => blinkColumn + Number(view !== "north"));
  for (const [row, view] of views.entries()) {
    for (let col = 0; col < columns[row]; col++) {
      const blink = col === blinkColumn;
      stand(sheet, size * col + size / 2, size * row + 29, height, () => {
        // The same seed for every frame keeps contours from boiling underfoot.
        const p = openPen(sheet, style, 0.6);
        p.wash(ellipse(3.6, 0.2, 9.6, 2.7), fade(dusk, 0.34));
        figure(p, outfit, view, { step: blink ? -1 : col - 1, blink });
      });
    }
  }
  const source = pixelTexture(sheet.canvas).source;
  const poses = columns.map((length, row) =>
    Array.from(
      { length },
      (_, col) => new Texture({ source, frame: new Rectangle(col * size, row * size, size, size) }),
    ),
  );
  return {
    poses,
    seated: new Map<boolean, Texture>(),
    bundle: undefined as Texture | undefined,
  };
}

// Only the pictures repeat; each person keeps their own sprite, direction
// and stride.
const drawn: ReturnType<typeof drawWalker>[] = [];

export function walker(id: number) {
  const style = id % outfitCount;
  drawn[style] ??= drawWalker(style);
  const outfit = drawn[style];
  const { poses, seated } = outfit;
  const body = new Sprite(poses[0][0]);
  body.anchor.set(0.5, 0.75);
  let row = 0;
  let flip = 1;
  function face(from: Cell, to: Cell) {
    if (from.x === to.x && from.y === to.y) return;
    row = from.x !== to.x ? 1 : from.y > to.y ? 2 : 0;
    flip = from.x > to.x ? -1 : 1;
  }
  function pose(progress: number, scale: number, infant = false, inside = false, beat = 0) {
    if (inside) {
      let face = seated.get(infant);
      if (!face) {
        face = pixelTexture(doorway(id, infant));
        seated.set(infant, face);
      }
      body.texture = face;
      body.scale.set(scale);
      return;
    }
    const column = progress >= 1 ? 0 : 1 + ((Math.floor(progress * 16) + (id % 2) * 4) % 8);
    // Schedule by person, not by outfit, even when the frames are shared.
    const blink =
      beat > 0 && column === 0 && !infant && views[row] !== "north" && (beat + id * 11) % 43 === 0;
    if (infant && !outfit.bundle) {
      const g = illustration(size, size);
      const p = openPen(g, style, 0.6);
      stand(g, size / 2, 29, height, () => {
        p.wash(ellipse(2.4, 0, 8, 2.4), fade(dusk, 0.34));
        bundle(p, outfits[style]);
      });
      outfit.bundle = pixelTexture(g.canvas);
    }
    body.texture =
      infant && outfit.bundle ? outfit.bundle : poses[row][blink ? blinkColumn : column];
    body.scale.set(flip * scale, scale);
  }
  return { body, face, pose };
}
