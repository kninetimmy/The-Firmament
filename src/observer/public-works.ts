import { block, oval, surface, tile } from "./art";
import { earth, woodcut } from "./building-art";
import { circumference, longitude } from "./frontier";
import type { Camp, Cell } from "./model";

export function well() {
  const g = surface(tile, tile);
  oval(g, "#293d3268", 13, 19, 10, 4);
  oval(g, "#40362f", 11, 17, 10, 5);
  oval(g, "#79796c", 11, 16, 9, 5);
  woodcut(g, 2, 16, [
    "ppcciippppcciaaaiii",
    "cccaicccccaaiaaiiii",
    ".aaaiiaaaaaiiiiaai.",
    "..iccccaiacccaiii..",
    "....aaaiiaaaiii....",
  ]);
  oval(g, "#40362f", 11, 13, 10, 5);
  oval(g, "#c5c5a9", 11, 12, 9, 5);
  oval(g, "#183e52", 11, 12, 7, 3);
  oval(g, "#24829c", 11, 13, 6, 2);
  block(g, "#56cdd2", 6, 13, 9, 2);
  block(g, "#e5fff1", 7, 13, 4);
  block(g, "#aff3e2", 13, 14, 2);
  block(g, "#fff1c7", 6, 8, 5);
  block(g, "#fff1c7", 4, 15, 3);
  block(g, "#fff1c7", 8, 16, 5);
  block(g, "#767a69", 7, 15, 1, 2);
  block(g, "#767a69", 14, 16, 1, 2);

  for (const x of [2, 18]) {
    block(g, "#40362f", x, 2, 3, 11);
    block(g, "#bb7748", x + 1, 3, 1, 9);
  }
  woodcut(g, 1, 0, [
    ".##..............##..",
    "#yyoyyyyyyyyooyyoyyo#",
    "#otttbtbtttbyytttttb#",
    ".###########yo######.",
  ]);
  // The pail hangs to one side, leaving the blue pool in view.
  woodcut(g, 10, 4, [
    "...b...",
    "..#o#..",
    ".#...#.",
    "#######",
    "#yooob#",
    "#otttb#",
    ".#otb#.",
    "..###..",
  ]);
  return g.canvas;
}

export function masonryStage({ windbreak }: Camp) {
  if (!windbreak?.footing) return;
  if (!windbreak.wall) return "footing";
  return windbreak.fitted ? "glazed" : "brick";
}

// The pane closes the gap under the eaves. The footing and brickwork can
// survive the fall of the covering, even when the pane shatters.
export function windbreak(stage: NonNullable<ReturnType<typeof masonryStage>>) {
  const g = surface(tile, tile);
  woodcut(g, 2, 14, ["..###..####.", ".ppccipppcc#", "#ccaaiccaaa#", "#ii###iii##."]);
  if (stage === "footing") return g.canvas;
  woodcut(
    g,
    2,
    8,
    [
      ".##########.",
      "#hhllrhhllm#",
      "#mrrrdmmrrr#",
      "#mlrhlllrll#",
      "#rrdmmrrdmm#",
      "#hlllrlllmm#",
      "#mmrrdmmrrr#",
      ".dddddddddd.",
    ],
    earth,
  );
  if (stage === "glazed") {
    block(g, "#35262a", 2, 4, 12, 6);
    for (const x of [3, 9]) {
      block(g, "#397478", x, 5, 4, 4);
      block(g, "#80cbc2", x, 5, 4, 3);
      block(g, "#fff4cb", x + 1, 5, 2);
      block(g, "#fff4cb", x, 6);
    }
    block(g, "#d77d3b", 7, 5, 1, 4);
    block(g, "#ffc371", 3, 9, 9);
  }
  return g.canvas;
}

// Only the approach at the roof has been graded. Leave the rest of the
// route as bare ground until somebody has actually worked there.
export function gradedApproach() {
  const g = surface(tile, tile);
  woodcut(g, 0, 16, [
    ".iiiiiiiiiiiiiiiiiiiiii.",
    "appccaippccipppccipccca.",
    "accaaaccccccccccccaaccci",
    "icccccpppccccccccccppcca",
    "acppcccccccccaacccccccci",
    "iccccccccaacccccccpppcci",
    "iaaaccicaaaiccccaicccaai",
    ".iii.iiiiiiii.iiii.iiii.",
  ]);
  return g.canvas;
}

