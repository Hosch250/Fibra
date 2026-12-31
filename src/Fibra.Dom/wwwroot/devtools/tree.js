import { element } from "./element.js";
import { createList } from "./list.js";

/** The tree of components. */
export const createTree = ({ select, hover }) =>
  createList({ name: "tree", label: "Components", role: "tree", itemRole: "treeitem", rowHeight: 22, row, select, hover, next });

function row(item) {
  const line = element("div", { className: item.isLast ? "hot" : "", ariaLevel: item.depth + 1 },
    element("span", { className: "name" }, item.name),
    item.key && element("i", {}, `key=${item.key}`),
    item.tag && element("span", { className: "tag" }, item.tag),
    item.count > 0 ? element("u", { title: `Rendered ${item.count} times` }, `${item.count}×`) : null);
  line.style.paddingLeft = `${10 + item.depth * 14}px`;
  return line;
}

/** As in other trees, left is the parent and right is the first child. */
function next(key, items, selected) {
  switch (key) {
    case "ArrowRight": return items[selected + 1]?.depth > items[selected]?.depth ? selected + 1 : -1;
    case "ArrowLeft": return items.findLastIndex((item, i) => i < selected && item.depth < items[selected].depth);
  }
}
