import { block, oval, tile } from "./art";
import { canopy, woodcut } from "./building-art";
import type { Corner, HomePlan, ShelterPlot } from "./model";

export const corners: Corner[] = ["NW", "NE", "SE", "SW"];

// The seated portraits sit above the sunlit sill. Keep the south cutaway
// in the same place even when the high edge of the shelter changes.
export function coveredBed(g: CanvasRenderingContext2D, bed: ShelterPlot) {
  const beam = bed.parts.find((p) => p.kind === "Beam");
  if (!beam) throw new Error("Covered shelter has no beam.");
  if (bed.plan) {
    woodcut(g, 5, 14, [
      "##################",
      "#bdddddddddddddbb#",
      "#otb#dddddddd#btb#",
      "#ybotbbbbbbbbtbtb#",
      "#obdtttbbttbbbdtb#",
      "#tboyyoooooottdbb#",
      "#bdtttttbbbbbbddb#",
      ".#yyooooooooottt#.",
      "..##############..",
    ]);
  } else {
    oval(g, "#20363370", 16, 27, 11, 5);
    oval(g, "#926040", 16, 27, 11, 3);
    oval(g, "#dfab61", 15, 27, 10, 3);
    woodcut(g, 5, 18, [
      "######################",
      "#bdddddddddddddddddbb#",
      "#tbbttb########bttbbt#",
      "#ot#otbddddddddbtb#tb#",
      "#yy#tbdbbbbbbbbdbd#yo#",
      "#bb#bdtttbbbtbbbdd#bb#",
      "#ot#dtttbbbbbbbtbd#tb#",
      "#yt#toooootttoottd#tb#",
      "#ot#oyyyoooooootbb#ob#",
      "#yb#tttttbbbttbbdd#ob#",
      "#bdyyyyyooooooootttbd#",
      ".####################.",
    ]);
    block(g, "#f4ca83", 11, 30, 7);
  }
  canopy(g, bed, corners.indexOf(beam.from));
}

// Paint from the north edge inward. Opposite faces of a shared wall meet
// at the tile boundary, even when only one household has a roof.
export function homeEdges(g: CanvasRenderingContext2D, plan: HomePlan) {
  const top = -tile / 2;
  g.save();
  g.translate(g.canvas.width / 2, g.canvas.height / 2);
  for (const corner of corners) {
    if (plan.foundation?.from === corner) {
      woodcut(g, -11, top + 2, [
        ".####################.",
        "#oyyooootoyyyoooyyoot#",
        "#tttootttttttoottttbb#",
        ".bbdddbbbdddbbbbbddb..",
      ]);
    }
    if (plan.wall?.from === corner) {
      woodcut(g, -10, top, [
        "#yyyooyyyyyooooooot#",
        "#otttttootttttoottt#",
        "#ttbbbbttttbbbbbtbb#",
        "#dddddddddddddddddd#",
      ]);
      if (plan.neighborId !== null) {
        // A pair of contrasting ties marks the face borrowed from next door.
        for (const x of [-5, 3]) {
          block(g, "#234345", x, top, 2, 4);
          block(g, "#72c4aa", x, top, 1, 3);
          block(g, "#d6f4c7", x, top, 2);
        }
      }
    }
    if (plan.opening?.from === corner) {
      woodcut(g, -6, top, [
        "###yyyyyy###",
        "#wo#yyyy#wo#",
        "#ot#oyyo#ot#",
        "#tb#oooo#tb#",
        "###tyyyot###",
        "...oooooo...",
      ]);
    }
    g.rotate(Math.PI / 2);
  }
  g.restore();
}
