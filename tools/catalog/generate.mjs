// Regenerates src/Fibra.Html/Generated and src/Fibra.Browser/Generated: npm ci && npm run generate
import { generateBrowser } from "./browser.mjs";
import { Output } from "./csharp.mjs";
import { generateHtml } from "./html.mjs";
import { generateStyle } from "./style.mjs";
import { cssTypings, domTypings, reactDomTables, reactTypings } from "./typings.mjs";

const tables = reactDomTables();
const dom = domTypings();
const html = new Output("../../src/Fibra.Html/Generated");
generateHtml(reactTypings(), tables, dom, html);
generateStyle(cssTypings(), tables, dom, html);
generateBrowser(dom, new Output("../../src/Fibra.Browser/Generated"));