function direction(from: Cell, to: Cell) {
  const dx = longitude(to.x - from.x, circumference / tile);
  if (dx !== 0) return dx > 0 ? 0 : 2;
  return to.y > from.y ? 1 : 3;
}

export function spanMask(bank: Cell, deck: Cell, landing: Cell) {
  return (1 << direction(deck, bank)) | (1 << direction(deck, landing));
}

// Include only the arms the workers actually joined, including at a bend or the date line.
export function streetMask(course: Cell[], i: number) {
  const back = i > 0 ? 1 << direction(course[i], course[i - 1]) : 0;
  const ahead = i + 1 < course.length ? 1 << direction(course[i], course[i + 1]) : 0;
  return back | ahead;
}

export function mainStreet(mask: number) {
  const g = surface(tile, tile);
  g.translate(tile / 2, tile / 2);
  const sand = "#e8b55f";
  block(g, "#70513b", -5, -5, 10, 10);
  block(g, sand, -4, -4, 8, 8);
  for (const arm of [1, 2, 4, 8]) {
    // Keep the north and west kerbs sunlit where two tiles join.
    const sun = arm === 1 || arm === 8;
    if (mask & arm) {
      block(g, "#70513b", 4, -5, 8, 10);
      block(g, sand, 4, -4, 8, 8);
      block(g, "#bc8047", 4, sun ? 3 : -4, 8);
      block(g, "#ffdc89", 4, sun ? -4 : 3, 8);
      for (const x of [5, 9]) {
        block(g, "#fae4ab", x, sun ? -5 : 4, 3);
        block(g, "#ae8356", x, sun ? 4 : -5, 3);
      }
      block(g, "#f9cd76", 7, -2, 4);
      block(g, "#fbe099", 5, 1, 2);
      block(g, "#d2954a", 9, 0, 2);
    } else {
      const light = arm === 4 || arm === 8;
      block(g, light ? "#ffdc89" : "#bc8047", 3, -4, 1, 8);
      for (const y of [-3, 1]) block(g, light ? "#fae4ab" : "#ae8356", 4, y, 1, 3);
    }
    g.rotate(Math.PI / 2);
  }
  block(g, "#ffdf8e", -3, -2, 4);
  block(g, "#f5cc77", -1, -1, 4);
  block(g, "#cc8b42", 0, 2, 2);
  return g.canvas;
}

export function townHall() {
  const g = surface(26, 28);
  oval(g, "#28243270", 13, 24, 12, 3);
  // A swallowtail and projecting gable read above the mill and bin.
  woodcut(
    g,
    0,
    0,
    [
      "............##########....",
      "............#ywwyyyo#.....",
      "............#tyyyoo#......",
      "............#tooyooo#.....",
      "............#b########....",
      "...........####...........",
      "......#####hllo#####......",
      ".....#hlllhhoohllhll#.....",
      "....#hllllmhyohlmllml#....",
      "...#hllmmlhy##ohmlmmmr#...",
      "..#llrmmrhy#oy#ohrrrmrr#..",
      ".#hlllllhy#yyoo#ohllmmlr#.",
      ".#llllmhy#ytbbto#ohmmlmr#.",
      "#llmmlhy#yob##bto#ohmrmrr#",
      "#mrrrhy#yob#oy#bto#ohrrrd#",
      "#dddhyooyyyyyyooooooohddd#",
      ".########################.",
      "..#obyyyybtbbbbbtbyyybt#..",
      "..#otypybt#oooo#tbypybt#..",
      "..#ybtpbt#otbbto#tbypbt#..",
      "..#ybybbt#tdbbdb#tbbobt#..",
      "..#obyptt#tdbbdb#typobt#..",
      "..#tbppbt#toyyot#tbpobt#..",
      "..#bbbbb##########bbbbb#..",
      "..#icaa#ppppppcccc#caii#..",
      "...####acccaaacccaa####...",
      "......#pppppccccccaa#.....",
      ".......#############......",
    ],
    earth,
  );
  return g.canvas;
}

export function handMill() {
  const g = surface(13, 14);
  oval(g, "#28303466", 6, 11, 6, 2);
  woodcut(g, 0, 0, [
    "........###..",
    "........#yo#.",
    "........#ob#.",
    "....#####tb#.",
    "..##pppc#tb#.",
    ".#pppccc#bb#.",
    "#ppcciiaccca#",
    "#ccca##accca#",
    "#aaccccccaaa#",
    ".#iaaaaaaii#.",
    "#cpiiiiiiiac#",
    "#aaccccccaaa#",
    ".#iiaaaaaii#.",
    "...#######...",
  ]);
  return g.canvas;
}

