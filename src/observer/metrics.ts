type Sample = {
  start: number;
  headers: number;
  body: number;
  parsed: number;
  merged: number;
  full: boolean;
  hours: number;
  characters: number;
};

export type Monitor = ReturnType<typeof monitor>;

// Keep only the last map update. Unchanged polls must not hide a slow download.
export function monitor(panel: HTMLElement) {
  let since = performance.now();
  let lastFrame = since;
  let frames = 0;
  let gap = 0;
  let lastMap: number | undefined;
  let update = "Waiting for map";
  let request = "";
  let apply = "";
  let tiles = "";
  const ms = (value: number) => `${Math.round(value)} ms`;
  return {
    unchanged(start: number) {
      request = `unchanged · ${ms(performance.now() - start)}`;
    },
    map(url: string, sample: Sample) {
      const { start, headers, body, parsed, merged, full, hours, characters } = sample;
      const resource = performance.getEntriesByName(url, "resource").at(-1) as
        | PerformanceResourceTiming
        | undefined;
      const size =
        resource?.encodedBodySize && resource.startTime >= start - 1
          ? `${(resource.encodedBodySize / 1024).toFixed(1)} KiB`
          : `${(characters / 1000).toFixed(1)}k chars`;
      const interval = lastMap === undefined ? "" : ` · +${hours} h in ${ms(merged - lastMap)}`;
      update = [
        `${full ? "Full" : "Delta"} · ${size}${interval}`,
        `Headers ${ms(headers - start)} · body ${ms(body - headers)}`,
        `JSON ${ms(parsed - body)} · merge ${ms(merged - parsed)}`,
      ].join("\n");
      lastMap = merged;
      request = "";
      apply = "";
    },
    applied(start: number) {
      apply = `View ${ms(performance.now() - start)}`;
    },
    terrain(pending: number, reused: number) {
      tiles = `Terrain · ${pending} pending · ${reused} reused`;
    },
    frame(now: number) {
      frames++;
      gap = Math.max(gap, now - lastFrame);
      lastFrame = now;
      if (now - since < 500) return;
      const fps = Math.round((frames * 1000) / (now - since));
      panel.textContent = [
        `${fps} FPS · longest gap ${ms(gap)}`,
        update,
        [apply, request].filter(Boolean).join(" · "),
        tiles,
      ]
        .filter(Boolean)
        .join("\n");
      since = now;
      frames = gap = 0;
    },
  };
}
