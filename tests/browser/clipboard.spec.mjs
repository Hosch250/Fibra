import { expect, test } from "./fixture.mjs";

test.beforeEach(({ open }) => open("app"));

test("Copies several formats, and reads them again", async ({ page, context }) => {
  await context.grantPermissions(["clipboard-read", "clipboard-write"]);
  await page.click("#copy");
  // "é" has two bytes in UTF-8.
  await expect(page.locator("#clipboard")).toHaveText(/^text\/\w+ text\/\w+, True, 195 169$/);
});

test("Selects a range of the page", async ({ page }) => {
  await page.click("#select");
  // The text has a rectangle for each of its two parts, and one more for the <b>.
  await expect(page.locator("#clipboard")).toHaveText(/^Some text, Some text, [23], True$/);
});
