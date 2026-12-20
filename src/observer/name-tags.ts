import { atSea } from "./boat";
import type { Person } from "./model";

function createTag() {
  const button = document.createElement("button");
  button.type = "button";
  button.className = "tag";
  button.append(document.createElement("span"));
  return button;
}

export function openNameTags(layer: HTMLElement, activate: (id: number) => void) {
  const active = new Map<number, { button: HTMLButtonElement; seen: boolean }>();
  const spare: HTMLButtonElement[] = [];
  let previous: HTMLButtonElement | null = null;
  let refresh = true;

  function show(person: Person, count: number, leader: boolean, selected: number) {
    const { id, name, goal, voyage } = person;
    const entry = active.get(id);
    const button = entry?.button ?? spare.pop() ?? createTag();
    if (entry) entry.seen = true;
    else {
      button.onclick = () => activate(id);
      // Keep keyboard order without moving a focused button as neighbours enter the view.
      layer.insertBefore(button, previous ? previous.nextSibling : layer.firstChild);
      active.set(id, { button, seen: true });
    }
    previous = button;
    if (entry && !refresh) return button;

    if (count > 1 && leader) {
      button.dataset.count = String(count);
      button.setAttribute("aria-haspopup", "dialog");
    } else {
      delete button.dataset.count;
      button.removeAttribute("aria-haspopup");
    }
    button.children[0].textContent = name;
    button.children[0].setAttribute("data-action", goal.action);
    const afloat = voyage && voyage.ashore == null;
    const aboard = atSea(person) ? "Aboard a ship · " : afloat ? "Aboard a boat · " : "";
    button.setAttribute(
      "aria-label",
      count > 1
        ? `${count} people here, including ${name}. See activities`
        : `${name} · ${aboard}${goal.action}`,
    );
    button.setAttribute("aria-pressed", String(id === selected));
    return button;
  }

  // A wide view, death or earlier history can omit an entire set of people.
  function finish() {
    for (const [id, entry] of active) {
      if (entry.seen) entry.seen = false;
      else {
        entry.button.remove();
        spare.push(entry.button);
        active.delete(id);
      }
    }
    previous = null;
    refresh = false;
  }

  function invalidate() {
    refresh = true;
  }

  return { show, finish, invalidate };
}
