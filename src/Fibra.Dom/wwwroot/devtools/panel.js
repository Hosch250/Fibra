// DevTools: a panel in the page that shows its components. InspectorJson.cs describes what .NET sends.

import { createDetails } from "./details.js";
import { element } from "./element.js";
import { createOutline } from "./outline.js";
import { startPicking } from "./picker.js";
import { addResizing } from "./resize.js";
import { settings } from "./settings.js";
import { styles } from "./styles.js";
import { createTree } from "./tree.js";

const MIN_DELAY = 100; // ms between updates, because an app can render on every frame
const MAX_REST = 1000; // ms after a slow update
const NAME = "fibra-devtools";

/**
 * Adds the button that opens the panel.
 * @param roots What host.js has for each root, by id.
 * @param dotnet The [JSExport] methods of Fibra.Dom.
 */
export function createPanel(roots, dotnet) {
  const ask = (method, root, ...args) => JSON.parse(dotnet[method](root, ...args) || "null");
  const outline = createOutline(roots);
  let isOpen = false, restUntil = 0, timer, treeTimer, stopPicking, selected;

  const tree = createTree({ select, hover: item => outline.show(item && ask("DescribePlace", item.root, item.id), item?.root) });
  const details = createDetails();
  const pick = element("button", { ariaPressed: "false", title: "Click something in the page to find its component", onclick: togglePicking }, "Pick in page");
  const close = element("button", { ariaLabel: "Close", title: "Close (Alt+Shift+D)", onclick: toggle }, "✕");
  const grip = element("div", { className: "grip", role: "separator", tabIndex: 0, ariaLabel: "Height of the panel" });
  const panel = element("section", { className: "panel", ariaLabel: "Fibra DevTools", hidden: true },
    grip, element("header", {}, element("b", {}, "Fibra DevTools"), pick, close), tree.node, details.node);
  const open = element("button", { className: "open", title: "Show the components of this page (Alt+Shift+D)", onclick: toggle }, "Fibra DevTools");
  // It would only be in the way of tests that drive the browser. The keys still work there.
  if (navigator.webdriver) open.style.display = "none";

  const setHeight = addResizing(grip, height => {
    panel.style.height = `${height}px`;
    if (isOpen) makeRoom(height);
  });
  addToPage(open, outline.node, panel);
  addEventListener("keydown", event => {
    if (!event.altKey || !event.shiftKey || event.ctrlKey || event.metaKey || event.code !== "KeyD") return;
    event.preventDefault();
    toggle();
  }, { capture: true });
  if (settings.isOpen) toggle();

  function toggle() {
    isOpen = settings.isOpen = !isOpen;
    [panel.hidden, open.hidden] = [!isOpen, isOpen];
    stopPicking?.();
    outline.hide();
    if (isOpen) {
      setHeight();
      refresh();
    } else makeRoom(0);
  }

  function togglePicking() {
    if (stopPicking) return stopPicking();
    pick.ariaPressed = "true";
    stopPicking = startPicking({
      isOwn: event => event.composedPath().some(node => node.localName === NAME),
      hover(node) { const found = find(node); outline.show(found, found?.root); },
      pick(node) { const found = find(node); if (found) select(found); },
      end() {
        stopPicking = null;
        pick.ariaPressed = "false";
        outline.hide();
      },
    });
  }

  /** The component that a node on the page belongs to. */
  function find(node) {
    for (; node; node = node.parentNode ?? node.host) {
      const root = roots.find(root => root?.ids.has(node));
      const found = root && ask("DescribeComponentOf", root.id, root.ids.get(node));
      if (found) return { ...found, root: root.id };
    }
    return null;
  }

  function select({ root, id }) {
    selected = { root, id };
    refresh({ scrolls: true });
  }

  function refresh({ scrolls = false } = {}) {
    refreshTree(scrolls);
    refreshDetails();
  }

  function refreshDetails() {
    clearTimeout(timer);
    timer = undefined;
    details.show(selected && ask("DescribeDetails", selected.root, selected.id));
  }

  function refreshTree(scrolls = false) {
    clearTimeout(treeTimer);
    treeTimer = undefined;
    const start = performance.now();
    const items = roots.flatMap(root => (ask("DescribeTree", root.id) ?? []).map(item => ({ ...item, root: root.id })));
    if (!items.some(item => item.id === selected?.id)) {
      selected = items[0];
      refreshDetails();
    }
    tree.show(items, selected?.id, scrolls);
    // With thousands of components this takes a while, and most of the time has to stay with the app.
    const end = performance.now();
    restUntil = end + Math.min(MAX_REST, 4 * (end - start));
  }

  return {
    /** Called after each commit. */
    update() {
      if (!isOpen) return;
      timer ??= setTimeout(refreshDetails, MIN_DELAY);
      treeTimer ??= setTimeout(refreshTree, Math.max(MIN_DELAY, restUntil - performance.now()));
    },
  };
}

/** The page's own styles don't reach what's inside, and neither do most of its scripts. */
function addToPage(...nodes) {
  const host = document.createElement(NAME);
  const shadow = host.attachShadow({ mode: "closed" });
  // Not a <style>, which a page's Content-Security-Policy can forbid.
  shadow.adoptedStyleSheets = [styles];
  shadow.append(...nodes);
  // Or the app would take a click in the panel for one outside of its open menu, and close that. Keys can be its shortcuts.
  for (const type of ["pointerdown", "pointerup", "mousedown", "mouseup", "click", "dblclick", "focusin", "focusout", "wheel", "keydown", "keyup"])
    host.addEventListener(type, event => event.stopPropagation());
  // Not in the body, which can belong to the app.
  document.documentElement.append(host);
}

/** So that the end of the page can still be scrolled to. */
function makeRoom(height) {
  document.documentElement.style.paddingBottom = height ? `${height}px` : "";
}
