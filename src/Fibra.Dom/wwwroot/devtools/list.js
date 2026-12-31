import { element } from "./element.js";

const SPARE = 5; // rows above and below what's visible

/**
 * A list that only has elements for its visible part, because an app can have thousands of components.
 * @param rowHeight In px, as in styles.js.
 * @param row Makes the element for an item.
 * @param select Called with the item that the arrow keys go to.
 * @param open Called for a click or Enter.
 * @param hover Called with the item under the pointer, or with nothing.
 * @param next Which row a key goes to, if it isn't one that all lists have.
 */
export function createList({ name, label, role, itemRole, rowHeight, row, select, open = select, hover, next }) {
  const space = element("div", { className: "space" });
  const node = element("div", { className: `list ${name}`, role, tabIndex: 0, ariaLabel: label }, space);
  let items = [], selected = -1;

  function draw() {
    const first = Math.max(0, Math.floor(node.scrollTop / rowHeight) - SPARE);
    const end = Math.min(items.length, Math.ceil((node.scrollTop + node.clientHeight) / rowHeight) + SPARE);
    space.replaceChildren(...items.slice(first, end).map((item, i) => place(row(item), first + i)));
    if (selected >= first && selected < end) node.setAttribute("aria-activedescendant", `${name}-${selected}`);
    else node.removeAttribute("aria-activedescendant");
  }

  function place(line, index) {
    Object.assign(line, { id: `${name}-${index}`, role: itemRole, ariaSelected: index === selected });
    line.classList.add("row");
    line.style.top = `${index * rowHeight}px`;
    return line;
  }

  function indexFor(key) {
    switch (key) {
      case "ArrowDown": return selected + 1;
      case "ArrowUp": return selected - 1;
      case "Home": return 0;
      case "End": return items.length - 1;
      default: return next?.(key, items, selected);
    }
  }

  const itemAt = event => items[Math.floor((event.clientY - space.getBoundingClientRect().top) / rowHeight)];

  node.addEventListener("scroll", draw);
  new ResizeObserver(draw).observe(node);
  node.addEventListener("click", event => { const item = itemAt(event); if (item) open(item); });
  if (hover) {
    node.addEventListener("pointermove", event => hover(itemAt(event)));
    node.addEventListener("pointerleave", () => hover(null));
  }
  node.addEventListener("keydown", event => {
    if (event.altKey || event.ctrlKey || event.metaKey) return;
    if (event.key === "Enter" && items[selected]) return open(items[selected]);
    const index = indexFor(event.key);
    if (index === undefined) return;
    event.preventDefault();
    if (items[index]) select(items[index]);
  });

  function scrollTo(index) {
    const top = index * rowHeight;
    if (top < node.scrollTop) node.scrollTop = top;
    else if (top + rowHeight > node.scrollTop + node.clientHeight) node.scrollTop = top + rowHeight - node.clientHeight;
  }

  return {
    node,
    /**
     * @param index The selected one, or -1.
     * @param scrolls Whether to scroll to it.
     * @param added How many rows are new at the top. What's below stays where it is, unless the list is at its top.
     */
    show(all, index, { scrolls = false, added = 0 } = {}) {
      items = all;
      selected = index;
      space.style.height = `${items.length * rowHeight}px`;
      if (added && node.scrollTop > 0) node.scrollTop += added * rowHeight;
      if (scrolls && selected >= 0) scrollTo(selected);
      draw();
    },
  };
}
