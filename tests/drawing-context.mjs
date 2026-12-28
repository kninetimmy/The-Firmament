// Journal and navigation tests observe draw calls without rasterizing the map.
// home-art.test.mjs records the actual paths for geometry assertions.
export function drawingContext(canvas, paint = () => {}) {
  return {
    canvas,
    save() {}, restore() {}, translate() {}, rotate() {}, scale() {}, setTransform() {},
    beginPath() {}, moveTo() {}, lineTo() {}, quadraticCurveTo() {}, ellipse() {},
    closePath() {}, clip() {}, clearRect() {},
    fill: paint, fillRect: paint, stroke: paint, drawImage: paint,
  };
}
