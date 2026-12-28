// Thirty-two residents, each dressed by hand. Everyone keeps the same clothes
// from every side and in the portrait, so they can be picked out of a crowd.
export type Hair = "short" | "long" | "bun" | "curly" | "braid" | "beard" | "crop";
export type Hat = "straw" | "cap" | "beret" | "scarf" | "hood" | "band";
export type Garment = "tunic" | "stripes" | "vest" | "dress" | "apron" | "shawl";
export type Outfit = {
  skin: string;
  hair: string;
  cut: Hair;
  garment: Garment;
  top: string;
  bottom: string;
  hat?: Hat;
  trim: string;
};

const skin = {
  fair: "#f8d2ae",
  peach: "#efbd90",
  honey: "#dca06c",
  tan: "#bf8056",
  umber: "#93593c",
  deep: "#6e4632",
};
const hair = {
  black: "#2b2233",
  brown: "#80492b",
  copper: "#c95c2f",
  gold: "#eebd55",
  grey: "#a19ea8",
  white: "#f1ebdf",
};
const dye = {
  red: "#cf3f3f",
  teal: "#1f9094",
  ochre: "#eeb038",
  blue: "#3a6dbb",
  green: "#79a83f",
  plum: "#8f4c94",
  orange: "#e9803f",
  linen: "#f8ecd2",
  navy: "#43527c",
  rose: "#e07894",
  sea: "#4fb096",
  brown: "#9c6641",
};

type Look = [
  skin: keyof typeof skin,
  hair: keyof typeof hair,
  cut: Hair,
  garment: Garment,
  top: keyof typeof dye,
  bottom: keyof typeof dye,
  trim: keyof typeof dye,
  hat?: Hat,
];
const looks: Look[] = [
  ["peach", "copper", "braid", "dress", "teal", "ochre", "ochre"],
  ["deep", "black", "beard", "vest", "ochre", "navy", "red", "cap"],
  ["tan", "black", "bun", "apron", "red", "green", "ochre"],
  ["fair", "gold", "short", "stripes", "blue", "brown", "ochre", "straw"],
  ["honey", "brown", "curly", "tunic", "green", "plum", "linen"],
  ["umber", "black", "long", "shawl", "plum", "rose", "ochre", "band"],
  ["fair", "grey", "beard", "tunic", "navy", "brown", "red", "beret"],
  ["tan", "brown", "short", "apron", "orange", "teal", "linen", "scarf"],
  ["deep", "black", "curly", "stripes", "red", "ochre", "linen"],
  ["peach", "brown", "long", "dress", "rose", "blue", "linen", "straw"],
  ["honey", "black", "crop", "vest", "linen", "teal", "orange", "band"],
  ["fair", "copper", "bun", "shawl", "sea", "plum", "ochre"],
  ["umber", "grey", "short", "tunic", "ochre", "green", "blue", "cap"],
  ["peach", "gold", "braid", "apron", "blue", "red", "linen", "scarf"],
  ["tan", "black", "beard", "stripes", "sea", "navy", "orange"],
  ["fair", "white", "bun", "dress", "plum", "linen", "teal"],
  ["deep", "black", "braid", "tunic", "orange", "blue", "teal", "band"],
  ["honey", "copper", "curly", "vest", "teal", "brown", "rose"],
  ["peach", "black", "long", "apron", "ochre", "plum", "red", "hood"],
  ["umber", "black", "crop", "dress", "sea", "red", "ochre", "beret"],
  ["fair", "brown", "beard", "vest", "red", "green", "ochre", "straw"],
  ["tan", "gold", "bun", "stripes", "plum", "teal", "rose"],
  ["deep", "grey", "curly", "shawl", "blue", "ochre", "linen"],
  ["honey", "brown", "short", "tunic", "rose", "navy", "green", "hood"],
  ["peach", "copper", "short", "stripes", "ochre", "teal", "red", "cap"],
  ["umber", "black", "bun", "apron", "green", "orange", "linen", "band"],
  ["fair", "gold", "curly", "dress", "navy", "rose", "sea"],
  ["tan", "black", "long", "tunic", "linen", "red", "teal", "straw"],
  ["deep", "white", "beard", "shawl", "orange", "plum", "sea", "beret"],
  ["honey", "black", "braid", "stripes", "teal", "rose", "ochre", "scarf"],
  ["peach", "grey", "crop", "apron", "navy", "sea", "orange"],
  ["umber", "brown", "curly", "dress", "ochre", "blue", "red", "scarf"],
];

export const outfitCount = looks.length;

export const outfits: Outfit[] = looks.map(
  ([tone, shade, cut, garment, top, bottom, trim, hat]) => ({
    skin: skin[tone],
    hair: hair[shade],
    cut,
    garment,
    top: dye[top],
    bottom: dye[bottom],
    hat,
    trim: dye[trim],
  }),
);
