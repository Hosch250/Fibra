import { expect, test } from "./fixture.mjs";

test("A control shows what its component says, and keeps the cursor", async ({ page, open }) => {
  await open("app");
  await page.locator("#upper").pressSequentially("abc");
  await expect(page.locator("#upper")).toHaveValue("ABC");
  await page.locator("#fixed").pressSequentially("x");
  await expect(page.locator("#fixed")).toHaveValue("fixed");

  await page.locator("#upper").press("Home");
  await page.keyboard.type("XY");
  await expect(page.locator("#upper")).toHaveValue("XYABC");

  await page.check("#check");
  await expect(page.locator("#control-state")).toContainText("|on");
});

test("A half-typed number isn't rewritten", async ({ page, open }) => {
  await open("app");
  await page.locator("#number").selectText();
  await page.locator("#number").pressSequentially("2.50");
  await expect(page.locator("#number")).toHaveValue("2.50");
  await expect(page.locator("#control-state")).toContainText("|2.5|");
});

test("After its action, a form goes back to its new defaults", async ({ page, open }) => {
  await open("app");
  await expect(page.locator("#size")).toHaveValue("M");
  await page.fill("#name", "Bo");
  await page.selectOption("#size", "L");
  await page.click("#save");
  await expect(page.locator("#saved")).toHaveText("Bo");
  await expect(page.locator("#name")).toHaveValue("Bo");
  await expect(page.locator("#size")).toHaveValue("M");
});
