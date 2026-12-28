import { CanvasSource, Texture } from "pixi.js";
import { densityOf } from "./illustration";

export function pixelTexture(canvas: HTMLCanvasElement, mipmaps = false) {
  const source = new CanvasSource({
    resource: canvas,
    resolution: densityOf(canvas),
    scaleMode: "linear",
    autoGenerateMipmaps: mipmaps,
  });
  return new Texture({ source });
}
