// The browser side of Fibra.Dom: connects it to a .NET runtime and keeps the page's roots.

import { browserImports } from "./browser.js";
import { applyCommit } from "./commit.js";
import { componentImports } from "./components.js";
import { listen } from "./events.js";
import { createLazyLoader } from "./lazy.js";

const roots = [];
let dotnetDom; // the [JSExport] methods of Fibra.Dom
let devTools; // a promise of the panel, in development
let hotStyles; // a promise of hot-styles.js, once a style sheet has been edited

// The browser handles input and paints between messages. Timers would do that too, but they wait for 4 ms each.
const transitionChannel = new MessageChannel();
const waitingTransitions = [];
transitionChannel.port1.onmessage = () => dotnetDom.ContinueTransition(waitingTransitions.shift());

/** Connects Fibra.Dom to a created .NET runtime. Call it before runMain. */
export async function connect(runtime) {
  runtime.setModuleImports("fibra-browser", browserImports);
  runtime.setModuleImports("fibra-components", componentImports);
  runtime.setModuleImports("fibra-dom", {
    createRoot: (id, selector) => { roots[id] = new Root(id, selector); },
    releaseRoot(id) {
      roots[id].release();
      delete roots[id];
      updateDevTools();
    },
    startDevTools(editor, solution) {
      if (devTools) return false;
      const isRecording = takeRecordFlag();
      devTools = import("./devtools/panel.js").then(module => module.createPanel(roots, dotnetDom, { editor, solution, isRecording, recordFromStart }));
      devTools.catch(error => console.debug("Fibra: DevTools aren't available.", error));
      return isRecording;
    },
    updateDevTools,
    commit: (root, memory) => roots[root].commit(memory.slice()), // copies out of WebAssembly memory
    scheduleFlush: root => queueMicrotask(() => dotnetDom.Flush(root)),
    // A task queued just before a frame runs right after that frame is painted. In a hidden tab there are no frames.
    scheduleEffects(root) {
      const run = () => setTimeout(() => dotnetDom.Flush(root));
      if (document.hidden) run();
      else requestAnimationFrame(run);
    },
    scheduleTransition(root) {
      waitingTransitions.push(root);
      transitionChannel.port2.postMessage(null);
    },
    registerContainer: (root, id, element) => { roots[root].nodes.set(id, element); },
    getNode: (root, id) => roots[root]?.nodes.get(id),
    getId: (root, element) => roots[root]?.idAt(element) ?? 0,
    loadAssembly: createLazyLoader(runtime),
    // One promise for all, because those of several imports can end in any order. The last text of a file has to win.
    updateStyles: (...file) => (hotStyles ??= import("./hot-styles.js")).then(module => module.updateStyles(...file)),
  });
  dotnetDom = (await runtime.getAssemblyExports("Fibra.Dom")).Fibra.Dom;
  dotnetDom.Start(navigator.language, runtime.getConfig().applicationEnvironment);
  await prepareHotReload(runtime);
}

/**
 * After "dotnet watch" has changed the code of the running app, its script reloads the page, except when it sees Blazor.
 * That would lose the state, and HotReload.cs has shown the changes by then.
 */
async function prepareHotReload(runtime) {
  if (globalThis.__DOTNET_WATCH_HOT_RELOAD_AGENT?.applyHotReloadDeltas) globalThis.Blazor ??= {};
  else if (document.querySelector("script[src*='aspnetcore-browser-refresh']")) await (await import("./hot-reload.js")).startAgent(runtime);
}

const RECORD_FLAG = "fibra-devtools-record";

function recordFromStart() {
  sessionStorage.setItem(RECORD_FLAG, "true");
  location.reload();
}

/** Only for one load of the page. Not in the panel's own files, which load too late for the first render. */
function takeRecordFlag() {
  try {
    const isSet = sessionStorage.getItem(RECORD_FLAG) !== null;
    sessionStorage.removeItem(RECORD_FLAG);
    return isSet;
  } catch { return false; } // Storage can be forbidden.
}

function updateDevTools() {
  devTools?.then(panel => panel.update(), () => { /* said when it failed */ });
}

class Root {
  nodes = new Map(); // id -> DOM node; 0 is the container
  idKey = Symbol("fibra.id"); // where a DOM node has its id. Much faster to fill than a WeakMap
  listeners = new Map(); // container id -> what ends its listeners
  isCommitting = false;
  focusIds = [];

  constructor(id, selector) {
    this.id = id;
    const container = document.querySelector(selector);
    if (!container) throw new Error(`Fibra: no element matches "${selector}".`);
    if (roots.some(root => root.nodes.get(0) === container))
      console.error(`Fibra warning: "${selector}" already has a root. Unmount that one first, or call Render on it again.`);
    container.replaceChildren();
    this.nodes.set(0, container);
  }

  add(id, node) {
    this.nodes.set(id, node);
    node[this.idKey] = id;
  }

  commit(bytes) {
    // Removing a focused element or changing a value raises events that the user didn't cause.
    this.isCommitting = true;
    try { applyCommit(this, bytes); }
    finally { this.isCommitting = false; }
    for (const id of this.focusIds.splice(0)) this.nodes.get(id)?.focus();
  }

  focusLater(id) { this.focusIds.push(id); }

  listen(id, type) {
    if (!this.listeners.has(id)) this.listeners.set(id, new AbortController());
    listen(this, this.nodes.get(id), type, this.listeners.get(id).signal);
  }

  release() {
    for (const listeners of this.listeners.values()) listeners.abort();
  }

  /** The target of a portal stays on the page, so the portal's listeners have to go. */
  forget(id) {
    this.nodes.delete(id);
    this.listeners.get(id)?.abort();
    this.listeners.delete(id);
  }

  /** The id of a node that this root rendered, or undefined. A container has none. */
  idAt(node) { return node[this.idKey]; }

  /** The id of the closest element that this root rendered, or 0. */
  idOf(node) {
    for (; node; node = node.parentNode) {
      const id = this.idAt(node);
      if (id && node.nodeType === Node.ELEMENT_NODE) return id;
    }
    return 0;
  }

  dispatch(id, type, event) {
    if (!this.isCommitting) dotnetDom.Dispatch(this.id, id, type, event);
  }

  dispatchEnterLeave(kind, from, to, event) {
    if (!this.isCommitting && from !== to) dotnetDom.DispatchEnterLeave(this.id, kind, from, to, event);
  }
}
