import { allowClipboard, expect, test } from "./fixture.mjs";

test.beforeEach(({ open }) => open("app"));

test("Copies several formats, and reads them again", async ({ page, context, browserName }) => {
  test.skip(browserName === "webkit", "Playwright's WebKit doesn't let a page copy HTML, also without Fibra.");
  await allowClipboard(context, browserName);
  await page.click("#copy");
  await expect(page.locator("#clipboard")).toHaveText("Copied");
  await page.click("#paste");
  // "é" has two bytes in UTF-8.
  await expect(page.locator("#clipboard")).toHaveText(/^text\/\w+ text\/\w+, True, 195 169$/);
});

test("Selects a range of the page", async ({ page }) => {
  await page.click("#select");
  // The text has a rectangle for each of its two parts, and one more for the <b>.
  await expect(page.locator("#clipboard")).toHaveText(/^Some text, Some text, [23], True$/);
});
