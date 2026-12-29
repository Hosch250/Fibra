import { expect, test } from "./fixture.mjs";

test.beforeEach(({ open }) => open("app"));

const text = page => page.locator("#widget p");

test("A module gets props with bytes, now and when they change", async ({ page }) => {
  await page.click("#show-widget");
  await expect(text(page)).toHaveText("first Uint8Array 1 200");
  await page.click("#rename-widget");
  await expect(text(page)).toHaveText("second Uint8Array 1 200");
  expect(await page.evaluate(() => window.widgets)).toBe(1);
});

test("Events and commands carry values and bytes", async ({ page }) => {
  await page.click("#show-widget");
  // Waits for the module, which hasn't mounted yet.
  await page.click("#double");
  await expect(page.locator("#widget-result")).toHaveText("2 4 200");
  await page.click("#widget button");
  await expect(page.locator("#widget-result")).toHaveText("é 7 8 255 True");
  // A click inside the module still reaches the components around it.
  await expect(page.locator("#widget-clicks")).toHaveText("1");
  await page.click("#fail");
  await expect(page.locator("#widget-result")).toContainText("The command failed");
});

test("A module is unmounted while its element is still there", async ({ page }) => {
  await page.click("#show-widget");
  await expect(text(page)).toBeVisible();
  await page.click("#hide-widget");
  await expect(page.locator("#widget")).toHaveCount(0);
  expect(await page.evaluate(() => [window.widgets, window.wasOnPage])).toEqual([0, true]);
});

test("A module that was still mounting is unmounted too", async ({ page }) => {
  await page.evaluate(() => { window.mayMount = new Promise(resolve => { window.letItMount = resolve; }); });
  await page.click("#show-widget");
  await expect.poll(() => page.evaluate(() => window.isMounting)).toBe(true);
  await page.click("#hide-widget");
  await expect(page.locator("#widget")).toHaveCount(0);
  await page.evaluate(() => window.letItMount());
  await expect.poll(() => page.evaluate(() => window.widgets)).toBe(0);
});

test("An error while mounting reaches the ErrorBoundary", async ({ page, errors }) => {
  await page.click("#break-widget");
  await expect(page.locator("#widget-error")).toContainText("The widget is broken");
  await expect.poll(() => errors.splice(0)).toEqual([expect.stringContaining("An ErrorBoundary without onError")]);
});

test("A module can return the same object for two components", async ({ page }) => {
  await page.click("#ping");
  await expect(page.locator("#shared-result")).toHaveText("pong");
  await page.click("#remove-shared");
  await page.click("#ping");
  await expect(page.locator("#shared-result")).toHaveText("pong pong");
});
