import { CanvasSource, Texture } from "pixi.js";
import { densityOf } from "./illustration";

export function pixelTexture(canvas: HTMLCanvasElement) {
  const source = new CanvasSource({
    resource: canvas,
    resolution: densityOf(canvas),
    scaleMode: "linear",
  });
  return new Texture({ source });
}
