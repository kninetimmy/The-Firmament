import { block, tile } from "./art";
import type { Corner, HomePlan } from "./model";

export const corners: Corner[] = ["NW", "NE", "SE", "SW"];

// Paint from the north edge inward. Opposite faces of a shared wall meet
// at the tile boundary, even when only one household has a roof.
export function homeEdges(g: CanvasRenderingContext2D, plan: HomePlan) {
  const top = -tile / 2;
  g.save();
  g.translate(g.canvas.width / 2, g.canvas.height / 2);
  for (const corner of corners) {
    if (plan.foundation?.from === corner) {
      block(g, "#5f4233", -11, top + 2, 22, 4);
      block(g, "#b17b49", -10, top + 2, 20, 3);
      for (const x of [-9, -4, 2, 6]) block(g, "#ebbf7b", x, top + 4, 3);
    }
    if (plan.wall?.from === corner) {
      block(g, "#562e28", -10, top, 20, 4);
      block(g, "#ae5331", -9, top + 1, 18, 2);
      block(g, "#ec9751", -9, top, 18);
      for (const x of [-8, -2, 5]) block(g, "#d57a43", x, top + 2, 3);
      if (plan.neighborId !== null) {
        // A pair of contrasting ties marks the face borrowed from next door.
        for (const x of [-5, 3]) {
          block(g, "#284744", x, top, 2, 4);
          block(g, "#88d7b6", x, top, 1, 3);
        }
      }
    }
    if (plan.opening?.from === corner) {
      block(g, "#e8bb73", -3, top, 6, 6);
      block(g, "#ffe199", -2, top + 1, 4);
      block(g, "#bb8047", -2, top + 4, 3);
      for (const x of [-6, 3]) {
        block(g, "#4b3229", x, top, 3, 5);
        block(g, "#c6773a", x + 1, top + 1, 1, 3);
        block(g, "#ffda85", x, top, 2);
      }
    }
    g.rotate(Math.PI / 2);
  }
  g.restore();
}
