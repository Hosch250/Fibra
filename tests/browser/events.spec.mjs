import { expect, test } from "./fixture.mjs";

test.beforeEach(({ open }) => open("app"));

/** What was logged since the last time. */
async function expectEvents(page, text) {
  await expect(page.locator("#events")).toHaveText(text);
  await page.locator("#clear").dispatchEvent("click");
  await expect(page.locator("#events")).toHaveText("");
}

test("Clicks go down and up through the components", async ({ page }) => {
  await page.locator("#inner").dispatchEvent("click", { detail: 1, shiftKey: true });
  await expectEvents(page, "capture, inner 1 True, outer");
  await page.locator("#stop").dispatchEvent("click");
  await expectEvents(page, "capture, stop");
  await page.locator("#in-disabled").dispatchEvent("click");
  await expectEvents(page, "capture, outer");
});

test("Entering and leaving is told to each element once", async ({ page }) => {
  await page.mouse.move(0, 0);
  await page.hover("#inner");
  await expectEvents(page, "enter outer, enter inner");
  await page.hover("#stop");
  await expectEvents(page, "leave inner");
  await page.hover("#clear");
  await expectEvents(page, "leave outer");
});

test("PreventDefault keeps the browser from following a link", async ({ page }) => {
  await page.click("#link");
  await expect(page.locator("#events")).toHaveText(/link$/);
  expect(new URL(page.url()).hash).toBe("");
});

test("A scroll event stays with its element", async ({ page }) => {
  await page.evaluate(() => document.getElementById("scroller").scrollTop = 10);
  await expectEvents(page, "scroll");
});

test("Keys and the focus, with a handler that awaits", async ({ page }) => {
  await page.locator("#keys").focus();
  await expectEvents(page, "focus");
  await page.keyboard.press("Enter");
  await expectEvents(page, "key Enter");
  await page.locator("#keys").blur();
  await expectEvents(page, "blur");
});
