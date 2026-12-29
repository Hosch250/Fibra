// Shows edited .css files without loading the page again. Only "dotnet watch" makes the app load this.

const bundles = new Map(); // style sheet -> its parts, one for each .css file, with the number of rules in it
let last = Promise.resolve();

/** Replaces the rules of a file, where they are in the bundle, so that the order of the files stays the same. */
export function updateStyles(assembly, path, css) {
  last = last.then(async () => {
    await readBundles(document.styleSheets);
    const name = path.replace(/\.css$/i, "");
    replace(find(`_content/${assembly}/${name}`) ?? find(`/${name}`) ?? addFile(assembly, name), css);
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

function find(name) {
  for (const [sheet, parts] of bundles) {
    const index = parts.findIndex(part => part.name === name);
    if (index >= 0) return { sheet, parts, index };
  }
}

/** For a file that is newer than the bundle. */
function addFile(assembly, name) {
  const { sheet } = document.head.appendChild(document.createElement("style"));
  bundles.set(sheet, [{ name: `_content/${assembly}/${name}`, count: 0 }]);
  return find(`_content/${assembly}/${name}`);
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
