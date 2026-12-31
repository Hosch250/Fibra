import { element } from "./element.js";
import { settings } from "./settings.js";

/** Visual Studio has no links that open a file, so there the path has to do. */
const COPY = "copy";
const CHOICES = { vscode: "Open files in VS Code", rider: "Open files in Rider", [COPY]: "Copy paths of files" };

/**
 * Links to the files of components, and the list to choose their editor from.
 * @param editor The one that the app was built in, if it's known.
 * @param solution The path of the solution, if one was built.
 * @param onChange Called when someone chooses another editor.
 */
export function createEditors({ editor, solution, onChange }) {
  const chosen = () => [settings.editor, editor].find(name => name in CHOICES) ?? COPY;
  const node = element("select", { ariaLabel: "Files of components", title: "What a click on a component's file does" },
    ...Object.entries(CHOICES).map(([value, text]) => element("option", { value }, text)));
  node.value = chosen();
  node.addEventListener("change", () => {
    settings.editor = node.value;
    onChange();
  });

  return {
    node,
    /** What to click to get to a component's code. */
    linkTo({ path, line }) {
      const text = `${path.split(/[\\/]/).at(-1)}:${line}`;
      const href = linkFor(chosen(), path, line, solution);
      return href ? element("a", { href, title: path }, text) : element("button", { title: `Copy ${path}`, onclick: event => copy(event.target, path, text) }, text);
    },
  };
}

function linkFor(editor, path, line, solution) {
  if (editor === "vscode") return `vscode://file/${encode(path.replaceAll("\\", "/").replace(/^\//, ""))}:${line}`;
  const fromSolution = editor === "rider" && solution && relativePath(solution, path);
  if (!fromSolution) return null;
  const name = solution.split(/[\\/]/).at(-1).replace(/\.\w+$/, "");
  // Rider counts lines from 0, and doesn't take a full path on Windows.
  return `jetbrains://rider/navigate/reference?project=${encodeURIComponent(name)}&path=${encodeURIComponent(fromSolution)}:${line - 1}`;
}

const encode = path => encodeURI(path).replace(/[?#]/g, encodeURIComponent);

/** From the folder of one file to another file, or null when they are on different drives. */
function relativePath(from, to) {
  const [folder, target] = [from.split(/[\\/]/).slice(0, -1), to.split(/[\\/]/)];
  let shared = 0;
  // Tools don't agree on the case of a drive.
  while (shared < folder.length && folder[shared].toLowerCase() === target[shared]?.toLowerCase()) shared++;
  return shared ? [...folder.slice(shared).fill(".."), ...target.slice(shared)].join("/") : null;
}

/** @param text What the button says again after a moment. */
async function copy(button, path, text) {
  try {
    await navigator.clipboard.writeText(path);
    button.textContent = "Copied the path";
    setTimeout(() => { button.textContent = text; }, 1500);
  } catch {
    button.replaceWith(path); // Without a clipboard, as on a page without HTTPS, it can be selected.
  }
}
