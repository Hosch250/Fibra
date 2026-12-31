import { element } from "./element.js";
import { createInput, replaceAround } from "./inputs.js";

const LISTS = { value: "Value", props: "Props", hooks: "Hooks", contexts: "Contexts" };

/**
 * What there is to know about the selected component.
 * @param linkTo Makes the link to its code.
 * @param change Sets one of the "props" or "hooks", and returns what's wrong with the text, or "".
 */
export function createDetails({ linkTo, change }) {
  const node = element("div", { className: "details", tabIndex: 0, role: "region", ariaLabel: "Selected component" });
  let last;

  return {
    node,
    show(component) {
      // Text that someone is selecting stays selected as long as nothing changes.
      const text = JSON.stringify(component);
      if (text === last) return;
      last = text;
      replaceAround(node, component ? describe(component, { linkTo, change }) : ["Nothing has rendered."]);
    },
    /** For when it has to be written again: links go elsewhere now, or an input has text that .NET writes in another way. */
    forget() { last = undefined; },
  };
}

function describe(component, { linkTo, change }) {
  return [
    element("h1", {}, component.name),
    ...(component.place ? [linkTo(component.place)] : []),
    ...(component.changes ? cause(component) : []),
    ...Object.entries(LISTS).filter(([list]) => component[list]?.length).flatMap(([list, title]) => [
      element("h2", {}, title),
      ...(list === "props" && component.hasChangedProps ? [element("p", { className: "tip" }, "Changed here. They get their old values back when the component above renders.")] : []),
      element("dl", {}, ...component[list].flatMap((item, index) => row(item, { id: `${component.id} ${list} ${index}`, change: text => change(list, item.name, index, text) }))),
    ]),
  ];
}

function cause({ changes, isUnneeded }) {
  return [
    element("h2", {}, "Why it rendered last"),
    element("ul", { className: "why" }, ...changes.map(({ text, before, after }) => element("li", {}, text, before && element("p", {}, value(before), " → ", value(after))))),
    ...(isUnneeded ? [element("p", { className: "tip" }, "This render wasn't needed. With [Memo] on the component, Fibra would have skipped it.")] : []),
  ];
}

const row = ({ name, note, value: shown, editor }, { id, change }) => [
  element("dt", {}, name || note),
  element("dd", {}, ...(editor ? createInput({ ...editor, label: name || note, id, kind: shown.kind, change }) : [value(shown)]), name && note ? element("small", {}, note) : null),
];

const value = ({ text, kind }) => element("span", { className: kind }, text);

/** A change as plain text. */
export const textOf = ({ text, before, after }) => (before ? `${text} ${before.text} → ${after.text}` : text);
