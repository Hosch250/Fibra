// ProseMirror as the content of a JsComponent. TextEditor.csxm is the other side.
import { baseKeymap, toggleMark } from "prosemirror-commands";
import { history, redo, undo } from "prosemirror-history";
import { keymap } from "prosemirror-keymap";
import { DOMParser, DOMSerializer } from "prosemirror-model";
import { schema } from "prosemirror-schema-basic";
import { EditorState } from "prosemirror-state";
import { EditorView } from "prosemirror-view";
import "prosemirror-view/style/prosemirror.css";

const bold = toggleMark(schema.marks.strong);
const italic = toggleMark(schema.marks.em);
const keys = { "Mod-b": bold, "Mod-i": italic, "Mod-z": undo, "Mod-y": redo, "Shift-Mod-z": redo };

export function mount(element, props, host) {
  let isReadOnly = props.isReadOnly;
  const view = new EditorView(element, {
    state: EditorState.create({ doc: parse(props.html), plugins: [history(), keymap(keys), keymap(baseKeymap)] }),
    editable: () => !isReadOnly,
    attributes: { role: "textbox", "aria-multiline": "true", "aria-label": props.label },
    dispatchTransaction(transaction) {
      view.updateState(view.state.apply(transaction));
      host.send("change", describe(view.state));
    },
  });
  host.send("change", describe(view.state));

  const run = command => () => {
    command(view.state, view.dispatch);
    view.focus();
  };
  return {
    // The text isn't replaced: ProseMirror has the newest one, and props that come back from .NET can be behind.
    update(props) {
      isReadOnly = props.isReadOnly;
      view.setProps({});
    },
    unmount: () => view.destroy(),
    commands: { bold: run(bold), italic: run(italic), undo: run(undo), redo: run(redo), getHtml: () => toHtml(view.state.doc) },
  };
}

/** What the toolbar shows. */
function describe(state) {
  return {
    words: state.doc.textBetween(0, state.doc.content.size, " ").split(/\s+/).filter(Boolean).length,
    isBold: hasMark(state, schema.marks.strong),
    isItalic: hasMark(state, schema.marks.em),
    canUndo: undo(state),
    canRedo: redo(state),
  };
}

function hasMark({ selection, storedMarks, doc }, type) {
  if (selection.empty) return !!type.isInSet(storedMarks ?? selection.$from.marks());
  return doc.rangeHasMark(selection.from, selection.to, type);
}

function parse(html) {
  const element = document.createElement("template");
  element.innerHTML = html;
  return DOMParser.fromSchema(schema).parse(element.content);
}

function toHtml(doc) {
  const element = document.createElement("div");
  element.append(DOMSerializer.fromSchema(schema).serializeFragment(doc.content));
  return element.innerHTML;
}
