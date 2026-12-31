import { expect, test } from "./fixture.mjs";

// Publishing leaves DevTools out.
const isPublished = process.env.npm_lifecycle_event === "test:published";

/** The panel's shadow root is closed, so that tests of apps don't find its buttons. These tests need to. */
const openShadow = page => page.addInitScript(() => {
  const attach = Element.prototype.attachShadow;
  Element.prototype.attachShadow = function (options) { return attach.call(this, { ...options, mode: "open" }); };
});

test("A published app has no DevTools", async ({ page, open }) => {
  test.skip(!isPublished);
  await open("app");
  await page.keyboard.press("Alt+Shift+D");
  await expect(page.locator("fibra-devtools")).toHaveCount(0);
});

test.describe("DevTools", () => {
  test.skip(isPublished);

  const panel = page => page.getByRole("region", { name: "Fibra DevTools" });
  const row = (page, name) => page.getByRole("treeitem").filter({ hasText: name }).first();
  async function show(page, open) {
    await openShadow(page);
    await open("app");
    await expect(page.locator("fibra-devtools")).toBeAttached();
    await page.keyboard.press("Alt+Shift+D");
    await expect(panel(page)).toBeVisible();
  }

  test("Picking an element shows its component, and doesn't click it", async ({ page, open }) => {
    await show(page, open);
    const button = page.locator("#data-count");
    const before = await button.textContent();
    await page.getByRole("button", { name: "Pick in page" }).click();
    await button.hover();
    await expect(page.locator(".outline")).toContainText("Loading");
    await button.click();
    await expect(page.getByRole("heading", { level: 1, name: "Loading" })).toBeVisible();
    await expect(page.locator(".outline")).toBeHidden();
    await expect(page.locator(".row[aria-selected=true]")).toBeInViewport();
    expect(await button.textContent()).toBe(before);

    await page.waitForTimeout(150); // clicks reach the app again
    await button.click();
    await expect(button).toHaveText("1");
    await expect(page.locator(".why")).toContainText("changed.0 → 1");
  });

  test("The panel covers the outline of what's behind it", async ({ page, open }) => {
    await show(page, open);
    const isBefore = await page.locator(".outline").evaluate(node => Boolean(node.compareDocumentPosition(node.getRootNode().querySelector(".panel")) & Node.DOCUMENT_POSITION_FOLLOWING));
    expect(isBefore).toBe(true);
  });

  test("Escape stops picking", async ({ page, open }) => {
    await show(page, open);
    const pick = page.getByRole("button", { name: "Pick in page" });
    await pick.click();
    await expect(pick).toHaveAttribute("aria-pressed", "true");
    await page.keyboard.press("Escape");
    await expect(pick).toHaveAttribute("aria-pressed", "false");
  });

  test("The keys go through the tree", async ({ page, open }) => {
    await show(page, open);
    const heading = page.getByRole("heading", { level: 1 });
    await row(page, "TestPage").click();
    await expect(heading).toHaveText("TestPage");
    await page.keyboard.press("ArrowRight");
    await expect(heading).toHaveText("Portals");
    await page.keyboard.press("ArrowLeft");
    await expect(heading).toHaveText("TestPage");
    await page.keyboard.press("End");
    await expect(page.locator(".row[aria-selected=true]")).toBeInViewport();
  });

  test("It stays open after a reload, and can be closed", async ({ page, open }) => {
    await show(page, open);
    await page.reload();
    await expect(panel(page)).toBeVisible();
    await page.getByRole("button", { name: "Close" }).click();
    await expect(panel(page)).toBeHidden();
    expect(await page.evaluate(() => document.documentElement.style.paddingBottom)).toBe("");
  });

  test("The button is there for people, but not for tests", async ({ page, open }) => {
    await openShadow(page);
    await open("app");
    await expect(page.locator("fibra-devtools")).toBeAttached();
    const button = page.getByRole("button", { name: "Fibra DevTools" });
    await expect(button).toBeHidden();
    await page.addInitScript(() => Object.defineProperty(navigator, "webdriver", { get: () => false }));
    await page.reload();
    await button.click();
    await expect(panel(page)).toBeVisible();
  });
});
