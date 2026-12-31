// What the panel remembers between visits.

const KEY = "fibra-devtools";

function read() {
  // Storage can be forbidden, or have something else in it.
  try { return JSON.parse(localStorage.getItem(KEY)) ?? {}; }
  catch { return {}; }
}

export const settings = new Proxy(read(), {
  set(values, name, value) {
    values[name] = value;
    try { localStorage.setItem(KEY, JSON.stringify(values)); }
    catch { /* Then it's only for this visit. */ }
    return true;
  },
});
