// Shows edited .css files without loading the page again. Only hot reload makes the app load this.

const bundles = new Map(); // style sheet -> its parts, one for each .css file, with the number of rules in it
const edits = new Map(); // a file's name in the bundle of another project -> its name in the own bundle, and its text
let last = Promise.resolve();

/** Replaces the rules of a file, where they are in the bundle, so that the order of the files stays the same. */
export function updateStyles(assembly, path, css) {
  const name = path.replace(/\.css$/i, "");
  edits.set(`_content/${assembly}/${name}`, { ownName: `/${name}`, css });
  return showEdits();
}

// Rider loads the style sheets again after an edit. They are still those of the last build.
document.addEventListener("load", ({ target }) => { if (target.rel === "stylesheet") showEdits(); }, true);

function showEdits() {
  last = last.then(async () => {
    await readBundles(document.styleSheets);
    for (const [name, { ownName, css }] of edits) {
      let places = find(name);
      if (!places.length) places = find(ownName);
      if (!places.length) places = [addFile(name)];
      for (const place of places) replace(place, css);
    }
  }).catch(error => console.error("Fibra: changed styles couldn't be shown.", error));
  return last;
}

/** Also those that a style sheet imports, as an app's does with those of its libraries. */
async function readBundles(sheets) {
  for (const sheet of sheets) {
    if (!sheet.href || new URL(sheet.href).origin !== location.origin) continue;
    if (!bundles.has(sheet)) bundles.set(sheet, partsOf(await (await fetch(sheet.href)).text()));
    await readBundles([...sheet.cssRules].map(rule => rule.styleSheet).filter(imported => imported));
  }
}

/** The .NET SDK writes a comment with the name before each file. */
function partsOf(text) {
  const [, ...pieces] = text.split(/^\/\* (.*)\.rz\.scp\.css \*\/\r?$/m);
  const parts = [];
  for (let i = 0; i < pieces.length; i += 2) parts.push({ name: pieces[i], count: parse(pieces[i + 1]).length });
  return parts;
}

/** More than one while a style sheet is loading again: the old one stays until then. */
function find(name) {
  return [...bundles].flatMap(([sheet, parts]) => parts.flatMap((part, index) => part.name === name ? [{ sheet, parts, index }] : []));
}

/** For a file that is newer than the bundle. */
function addFile(name) {
  const { sheet } = document.head.appendChild(document.createElement("style"));
  const parts = [{ name, count: 0 }];
  bundles.set(sheet, parts);
  return { sheet, parts, index: 0 };
}

function replace({ sheet, parts, index }, css) {
  // From the end, because a bundle can start with imports.
  const start = sheet.cssRules.length - parts.slice(index).reduce((sum, part) => sum + part.count, 0);
  for (let i = 0; i < parts[index].count; i++) sheet.deleteRule(start);
  const rules = parse(css);
  rules.forEach((rule, i) => sheet.insertRule(rule.cssText, start + i));
  parts[index].count = rules.length;
}

function parse(css) {
  const sheet = new CSSStyleSheet();
  sheet.replaceSync(css);
  return [...sheet.cssRules];
}
