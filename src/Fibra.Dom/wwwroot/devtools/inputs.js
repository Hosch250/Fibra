import { element } from "./element.js";

/**
 * A value that can be changed: a checkbox, a list, or text, which counts once Enter is pressed or the focus leaves.
 * @param text The value as text, or null for null. `choices` has all values, if there are only a few.
 * @param id Tells it from the others, for replaceAround.
 * @param change Gets the new text, and returns what's wrong with it, or "".
 */
export function createInput({ text, choices, label, id, kind, change }) {
  const error = element("p", { className: "error", role: "alert", hidden: true });

  function apply(value) {
    const wrong = change(value);
    input.ariaInvalid = `${Boolean(wrong)}`;
    error.textContent = wrong;
    error.hidden = !wrong;
    return !wrong;
  }

  const isCheckbox = choices?.length === 2 && choices[0] === "true";
  const input = isCheckbox ? createCheckbox(text, apply) : choices ? createList(choices, text, apply) : createText(text, apply);
  Object.assign(input, { ariaLabel: label, className: kind });
  input.dataset.id = id;
  return [input, error];
}

const createCheckbox = (text, apply) =>
  element("input", { type: "checkbox", checked: text === "true", onchange: event => apply(`${event.target.checked}`) });

function createList(choices, text, apply) {
  // An enum can have a value without a name.
  const all = choices.includes(text) ? choices : [text, ...choices];
  return element("select", { onchange: event => apply(event.target.value) }, ...all.map(choice => element("option", { selected: choice === text }, choice)));
}

/** The text that the app has is in defaultValue. */
function createText(text, apply) {
  // An <input> would take out the line breaks.
  const input = element(/[\r\n]/.test(text) ? "textarea" : "input", {
    defaultValue: (text ?? "").replace(/\r\n?/g, "\n"), placeholder: text === null ? "null" : "", spellcheck: false, autocomplete: "off",
  });
  const send = () => { if (apply(input.value)) input.defaultValue = input.value; };
  input.onblur = () => { if (input.value !== input.defaultValue) send(); };
  input.onkeydown = event => {
    if (event.isComposing) return;
    if (event.key === "Escape") input.value = input.defaultValue;
    if (event.key !== "Enter" || event.shiftKey) return;
    event.preventDefault();
    // This is also how null becomes an empty string.
    if (input.value !== input.defaultValue || text === null) send();
  };
  return input;
}

/** Replaces what's in a node, but keeps the focus and what someone is typing there. */
export function replaceAround(node, children) {
  const old = node.getRootNode().activeElement;
  const id = node.contains(old) ? old.dataset.id : undefined;
  if (id) old.onblur = null; // nobody left it
  node.replaceChildren(...children);
  const input = id && [...node.querySelectorAll("[data-id]")].find(input => input.dataset.id === id);
  if (!input) return;
  input.focus({ preventScroll: true });
  if (!isText(old) || !isText(input)) return;
  if (old.value !== old.defaultValue) input.value = old.value;
  input.setSelectionRange(old.selectionStart, old.selectionEnd);
}

const isText = input => typeof input.selectionStart === "number";