// Keep a small set of reusable textures, independent of dates and traffic.
export function laneStyle(site: Cell, lane: NonNullable<Camp["street"]>) {
  const drain = lane.drainedAt == null ? "none" : lane.siltAt == null ? "clear" : "silt";
  return {
    turns: direction(site, lane.approach),
    drain,
    muddy: lane.runoffAt != null,
    gate: lane.gateAt != null,
  };
}

export function pavedLane({ turns, drain, muddy, gate }: ReturnType<typeof laneStyle>) {
  const g = surface(tile * 2, tile * 2);
  g.translate(tile, tile);
  g.rotate((turns * Math.PI) / 2);
  woodcut(g, 5, -4, [
    "iiiiiiiiiiiiiiii",
    "ipppcippccipppci",
    "icccciccccicccci",
    "iaaaaicaaaicaaai",
    "iiipppciiippccii",
    "ipiccccippicccci",
    "icaiaaaicaicaaai",
    "iiiiiiiiiiiiiiii",
  ]);
  if (drain !== "none") {
    const silt = drain === "silt";
    block(g, "#3e3832", 5, 4, 16, 4);
    block(g, silt ? "#a56638" : "#417e80", 5, 5, 16, 2);
    block(g, silt ? "#c99056" : "#74c9c1", 5, 6, 15);
    for (const x of [6, 12, 16]) {
      block(g, silt ? "#71452e" : "#d5efc6", x, 5, 3);
      block(g, silt ? "#e4ad61" : "#79c8bd", x - 1, 6);
    }
  }
  if (muddy) {
    oval(g, "#7a442e", 10, 0, 4, 2);
    oval(g, "#9f6037", 15, 1, 4, 2);
    block(g, "#b67442", 8, -2, 5);
    block(g, "#789084", 10, -1, 5, 2);
    block(g, "#cbd3ab", 10, -1, 3);
    block(g, "#653825", 16, 2, 2);
  }
  if (gate) {
    for (const y of [-7, 2]) {
      woodcut(g, 10, y, [".##.", "#wy#", "#ot#", "#tb#", ".##."]);
    }
  }
  return g.canvas;
}

export function bridgeDeck(mask: number) {
  const g = surface(tile, tile);
  g.translate(tile / 2, tile / 2);
  // Lay planks across the span; rail only the outside of a bend.
  g.save();
  if (mask === (2 | 8)) g.rotate(Math.PI / 2);
  block(g, "#422c2a", -5, -5, 10, 10);
  for (let x = -5; x < 4; x += 3) {
    block(g, "#ba7041", x, -4, 2, 8);
    block(g, "#edb363", x, -4, 1, 7);
  }
  g.restore();
  for (const side of [1, 2, 4, 8]) {
    if (mask & side) {
      woodcut(g, 4, -6, [
        "########",
        "toyyoott",
        "#ot#ot#o",
        "#ot#yt#o",
        "#yt#ot#o",
        "#ot#ot#y",
        "#ot#ot#o",
        "#ob#ot#o",
        "#ot#ot#o",
        "#tb#ob#t",
        "toyoottt",
        "########",
      ]);
      for (const y of [-7, 3]) {
        woodcut(g, 8, y, ["####", "#yo#", "#tb#", "####"]);
      }
    } else {
      block(g, "#422c2a", 4, -5, 2, 10);
      block(g, "#f2b65e", 4, -4, 1, 8);
    }
    g.rotate(Math.PI / 2);
  }
  return g.canvas;
}

export function grainBin(filled: boolean) {
  const g = surface(14, 17);
  oval(g, "#28231677", 7, 15, 6, 1);
  woodcut(g, 0, 0, [
    ".....####.....",
    "....#whlm#....",
    "...#hlhlmr#...",
    "..#hhllmlmr#..",
    ".#hllllmmlrr#.",
    "#hllmlmmlmrrr#",
    "#mrrmmrrmrrrd#",
    ".############.",
    "..#yotototb#..",
    "..#b######b#..",
    "..#y#dddd#o#..",
    "..#o#dddd#t#..",
    "..#t#bbbb#b#..",
    "..#oyyooott#..",
    "..#bbbbbbbb#..",
    "..#ot####tb#..",
    "..###....###..",
  ]);
  if (filled) woodcut(g, 4, 10, ["..wy..", ".whhy.", "yylhlo"]);
  return g.canvas;
}
