export function mapGestures(
  view: HTMLElement,
  pan: (x: number, y: number) => void,
  pinch: (factor: number, x: number, y: number, dx: number, dy: number) => void,
  tap: (event: PointerEvent) => void,
) {
  const pointers = new Map<number, PointerEvent>();
  let dragging = false;
  let released: PointerEvent | undefined;

  view.onpointerdown = (e) => {
    released = undefined;
    const layer = (e.target as Element).closest<HTMLElement>(
      "#map, #markers, #groups, #territory-names",
    );
    if (!layer || (e.pointerType !== "touch" && layer.id !== "map")) return;
    if (pointers.size && pointers.values().next().value?.pointerType !== e.pointerType) return;
    dragging = pointers.size > 0;
    pointers.set(e.pointerId, e);
    // Leave taps on labels to their buttons. A pinch belongs to the view
    // even if zooming replaces the labels under both fingers.
    if (dragging) {
      for (const id of pointers.keys()) view.setPointerCapture(id);
    } else if (layer.id === "map") layer.setPointerCapture(e.pointerId);
  };

  view.onpointermove = (e) => {
    const before = pointers.get(e.pointerId);
    if (!before) return;
    const dx = e.clientX - before.clientX;
    const dy = e.clientY - before.clientY;
    if (!dragging && Math.hypot(dx, dy) < 5) return;
    if (!dragging && e.pointerType === "touch") view.setPointerCapture(e.pointerId);
    dragging = true;
    pointers.set(e.pointerId, e);
    if (pointers.size === 1) return pan(-dx, -dy);
    if (pointers.size !== 2) return;
    const [a, b] = pointers.values();
    const other = a === e ? b : a;
    const distance = (p: PointerEvent) =>
      Math.max(1, Math.hypot(p.clientX - other.clientX, p.clientY - other.clientY));
    const box = view.getBoundingClientRect();
    pinch(
      distance(e) / distance(before),
      (before.clientX + other.clientX) / 2 - box.left,
      (before.clientY + other.clientY) / 2 - box.top,
      dx / 2,
      dy / 2,
    );
  };

  view.onpointerup = (e) => {
    if (pointers.delete(e.pointerId) && !dragging && (e.target as Element).closest("#map"))
      released = e;
  };
  // Opening a dialog on pointerup lets the browser send the same tap's click
  // to whatever button just appeared under the finger.
  view.onclick = (e) => {
    const point = released;
    released = undefined;
    if (point && (e.target as Element).closest("#map")) tap(point);
  };
  view.onpointercancel = (e) => pointers.delete(e.pointerId);
  view.onlostpointercapture = (e) => {
    // Switching capture from a label or the map also fires this event.
    if (!view.hasPointerCapture(e.pointerId)) pointers.delete(e.pointerId);
  };
}
