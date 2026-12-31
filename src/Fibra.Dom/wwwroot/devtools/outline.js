import { element } from "./element.js";

/** The frame around the component that the pointer is on. */
export function createOutline(roots) {
  const label = element("span", {});
  const node = element("div", { className: "outline", hidden: true }, label);
  const hide = () => { node.hidden = true; };

  return {
    node,
    hide,
    /** @param component One from .NET, with the ids of its nodes. */
    show(component, root) {
      const bounds = boundsOf(component, root, roots);
      if (!bounds) return hide();
      place(node, bounds);
      label.textContent = component.name;
      // Above the frame there's no room at the top of the window.
      label.className = bounds.top < 24 ? "inside" : "";
      node.hidden = false;
    },
  };
}

/** Where a component is in the window. Null when nothing of it is visible. */
export function boundsOf(component, root, roots) {
  const boxes = (component?.nodes ?? []).map(id => boxOf(roots[root]?.nodes.get(id))).filter(box => box?.width || box?.height);
  if (boxes.length === 0) return null;
  const bounds = { left: Infinity, top: Infinity, right: -Infinity, bottom: -Infinity };
  // Not Math.min(...boxes), which has a limit for the number of arguments.
  for (const { left, top, right, bottom } of boxes) {
    bounds.left = Math.min(bounds.left, left);
    bounds.top = Math.min(bounds.top, top);
    bounds.right = Math.max(bounds.right, right);
    bounds.bottom = Math.max(bounds.bottom, bottom);
  }
  return bounds;
}

export function place(node, { left, top, right, bottom }) {
  Object.assign(node.style, { left: `${left}px`, top: `${top}px`, width: `${right - left}px`, height: `${bottom - top}px` });
}

function boxOf(node) {
  if (!node) return null;
  if (node.nodeType === Node.ELEMENT_NODE) return node.getBoundingClientRect();
  const range = document.createRange();
  range.selectNode(node);
  return range.getBoundingClientRect();
}
