import { test as base, expect } from "@playwright/test";
import { urlOf } from "./apps.mjs";

export { expect };

/** A page with an app in it. A test fails if there's anything in "errors" at its end, so take out what it expects. */
export const test = base.extend({
  errors: [async ({ page }, use) => {
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    page.on("console", message => {
      // .NET's development server asks for this file, whether it's there or not.
      if (!["error", "warning"].includes(message.type()) || message.location().url.endsWith("/hot-reload-settings.json")) return;
      // Firefox says this about the lists of DevTools, which only have elements for what's visible.
      if (message.text().includes("scroll-linked positioning effect")) return;
      // And this about "dotnet watch", when the page is left or loads again.
      if (/dotnet-browser-tools\/connect was interrupted/.test(message.text())) return;
      errors.push(`${message.text()} (${message.location().url})`);
    });
    await use(errors);
    expect(errors).toEqual([]);
  }, { auto: true }],

  /** Opens one of the apps, and waits until it has rendered. */
  open: async ({ page }, use) => use(async (app, path = "") => {
    await page.goto(urlOf(app) + path);
    await expect(page.locator("#app > *").first()).toBeAttached({ timeout: 30_000 });
  }),
});

/** Lets the page read the clipboard. Each browser has its own way, and Firefox gets it from playwright.config.mjs. */
export async function allowClipboard(context, browserName) {
  if (browserName === "firefox") return;
  await context.grantPermissions(browserName === "webkit" ? ["clipboard-read"] : ["clipboard-read", "clipboard-write"]);
}

/** Counts the listeners that Fibra has on an element. Call it before the page is opened. */
export async function countListeners(page, selector) {
  await page.addInitScript(selector => {
    const live = new Set();
    window.liveListeners = () => live.size;
    const add = EventTarget.prototype.addEventListener;
    EventTarget.prototype.addEventListener = function (type, listener, options) {
      if (options?.signal && this.matches?.(selector)) {
        const key = {};
        live.add(key);
        options.signal.addEventListener("abort", () => live.delete(key));
      }
      return add.call(this, type, listener, options);
    };
  }, selector);
  return () => page.evaluate(() => window.liveListeners());
}
