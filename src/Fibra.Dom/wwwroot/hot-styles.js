// Shows edited .css files without loading the page again. Only hot reload makes the app load this.

const BUNDLE = /\.(styles|bundle\.scp)\.css$/; // of an app, and of a library

const bundles = new Map(); // style sheet -> its parts, one for each .css file, with the number of rules in it
const edits = new Map(); // a file's name in its bundle -> its folder, and its text
let last = Promise.resolve();

/**
 * Replaces the rules of a file, where they are in the bundle, so that the order of the files stays the same.
 * @param folder Where the files of a library are, such as "_content/Acme.Ui". Empty for the app itself.
 */
export function updateStyles(folder, path, css) {
  edits.set(`${folder}/${path.replace(/\.css$/i, "")}`, { folder, css });
  return showEdits();
}

// Rider loads the style sheets again after an edit. They are still those of the last build.
document.addEventListener("load", ({ target }) => { if (target.rel === "stylesheet") showEdits(); }, true);

function showEdits() {
  last = last.then(async () => {
    await moveImports();
    await readBundles();
    for (const [name, { folder, css }] of edits) {
      // A lazy library's code can be there before its styles. Once they have loaded, this runs again.
      if (isLoading(folder)) continue;
      const places = find(name);
      for (const place of places.length ? places : [addFile(name, folder)]) replace(place, place.sheet.href ? css : withFolder(css, folder));
    }
  }).catch(error => console.error("Fibra: changed styles couldn't be shown.", error));
  return last;
}

const pathOf = address => new URL(address, document.baseURI).pathname;
const isOwn = sheet => sheet.href && new URL(sheet.href).origin === location.origin;
const links = () => [...document.querySelectorAll("link[rel=stylesheet]")];
/** The first link for an address. More than one while Rider loads the style sheets again. */
const linkTo = path => links().find(link => pathOf(link.href) === path);

/**
 * An app's bundle imports those of its libraries. Gives each a link of its own in front of the app's, which keeps the order:
 * in Chromium, edits to an imported style sheet don't show anymore once the one that imports it was edited too.
 */
async function moveImports() {
  for (const link of links()) {
    const { sheet } = link;
    // Without its imports, a link that is still loading would never tell that it's done. It's done once the old one is gone.
    if (!sheet || !isOwn(sheet) || linkTo(pathOf(link.href)) !== link) continue;
    const isBundle = rule => rule.styleSheet !== undefined && BUNDLE.test(pathOf(new URL(rule.href, sheet.href)));
    await Promise.all([...sheet.cssRules].filter(isBundle).map(rule => addLink(new URL(rule.href, sheet.href).href, link)));
    // Only now, so that the page never misses them.
    for (let i = sheet.cssRules.length - 1; i >= 0; i--) if (isBundle(sheet.cssRules[i])) sheet.deleteRule(i);
  }
}

function addLink(href, next) {
  // It's there already when Rider has loaded the app's bundle again.
  if (linkTo(pathOf(href))) return null;
  return new Promise(resolve => {
    const link = Object.assign(document.createElement("link"), { rel: "stylesheet", href, onload: resolve });
    link.onerror = () => {
      link.remove(); // or it would count as one that is still loading
      resolve();
    };
    next.before(link);
  });
}

async function readBundles() {
  for (const sheet of bundles.keys()) if (!sheet.ownerNode?.isConnected) bundles.delete(sheet);
  for (const sheet of document.styleSheets)
    if (isOwn(sheet) && !bundles.has(sheet)) bundles.set(sheet, partsOf(await (await fetch(sheet.href)).text()));
}

const isLoading = folder => folder !== "" && links().some(link => !link.sheet && pathOf(link.href).includes(`/${folder}/`));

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

/** For a file that is newer than the bundle. It goes where the next build puts it, which sorts the files by name. */
function addFile(name, folder) {
  const bundle = [...bundles].find(([, parts]) => parts.some(part => part.name.startsWith(`${folder}/`)));
  const [sheet, parts] = bundle ?? [document.head.appendChild(document.createElement("style")).sheet, []];
  bundles.set(sheet, parts);
  let index = parts.findIndex(part => part.name > name);
  if (index < 0) index = parts.length;
  parts.splice(index, 0, { name, count: 0 });
  return { sheet, parts, index };
}

/** Makes addresses count from the library's folder, as in its bundle. Only needed when it had no files, and so no bundle. */
const withFolder = (css, folder) => css.replace(/(url\(\s*["']?)(?![a-z][a-z\d+.-]*:|[/#"'])/gi, `$1${new URL(`${folder}/`, document.baseURI)}`);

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
