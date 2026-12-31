import { element } from "./element.js";

const ROW = 22; // px, as in styles.js
const SPARE = 5; // rows above and below what's visible

/** The list of components. It only has rows for the visible part, because an app can have thousands. */
export function createTree({ select, hover }) {
  const space = element("div", { className: "space" });
  const node = element("div", { className: "tree", role: "tree", tabIndex: 0, ariaLabel: "Components" }, space);
  let items = [], selected = -1;

  function draw() {
    const first = Math.max(0, Math.floor(node.scrollTop / ROW) - SPARE);
    const end = Math.min(items.length, Math.ceil((node.scrollTop + node.clientHeight) / ROW) + SPARE);
    space.style.height = `${items.length * ROW}px`;
    space.replaceChildren(...items.slice(first, end).map((item, i) => row(item, first + i)));
    if (selected >= first && selected < end) node.setAttribute("aria-activedescendant", `row-${selected}`);
    else node.removeAttribute("aria-activedescendant");
  }

  function row(item, index) {
    const line = element("div", { id: `row-${index}`, className: item.isLast ? "row hot" : "row", role: "treeitem", ariaLevel: item.depth + 1, ariaSelected: index === selected },
      element("span", { className: "name" }, item.name),
      item.key && element("i", {}, `key=${item.key}`),
      item.tag && element("span", { className: "tag" }, item.tag),
      item.count > 0 ? element("u", { title: `Rendered ${item.count} times` }, `${item.count}×`) : null);
    line.style.top = `${index * ROW}px`;
    line.style.paddingLeft = `${10 + item.depth * 14}px`;
    return line;
  }

  const itemAt = event => items[Math.floor((event.clientY - space.getBoundingClientRect().top) / ROW)];

  /** Where the keys go: as in other trees, left is the parent and right is the first child. */
  function next(key) {
    switch (key) {
      case "ArrowDown": return selected + 1;
      case "ArrowUp": return selected - 1;
      case "ArrowRight": return items[selected + 1]?.depth > items[selected]?.depth ? selected + 1 : -1;
      case "ArrowLeft": return items.findLastIndex((item, i) => i < selected && item.depth < items[selected].depth);
      case "Home": return 0;
      case "End": return items.length - 1;
    }
  }

  node.addEventListener("scroll", draw);
  new ResizeObserver(draw).observe(node);
  node.addEventListener("click", event => { const item = itemAt(event); if (item) select(item); });
  node.addEventListener("pointermove", event => hover(itemAt(event)));
  node.addEventListener("pointerleave", () => hover(null));
  node.addEventListener("keydown", event => {
    const index = next(event.key);
    if (index === undefined || event.altKey || event.ctrlKey || event.metaKey) return;
    event.preventDefault();
    if (items[index]) select(items[index]);
  });

  return {
    node,
    show(all, id, scrolls) {
      items = all;
      selected = items.findIndex(item => item.id === id);
      space.style.height = `${items.length * ROW}px`;
      if (scrolls) scrollTo(selected);
      draw();
    },
  };

  function scrollTo(index) {
    const top = index * ROW;
    if (top < node.scrollTop) node.scrollTop = top;
    else if (top + ROW > node.scrollTop + node.clientHeight) node.scrollTop = top + ROW - node.clientHeight;
  }
}
