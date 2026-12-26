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
  let drawing = "";
  let pending: { stage: string; since: number } | undefined;
  let update = "Waiting for map";
  let request = "";
  let apply = "";
  let tiles = "";
  const ms = (value: number) => `${Math.round(value)} ms`;
  function display(now: number) {
    panel.textContent = [
      drawing,
      update,
      [apply, request].filter(Boolean).join(" · "),
      pending && `Now · ${pending.stage} · ${ms(now - pending.since)}`,
      tiles,
    ]
      .filter(Boolean)
      .join("\n");
  }
  return {
    async wait<T>(stage: "Waiting for headers" | "Downloading body", response: Promise<T>) {
      const current = { stage, since: performance.now() };
      pending = current;
      // The drawing loop starts only after the first map has arrived.
      const timer =
        lastMap === undefined ? setInterval(() => display(performance.now()), 500) : undefined;
      try {
        return await response;
      } finally {
        clearInterval(timer);
        if (pending === current) {
          pending = undefined;
          if (timer !== undefined) display(performance.now());
        }
      }
    },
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
      drawing = `${fps} FPS · longest gap ${ms(gap)}`;
      display(now);
      since = now;
      frames = gap = 0;
    },
  };
}
