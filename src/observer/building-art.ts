import { block } from "./art";
import type { ShelterPlot } from "./model";
import { grain } from "./vegetation";

// Ink, cut timber from shade to sun, then cool fieldstone. Only the four
// colours of the covering (r, m, l, h) change from roof to roof.
const timber = {
  "#": "#35262a",
  d: "#583438",
  b: "#87482f",
  t: "#bd703d",
  o: "#e79d54",
  y: "#ffda87",
  w: "#fff0bb",
  i: "#505055",
  a: "#868477",
  c: "#bab699",
  p: "#ebe0bb",
};

const straw = { ...timber, r: "#98512b", m: "#d58a33", l: "#f3bd4e", h: "#ffe696" };
export const earth = { ...timber, r: "#783634", m: "#b94a32", l: "#eb7641", h: "#ffbc72" };
const wood = { ...timber, r: "#663637", m: "#94513d", l: "#c58251", h: "#f2ba78" };
const coverings = [straw, earth, wood];

export function woodcut(
  g: CanvasRenderingContext2D,
  x: number,
  y: number,
  rows: string[],
  colors: Record<string, string> = straw,
) {
  rows.forEach((row, j) => {
    for (let i = 0; i < row.length; ) {
      const key = row[i];
      let end = i + 1;
      while (row[end] === key) end++;
      if (key !== ".") block(g, colors[key], x + i, y + j, end - i);
      i = end;
    }
  });
}

// A broad lashed ridge, a high swept hood and an offset lean-to. The
// shorter cuts leave room for a planned home's actual perimeter.
const roofs = [
  [
    "....##............##....",
    "...#yo############yo#...",
    "...#twoyyyyooootttwb#...",
    "...#oybbbbbbbbbbbbyd#...",
    "..#hlhhlllhhhlllllmmr#..",
    ".#hlllllllmllmmlmmrmrr#.",
    ".#mrrmmrrrmmrrmrrdrrdd#.",
    "#hlhlllhhlllhllmllmmrrr#",
    "#lmllmlmlmmlmlmmmrmrrrd#",
    "#mrrmmrmrrmrrmmrrdrrdrd#",
    "##dd#dd#ddd#ddd#dd#dd##.",
    "..##.##.###.###.##.##...",
  ],
  [
    "..........###...........",
    "........##hll##.........",
    ".......#whhlllm##.......",
    "......#hllmlmlmmr#......",
    ".....#lmrrmmrrrmrr#.....",
    "....#hhlhlllhlllmmr#....",
    "...#hlllmmllmlmmlmrr#...",
    "..#mrrrdrrmrrmrrrrrdd#..",
    ".#hlhhlhlllhlllllmmrmr#.",
    "#hlmlmlllmlmlmmmlmrrmrd#",
    "#lmmrmlmmrmmmlmrrmrmrrd#",
    "#mrdrmrrmrrmrmmrrdrrdd##",
    ".###dd##rd#ddd##dd##d#..",
    "....##..##.###..##..#...",
  ],
  [
    ".....####...............",
    "....#yyoo####...........",
    "....#obddoyoo#####......",
    "...#hlhhlrbddoyoot###...",
    "...#hllllhlhlrbbdtoyo#..",
    "..#llmllmllmllmmmlmmr#..",
    ".#lmrrmrrmmmlmmrmrmrrd#.",
    ".#rrdhhllrrrmrrmmrrrdd#.",
    "#hhlllhllhlhlllrrmrrdd#.",
    "#lmlmmllmmlmlmllmllmmrd#",
    "#mrrmmrmmrrmrmmlmrmrrrd#",
    "##ddrr#dd#ddd#rrd#drdd##",
    "..####.##.###.###.####..",
  ],
];

const insetRoofs = [
  [
    "..##..........##..",
    ".#ywoyyyyooottwo#.",
    ".#oybbbbbbbbbbbd#.",
    ".#hlhhlllhhlllmr#.",
    "#hllllmllllmlmmrr#",
    "#mmrrmmrrmmrrmrrd#",
    "#hlhhllhlllhllmmr#",
    "#lmllmllmlmlmmrrd#",
    "#mrmmrrmmrrmrrdrd#",
    ".##dd##dd#dd##d##.",
  ],
  [
    ".......###........",
    ".....##hhl##......",
    "....#hhllllm##....",
    "...#hlmlmlmmmr#...",
    "..#lrrmmrrrmrrd#..",
    "..#hhlhlllhllmr#..",
    ".#hllllmlhllmmrr#.",
    ".#llmmlmllmmrmmr#.",
    "#hlmllmlmmllmmrrd#",
    "#mrrmmrmmrrmrrdrd#",
    ".###dd##dd#dd###..",
  ],
  [
    "...####...........",
    "..#yyoo####.......",
    "..#obbdoyoo####...",
    ".#hlhhllrbboyoo##.",
    ".#hllmlllhllrbbo#.",
    ".#lmmmlmmlmlmmmrd#",
    "#hhlrrmmrrmrrmrrd#",
    "#lllhlhlllhlllmmr#",
    "#lmllmlmlmmmmmrrd#",
    "#rrmmrrmrrmrrrd##.",
    ".##dd##dd#dd###...",
  ],
];

export function canopy(g: CanvasRenderingContext2D, { site, plan }: ShelterPlot, beam: number) {
  const shapes = plan ? insetRoofs : roofs;
  const cut = Math.floor(grain(beam, site.x, site.y) * shapes.length * coverings.length);
  const roof = shapes[cut % shapes.length];
  const colors = coverings[Math.floor(cut / shapes.length)];
  woodcut(g, plan ? 5 : 4, (plan ? 17 : 21) - roof.length, roof, colors);
}
