import { Texture } from "pixi.js";

// All field-guide sprites keep hard pixel edges, including at fractional zooms.
export function pixelTexture(canvas: HTMLCanvasElement) {
  const image = Texture.from(canvas);
  image.source.scaleMode = "nearest";
  return image;
}
