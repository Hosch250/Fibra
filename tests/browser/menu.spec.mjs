import { expect, test } from "./fixture.mjs";

const button = (page, file) => page.getByRole("button", { name: `Actions for ${file}`, exact: true });
const files = page => page.locator("li > span");

test("A menu opens next to its button, outside of a list that cuts off its content", async ({ page, open }) => {
  await open("menu");
  await button(page, "Photos").click();
  const menu = page.getByRole("menu");
  await expect(menu).toBeVisible();
  const [at, from, list] = await Promise.all([menu, button(page, "Photos"), page.locator("ul")].map(e => e.boundingBox()));
  expect(Math.abs(at.y - (from.y + from.height))).toBeLessThan(10);
  expect(at.x).toBeLessThan(from.x + from.width);
  expect(at.x + at.width).toBeGreaterThan(from.x);
  expect(at.y + at.height).toBeGreaterThan(list.y + list.height);
  // Playwright only clicks what isn't covered or cut off.
  await page.getByRole("menuitem", { name: "Delete" }).click();
  await expect(menu).toBeHidden();
  await expect(files(page)).toHaveText(["Budget", "Letter"]);
});

test("Escape, a click elsewhere and another menu close a menu", async ({ page, open }) => {
  await open("menu");
  const menu = page.getByRole("menu");
  await button(page, "Budget").click();
  await page.keyboard.press("Escape");
  await expect(menu).toBeHidden();
  await expect(button(page, "Budget")).toBeFocused();

  await button(page, "Budget").click();
  await page.getByRole("heading").click();
  await expect(menu).toBeHidden();

  // From the bottom up, because a menu covers the buttons below it.
  await button(page, "Photos").click();
  await expect(menu).toHaveAccessibleName("Actions for Photos");
  await button(page, "Budget").click();
  await expect(menu).toHaveAccessibleName("Actions for Budget");
});

test("A menu works with the keyboard", async ({ page, open }) => {
  await open("menu");
  const item = name => page.getByRole("menuitem", { name });
  await button(page, "Letter").press("ArrowDown");
  await expect(item("Duplicate")).toBeFocused();
  await page.keyboard.press("ArrowUp");
  await expect(item("Delete")).toBeFocused();
  await page.keyboard.press("ArrowDown");
  await expect(item("Duplicate")).toBeFocused();
  await page.keyboard.press("End");
  await expect(item("Delete")).toBeFocused();
  await page.keyboard.press("Home");
  await page.keyboard.press("ArrowDown");
  await page.keyboard.press("Enter");
  await expect(files(page)).toHaveText(["Letter", "Budget", "Photos"]);

  await button(page, "Letter").press("Enter");
  await expect(item("Duplicate")).toBeFocused();
  await page.keyboard.press("Tab");
  await expect(page.getByRole("menu")).toBeHidden();
  await expect(button(page, "Budget")).toBeFocused();
});
