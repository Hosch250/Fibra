import { element } from "./element.js";

const LISTS = { value: "Value", props: "Props", hooks: "Hooks", contexts: "Contexts" };

/**
 * What there is to know about the selected component.
 * @param linkTo Makes the link to its code.
 */
export function createDetails({ linkTo }) {
  const node = element("div", { className: "details", tabIndex: 0, role: "region", ariaLabel: "Selected component" });
  let last;

  return {
    node,
    show(component) {
      // Text that someone is selecting stays selected as long as nothing changes.
      const text = JSON.stringify(component);
      if (text === last) return;
      last = text;
      node.replaceChildren(...(component ? describe(component, linkTo) : ["Nothing has rendered."]));
    },
    /** For when links go elsewhere now. */
    forget() { last = undefined; },
  };
}

function describe(component, linkTo) {
  return [
    element("h1", {}, component.name),
    ...(component.place ? [linkTo(component.place)] : []),
    ...(component.changes ? cause(component) : []),
    ...Object.entries(LISTS).flatMap(([list, title]) => (component[list]?.length ? [element("h2", {}, title), values(component[list])] : [])),
  ];
}

function cause({ changes, isUnneeded }) {
  return [
    element("h2", {}, "Why it rendered last"),
    element("ul", { className: "why" }, ...changes.map(({ text, before, after }) => element("li", {}, text, before && element("p", {}, value(before), " → ", value(after))))),
    ...(isUnneeded ? [element("p", { className: "tip" }, "This render wasn't needed. With [Memo] on the component, Fibra would have skipped it.")] : []),
  ];
}

const values = list => element("dl", {}, ...list.flatMap(({ name, note, value: shown }) => [
  element("dt", {}, name || note),
  element("dd", {}, value(shown), name && note ? element("small", {}, note) : null),
]));

const value = ({ text, kind }) => element("span", { className: kind }, text);

/** A change as plain text. */
export const textOf = ({ text, before, after }) => (before ? `${text} ${before.text} → ${after.text}` : text);
