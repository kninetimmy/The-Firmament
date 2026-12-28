// Keep map coordinates in plot units. Only the backing store needs extra
// samples for fine pen lines when zoomed in or viewed on a Retina screen.
const densities = new WeakMap<HTMLCanvasElement, number>();

export function illustration(width: number, height: number, density = 3) {
  const canvas = document.createElement("canvas");
  const scale = canvas.ownerDocument?.defaultView ? density : 1;
  canvas.width = width * scale;
  canvas.height = height * scale;
  const g = canvas.getContext("2d");
  if (!g) throw new Error("Cannot draw the atlas.");
  if (scale !== 1) {
    g.scale(scale, scale);
    densities.set(canvas, scale);
  }
  g.lineCap = "round";
  g.lineJoin = "round";
  return g;
}

export const densityOf = (canvas: HTMLCanvasElement) => densities.get(canvas) ?? 1;
