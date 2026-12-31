import { createDetails } from "./details.js";
import { throttle } from "./throttle.js";
import { createTree } from "./tree.js";

/** The tab with the tree of components, and what there is to know about the selected one. */
export function createComponents({ roots, ask, send, hover, linkTo }) {
  const tree = createTree({ select, hover });
  const details = createDetails({ linkTo, change });
  let selected;

  // Not one after the other, because the tree of a large app takes a while and the details don't.
  const refreshDetails = throttle(() => details.show(selected && ask("DescribeDetails", selected.root, selected.id)));
  const refreshTree = throttle(({ scrolls } = {}) => {
    const items = roots.flatMap(root => (ask("DescribeTree", root.id) ?? []).map(item => ({ ...item, root: root.id })));
    let index = items.findIndex(item => item.id === selected?.id);
    if (index < 0) {
      selected = items[0];
      index = items.length ? 0 : -1;
      refreshDetails.now();
    }
    tree.show(items, index, { scrolls });
  });

  function select({ root, id }) {
    selected = { root, id };
    refreshTree.now({ scrolls: true });
    refreshDetails.now();
  }

  function change(list, name, index, text) {
    const wrong = list === "props" ? send("SetProp", selected.root, selected.id, name, text) : send("SetState", selected.root, selected.id, index, text);
    if (!wrong) {
      details.forget();
      refreshDetails.soon();
    }
    return wrong;
  }

  return {
    nodes: [tree.node, details.node],
    select,
    show() {
      refreshTree.now();
      refreshDetails.now();
    },
    update() {
      refreshDetails.soon();
      refreshTree.soon();
    },
    updateLinks() {
      details.forget();
      refreshDetails.now();
    },
  };
}
