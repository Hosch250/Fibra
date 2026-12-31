// XML comments for the generated C#. Only names and links: the text on MDN has a license of its own.
import ts from "typescript";

export const mdn = "https://developer.mozilla.org/docs/Web/";
export const code = text => `<c>${text.replaceAll("&", "&amp;").replaceAll("<", "&lt;")}</c>`;
export const summary = (text, url) => `/// <summary>${text}${url ? ` (<see href="${url}">MDN</see>)` : ""}.</summary>`;

/** The page on MDN that TypeScript's comment links to. */
export function linkOf(symbol, checker) {
  const text = ts.displayPartsToString(symbol?.getDocumentationComment(checker) ?? []);
  return /\[MDN Reference\]\((https:\/\/[^)\s]+)\)/.exec(text)?.[1];
}

/** Finds the MDN page of a member of an interface in lib.dom.d.ts. */
export function linksIn({ checker, find }, interfaceName) {
  const type = checker.getDeclaredTypeOfSymbol(find(interfaceName));
  return name => linkOf(checker.getPropertyOfType(type, name), checker);
}

const headings = /^h[1-6]$/;
const withoutPage = new Set(["keygen", "menuitem"]); // Browsers don't have them anymore, and MDN neither.
export const elementLink = (tag, isSvg) => withoutPage.has(tag) ? undefined : isSvg
  ? `${mdn}SVG/Reference/Element/${tag}`
  : `${mdn}HTML/Reference/Elements/${headings.test(tag) ? "Heading_Elements" : tag}`;
