import type { Cell, Ecology, RegionLife, World } from "./model";

export function regionIndex(grid: Ecology, site: Cell) {
  const x = Math.floor(site.x / grid.regionSize) + grid.columns / 2;
  const y = Math.floor(site.y / grid.regionSize) + grid.regions.length / grid.columns / 2;
  return y * grid.columns + x;
}

const weatherInk = {
  Storm: "#5a6494",
  Snow: "#e3f0f0",
  Hurricane: "#37345e",
  Wildfire: "#e17837",
  Impact: "#ad353e",
};

function colour(region: RegionLife) {
  if (region.weather !== "Clear") return weatherInk[region.weather];
  if (!region.capacity) return "#294451";
  const fraction = region.forage / region.capacity;
  return fraction > 0.55 ? "#397358" : fraction > 0.2 ? "#83a66e" : "#d7b46d";
}

export function survey(
  root: HTMLElement,
  surveyHour: HTMLElement,
  world: World,
  selected: Cell,
  earlier: (hour: number) => void,
) {
  const grid = world.ecology;
  if (!grid) return;
  const { columns, regions, regionSize } = grid;
  const rows = regions.length / columns;
  const size = 20;
  const chart = document.createElement("canvas");
  chart.width = columns * size;
  chart.height = rows * size;
  chart.className = "survey";
  chart.tabIndex = 0;
  chart.setAttribute("role", "slider");
  chart.setAttribute("aria-label", "Region. Select a square or use the arrow keys");
  chart.setAttribute("aria-valuemin", "0");
  chart.setAttribute("aria-valuemax", String(regions.length - 1));
  const context = chart.getContext("2d");
  if (!context) throw new Error("Cannot paint the wildlife survey.");
  const brush = context;
  const legend = document.createElement("p");
  legend.className = "survey-legend";
  legend.textContent = "Green: pasture · Gold: sparse · Blue: no pasture · Dots: wild herds";
  const title = document.createElement("h3");
  const report = document.createElement("p");
  report.setAttribute("aria-live", "polite");
  const totals = regions.reduce(
    ([goats, horses], r) => [goats + r.goats, horses + r.horses],
    [0, 0],
  );
  surveyHour.textContent = `H${world.tick} · Worldwide: ${totals[0]} wild goats · ${totals[1]} wild horses`;
  root.append(chart, legend, title, report);
  let index = regionIndex(grid, selected);
  function choose(next: number) {
    index = next;
    const x = next % columns;
    const y = Math.floor(next / columns);
    const r = regions[next];
    const left = (x - columns / 2) * regionSize;
    const top = (y - rows / 2) * regionSize;
    title.textContent = `Region ${next + 1} · ${r.weather}`;
    report.textContent =
      `${r.goats} wild goats · ${r.horses} wild horses · Forage ${r.forage}/${r.capacity}. ` +
      `Northwest corner (${left}, ${top}). Each square covers ${regionSize} × ${regionSize} cells.`;
    chart.setAttribute("aria-valuenow", String(index));
    chart.setAttribute("aria-valuetext", `${title.textContent}. ${report.textContent}`);
    brush.fillStyle = "#172f2c";
    brush.fillRect(0, 0, chart.width, chart.height);
    regions.forEach((area, i) => {
      const u = (i % columns) * size;
      const v = Math.floor(i / columns) * size;
      brush.fillStyle = colour(area);
      brush.fillRect(u, v, size - 1, size - 1);
      if (area.goats + area.horses > 0) {
        const radius = area.goats + area.horses > 100 ? 4 : 2;
        brush.fillStyle = "#162f2b";
        brush.fillRect(u + 10 - radius, v + 10 - radius, 2 * radius, 2 * radius);
      }
    });
    brush.lineWidth = 3;
    brush.strokeStyle = "#fff6c2";
    brush.strokeRect(x * size + 2, y * size + 2, size - 5, size - 5);
  }
  chart.onclick = (event) => {
    const x = Math.floor((event.offsetX / chart.clientWidth) * columns);
    const y = Math.floor((event.offsetY / chart.clientHeight) * rows);
    if (x >= 0 && x < columns && y >= 0 && y < rows) choose(y * columns + x);
  };
  chart.onkeydown = (event) => {
    const delta = { ArrowUp: -columns, ArrowDown: columns, ArrowLeft: -1, ArrowRight: 1 };
    const step = delta[event.key as keyof typeof delta];
    if (!step) return;
    event.preventDefault();
    event.stopPropagation();
    choose(Math.max(0, Math.min(regions.length - 1, index + step)));
  };
  choose(index);
  const hazards = document.createElement("div");
  hazards.className = "survey-hazards";
  for (const [kind, ink] of Object.entries(weatherInk)) {
    const affected = regions.flatMap((r, i) => (r.weather === kind ? [i] : []));
    if (!affected.length) continue;
    const button = document.createElement("button");
    button.type = "button";
    button.textContent = `${kind} · ${affected.length}`;
    button.style.borderLeftColor = ink;
    button.onclick = () => choose(affected.find((i) => i > index) ?? affected[0]);
    hazards.append(button);
  }
  root.append(hazards);
  if (world.tick >= 24) {
    const previous = document.createElement("button");
    previous.type = "button";
    previous.textContent = `Revisit H${world.tick - 24} · one day earlier`;
    previous.onclick = () => earlier(world.tick - 24);
    root.append(previous);
  }
}
