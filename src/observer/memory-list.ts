import { food, fruitKind } from "./art";
import { element, type Person, type World } from "./model";

export function openMemoryList() {
  let rows: ReturnType<typeof createRow>[] = [];

  function createRow(patchId: number) {
    return {
      patchId,
      item: document.createElement("li"),
      name: document.createElement("b"),
      quantity: document.createElement("span"),
      time: document.createElement("time"),
      picture: "",
    };
  }

  function text(node: HTMLElement, value: string) {
    if (node.textContent !== value) node.textContent = value;
  }

  return (memory: Person["memory"], patches: World["patches"]) => {
    if (rows.length !== memory.length || rows.some((row, i) => row.patchId !== memory[i].patchId)) {
      const previous = new Map(rows.map((row) => [row.patchId, row]));
      rows = memory.map(({ patchId }) => previous.get(patchId) ?? createRow(patchId));
      element("memory").replaceChildren(...rows.map((row) => row.item));
    }

    memory.forEach(({ patchId, portions, tick }, i) => {
      const row = rows[i];
      const patch = patches[patchId];
      const kind = fruitKind(patch);
      const picture = portions > 0 ? kind : kind === "pear" ? "empty tree" : "empty bush";
      if (row.picture !== picture) {
        const icon = food(patch, portions > 0);
        icon.style.width = "29px";
        row.item.replaceChildren(icon, row.name, row.quantity, row.time);
        row.picture = picture;
      }
      text(row.name, patch.name);
      text(row.quantity, portions ? `${portions} left` : "Empty");
      text(row.time, `H${tick}`);
    });
  };
}
