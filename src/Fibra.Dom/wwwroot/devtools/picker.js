// While someone picks a component, the app gets no events from the pointer.
const SWALLOWED = ["pointerdown", "mousedown", "mouseup", "click", "dblclick", "contextmenu", "touchstart", "touchend"];

/**
 * Starts to follow the pointer. Returns what stops it.
 * @param isOwn Whether an event is from the panel.
 * @param end Called once it's over, after a pick too.
 */
export function startPicking({ isOwn, hover, pick, end }) {
  const listeners = new AbortController();
  let isDone = false;
  const listen = (type, handle) => addEventListener(type, event => {
    if (isOwn(event)) return;
    if (type !== "keydown") swallow(event);
    if (!isDone) handle?.(event);
  }, { capture: true, passive: false, signal: listeners.signal });

  function stop() {
    if (isDone) return;
    isDone = true;
    // The browser still sends the click that belongs to the pick.
    setTimeout(() => listeners.abort(), 100);
    end();
  }

  for (const type of SWALLOWED) listen(type);
  listen("pointermove", event => hover(targetOf(event)));
  // A disabled button gets no click, but this.
  listen("pointerup", event => {
    const target = targetOf(event);
    stop();
    pick(target);
  });
  addEventListener("keydown", event => {
    if (event.key !== "Escape" || isDone) return;
    swallow(event);
    stop();
  }, { capture: true, signal: listeners.signal });
  return stop;
}

/** The innermost one, also inside the shadow root of a custom element. */
const targetOf = event => event.composedPath()[0];

function swallow(event) {
  event.preventDefault();
  event.stopImmediatePropagation();
}
