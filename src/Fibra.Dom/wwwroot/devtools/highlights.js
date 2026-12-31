import { element } from "./element.js";
import { boundsOf, place } from "./outline.js";

const MAX_LABELS = 15; // more would cover each other

/** Flashes a frame around each component that renders. */
export function createHighlights({ roots, ask }) {
  const node = element("div", { className: "highlights" });
  const shown = new Map(); // the component's id -> its frame, while that's visible
  let isOn = false, frame;

  function draw() {
    frame = undefined;
    if (!isOn) return;
    // All are measured first, because adding a frame would make the browser lay out the page again for each.
    const renders = roots.flatMap(root => (ask("DescribeHighlights", root.id) ?? []).map(item => ({ ...item, bounds: boundsOf(item, root.id, roots) })));
    const visible = renders.filter(({ bounds }) => bounds && bounds.bottom > 0 && bounds.top < innerHeight);
    const boxes = visible.map(flash);
    if (visible.length <= MAX_LABELS) addLabels(visible, boxes);
  }

  function flash({ id, count, bounds }) {
    const last = shown.get(id);
    last?.remove();
    const box = element("div", { className: "highlight" });
    box.count = count + (last?.count ?? 0);
    place(box, bounds);
    shown.set(id, box);
    node.append(box);
    box.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 900, easing: "ease-in" }).onfinish = () => {
      box.remove();
      if (shown.get(id) === box) shown.delete(id);
    };
    return box;
  }

  /** Components that start in the same corner share a label, or the inner one's would cover the other. */
  function addLabels(items, boxes) {
    const labels = new Map(); // the corner -> the label's text and the innermost frame
    for (const [i, { name, bounds }] of items.entries()) {
      const corner = `${Math.round(bounds.left)} ${Math.round(bounds.top)}`;
      const names = [...(labels.get(corner)?.names ?? []), boxes[i].count > 1 ? `${name} ${boxes[i].count}×` : name];
      labels.set(corner, { names, box: boxes[i], isInside: bounds.top < 24 });
    }
    for (const { names, box, isInside } of labels.values()) box.append(element("span", { className: isInside ? "inside" : "" }, names.join(" › ")));
  }

  return {
    node,
    turn(on) {
      if (on === isOn) return;
      isOn = on;
      ask("HighlightRenders", on);
    },
    /** Called after each commit. */
    update() {
      if (isOn) frame ??= requestAnimationFrame(draw);
    },
  };
}
