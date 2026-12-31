const MIN_DELAY = 100; // ms, because an app can render on every frame
const MAX_REST = 1000; // ms after a slow run

/** Runs something again and again, but leaves most of the time to the app when it takes long. */
export function throttle(run) {
  let timer, restUntil = 0;

  function now(...args) {
    clearTimeout(timer);
    timer = undefined;
    const start = performance.now();
    run(...args);
    const end = performance.now();
    restUntil = end + Math.min(MAX_REST, 4 * (end - start));
  }

  return {
    now,
    soon() { timer ??= setTimeout(now, Math.max(MIN_DELAY, restUntil - performance.now())); },
  };
}
