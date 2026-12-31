import { element } from "./element.js";

/** The frame around a component on the page. */
export function createOutline(roots) {
  const label = element("span", {});
  const node = element("div", { className: "outline", hidden: true }, label);
  const hide = () => { node.hidden = true; };

  return {
    node,
    hide,
    /** @param place A component from .NET, with the ids of its nodes. */
    show(place, root) {
      const boxes = (place?.nodes ?? []).map(id => boxOf(roots[root]?.nodes.get(id))).filter(box => box?.width || box?.height);
      if (boxes.length === 0) return hide();
      const [left, top] = [Math.min(...boxes.map(box => box.left)), Math.min(...boxes.map(box => box.top))];
      const [right, bottom] = [Math.max(...boxes.map(box => box.right)), Math.max(...boxes.map(box => box.bottom))];
      Object.assign(node.style, { left: `${left}px`, top: `${top}px`, width: `${right - left}px`, height: `${bottom - top}px` });
      label.textContent = place.name;
      // Above the frame there's no room at the top of the window.
      label.className = top < 24 ? "inside" : "";
      node.hidden = false;
    },
  };
}

function boxOf(node) {
  if (!node) return null;
  if (node.nodeType === Node.ELEMENT_NODE) return node.getBoundingClientRect();
  const range = document.createRange();
  range.selectNode(node);
  return range.getBoundingClientRect();
}
