// DevTools: a panel in the page that shows its components. InspectorJson.cs and RecordingJson.cs describe what .NET sends.

import { createComponents } from "./components.js";
import { createEditors } from "./editors.js";
import { element } from "./element.js";
import { createHighlights } from "./highlights.js";
import { createOutline } from "./outline.js";
import { startPicking } from "./picker.js";
import { createRenders } from "./renders.js";
import { addResizing } from "./resize.js";
import { settings } from "./settings.js";
import { styles } from "./styles.js";

const NAME = "fibra-devtools";

/**
 * Adds the button that opens the panel.
 * @param roots What host.js has for each root, by id.
 * @param dotnet The [JSExport] methods of Fibra.Dom.
 * @param editor The one that the app was built in, and `solution` the path of its solution. Both can be missing.
 * @param isRecording Whether .NET records since the first render.
 * @param recordFromStart Loads the page again with such a recording.
 */
export function createPanel(roots, dotnet, { editor, solution, isRecording, recordFromStart }) {
  const ask = (method, ...args) => JSON.parse(dotnet[method](...args) || "null");
  const send = (method, ...args) => dotnet[method](...args);
  const outline = createOutline(roots);
  const highlights = createHighlights({ roots, ask });
  const hover = item => outline.show(item && ask("DescribePlace", item.root, item.id), item?.root);
  const editors = createEditors({ editor, solution, onChange: () => components.updateLinks() });
  const components = createComponents({ roots, ask, send, hover, linkTo: editors.linkTo });
  const renders = createRenders({ ask, hover, openComponent });
  let isOpen = false, tab = components, stopPicking;

  const button = (text, title, onclick) => element("button", { ariaPressed: "false", title, onclick }, text);
  const tabs = new Map([
    [components, button("Components", "The components of this page", () => showTab(components))],
    [renders, button("Renders", "What rendered, why, and how long it took", () => showTab(renders))],
  ]);
  const record = button("Record", "List each update of the page in Renders", toggleRecording);
  const reload = element("button", { title: "Load the page again, and record from its first render", onclick: recordFromStart }, "Reload and record");
  const highlight = button("Highlight renders", "Flash the components that render, while this panel is open", toggleHighlights);
  const pick = button("Pick in page", "Click something in the page to find its component", togglePicking);
  const close = element("button", { ariaLabel: "Close", title: "Close (Alt+Shift+D)", onclick: toggle }, "✕");
  const grip = element("div", { className: "grip", role: "separator", tabIndex: 0, ariaLabel: "Height of the panel" });
  const panel = element("section", { className: "panel", ariaLabel: "Fibra DevTools", hidden: true },
    grip, element("header", {}, element("b", {}, "Fibra DevTools"), ...tabs.values(), element("i", {}), editors.node, record, reload, highlight, pick, close),
    ...components.nodes, ...renders.nodes);
  const open = element("button", { className: "open", title: "Show the components of this page (Alt+Shift+D)", onclick: toggle }, "Fibra DevTools");
  // It would only be in the way of tests that drive the browser. The keys still work there.
  if (navigator.webdriver) open.style.display = "none";

  const setHeight = addResizing(grip, height => {
    panel.style.height = `${height}px`;
    if (isOpen) makeRoom(height);
  });
  addToPage(open, highlights.node, outline.node, panel);
  addEventListener("keydown", event => {
    if (!event.altKey || !event.shiftKey || event.ctrlKey || event.metaKey || event.code !== "KeyD") return;
    event.preventDefault();
    toggle();
  }, { capture: true });
  highlight.ariaPressed = `${Boolean(settings.highlights)}`;
  showTab(components);
  if (isRecording) showRecording({ isRunning: true });
  if (settings.isOpen) toggle();

  function toggle() {
    isOpen = settings.isOpen = !isOpen;
    [panel.hidden, open.hidden] = [!isOpen, isOpen];
    stopPicking?.();
    outline.hide();
    highlights.turn(isOpen && Boolean(settings.highlights));
    if (isOpen) {
      setHeight();
      tab.show();
    } else makeRoom(0);
  }

  function showTab(next) {
    tab = next;
    outline.hide();
    for (const [other, button] of tabs) {
      button.ariaPressed = `${other === tab}`;
      for (const node of other.nodes) node.hidden = other !== tab;
    }
    if (isOpen) tab.show();
  }

  function openComponent(component) {
    showTab(components);
    components.select(component);
  }

  /** It goes on while the panel is closed, so that the whole page can be used. */
  function toggleRecording() {
    isRecording = !isRecording;
    showRecording();
  }

  function showRecording(options) {
    record.ariaPressed = `${isRecording}`;
    record.textContent = isRecording ? "Stop recording" : "Record";
    open.textContent = isRecording ? "Fibra DevTools (recording)" : "Fibra DevTools";
    showTab(renders);
    renders.record(isRecording, options);
  }

  function toggleHighlights() {
    settings.highlights = !settings.highlights;
    highlight.ariaPressed = `${settings.highlights}`;
    highlights.turn(settings.highlights);
  }

  function togglePicking() {
    if (stopPicking) return stopPicking();
    pick.ariaPressed = "true";
    stopPicking = startPicking({
      isOwn: event => event.composedPath().some(node => node.localName === NAME),
      hover(node) { const found = find(node); outline.show(found, found?.root); },
      pick(node) { const found = find(node); if (found) openComponent(found); },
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

  return {
    /** Called after each commit. */
    update() {
      if (!isOpen) return;
      tab.update();
      highlights.update();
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
