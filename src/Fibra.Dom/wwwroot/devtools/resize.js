import { settings } from "./settings.js";

const MIN = 120, STEP = 24;

/** Lets the pointer and the arrow keys change the panel's height. Returns what applies the one from the last visit. */
export function addResizing(grip, apply) {
  let height = settings.height ?? 320;
  function set(next = height) {
    height = Math.round(Math.max(MIN, Math.min(next, innerHeight * 0.85)));
    apply(height);
  }
  const save = () => { settings.height = height; };

  grip.addEventListener("pointerdown", event => {
    grip.setPointerCapture(event.pointerId);
    event.preventDefault();
  });
  grip.addEventListener("pointermove", event => {
    if (grip.hasPointerCapture(event.pointerId)) set(innerHeight - event.clientY);
  });
  grip.addEventListener("pointerup", save);
  grip.addEventListener("keydown", event => {
    const change = { ArrowUp: STEP, ArrowDown: -STEP }[event.key];
    if (!change) return;
    event.preventDefault();
    set(height + change);
    save();
  });
  return set;
}
