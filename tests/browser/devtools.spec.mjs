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

  const updates = page => page.getByRole("listbox", { name: "Updates of the page" }).getByRole("option");
  /** Only these, because the mouse can cause others on its way to the button. */
  const clicks = page => updates(page).filter({ hasText: "Click in <Loading>" });
  const renders = page => page.getByRole("listbox", { name: "Components that rendered" }).getByRole("option");

  test("A recording lists the updates, and what rendered for each", async ({ page, open }) => {
    await show(page, open);
    const button = page.locator("#data-count");
    await button.click(); // before the recording
    await page.getByRole("button", { name: "Record", exact: true }).click();
    await button.click();
    await expect(clicks(page)).toHaveCount(1);
    await page.keyboard.press("Alt+Shift+D"); // it goes on while the panel is closed
    await button.click();
    await page.keyboard.press("Alt+Shift+D");
    await expect(clicks(page)).toHaveCount(2);

    await page.getByRole("button", { name: "Stop recording" }).click();
    await expect(page.getByRole("heading", { level: 1 })).toHaveText(/^Update \d+$/);
    await clicks(page).first().click();
    await expect(renders(page).first()).toContainText("Loading");
    await expect(renders(page).first()).toContainText("changed. 2 → 3");
    await button.click();
    await page.waitForTimeout(300);
    await expect(clicks(page)).toHaveCount(2);

    await renders(page).first().click();
    await expect(page.getByRole("heading", { level: 1 })).toHaveText("Loading");
    await expect(page.locator(".tree")).toBeVisible();
    await expect(updates(page)).toHaveCount(0); // they're hidden
  });

  test("The first render of the page can be recorded", async ({ page, open }) => {
    await show(page, open);
    await page.getByRole("button", { name: "Reload and record" }).click();
    const stop = page.getByRole("button", { name: "Stop recording" });
    await expect(stop).toBeVisible();
    await expect(updates(page).last()).toContainText("First render");
    await updates(page).last().click();
    await expect(page.getByRole("heading", { level: 1 })).toHaveText("Update 1");
    await expect(renders(page).first()).toContainText("TestPage");
    await page.locator("#data-count").click();
    await expect(clicks(page)).toHaveCount(1);

    await page.reload(); // only once
    await expect(page.getByRole("button", { name: "Record", exact: true })).toBeVisible();
    await expect(stop).toBeHidden();
  });

  test("The file of a component opens in the editor", async ({ page, open, context, browserName }) => {
    await show(page, open);
    await row(page, "TestPage").click();
    const editor = page.getByRole("combobox", { name: "Files of components" });
    const file = page.locator(".details").getByText(/^TestPage\.csxm:\d+$/);
    await editor.selectOption("Open files in VS Code");
    await expect(file).toHaveAttribute("href", /^vscode:\/\/file\/.+\/tests\/browser\/app\/TestPage\.csxm:\d+$/);

    if (browserName === "chromium") await context.grantPermissions(["clipboard-read", "clipboard-write"]);
    await editor.selectOption("Copy paths of files");
    await file.click();
    await expect(page.getByText("Copied the path")).toBeVisible();
    expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(/TestPage\.csxm$/);
    await page.reload(); // it's remembered
    await expect(editor).toHaveValue("copy");
  });

  test("Links to files fit the editor and the operating system", async ({ page, open }) => {
    await open("app");
    const links = await page.evaluate(async () => {
      const { createEditors } = await import("/_content/Fibra.Dom/devtools/editors.js");
      const link = (editor, solution, path) => createEditors({ editor, solution }).linkTo({ path, line: 12 }).href ?? "copy";
      return [
        link("vscode", undefined, "C:\\My apps\\100%\\A#1.csxm"),
        link("vscode", undefined, "/home/me/A.csxm"),
        link("rider", "C:\\apps\\My shop.slnx", "c:\\apps\\Shop\\A&B.csxm"),
        link("rider", "/apps/shop/Shop.sln", "/apps/library/A.csxm"),
        link("rider", "D:\\Shop.sln", "C:\\A.csxm"),
        link("rider", undefined, "C:\\A.csxm"),
        link("visualstudio", "C:\\Shop.sln", "C:\\A.csxm"),
        link(undefined, undefined, "C:\\A.csxm"),
      ];
    });
    expect(links).toEqual([
      "vscode://file/C:/My%20apps/100%25/A%231.csxm:12",
      "vscode://file/home/me/A.csxm:12",
      "jetbrains://rider/navigate/reference?project=My%20shop&path=Shop%2FA%26B.csxm:11",
      "jetbrains://rider/navigate/reference?project=Shop&path=..%2Flibrary%2FA.csxm:11",
      "copy", "copy", "copy", "copy",
    ]);
  });

  test("A new recording starts empty", async ({ page, open }) => {
    await show(page, open);
    const record = page.getByRole("button", { name: "Record", exact: true });
    await record.click();
    await page.locator("#data-count").click();
    await expect(updates(page).first()).toBeVisible();
    await page.getByRole("button", { name: "Stop recording" }).click();
    await record.click();
    await expect(updates(page)).toHaveCount(0);
    await expect(page.locator(".hint")).toHaveText("Recording. Now use the app.");
  });

  test("Highlights flash what renders, while the panel is open", async ({ page, open }) => {
    await show(page, open);
    const button = page.locator("#data-count");
    const flash = page.locator(".highlight").filter({ hasText: "Loading" });
    const highlight = page.getByRole("button", { name: "Highlight renders" });
    // They're gone soon, so this remembers how many there were.
    await page.locator(".highlights").evaluate(node => {
      window.flashes = 0;
      new MutationObserver(changes => { window.flashes += changes.flatMap(change => [...change.addedNodes]).length; }).observe(node, { childList: true });
    });
    const flashes = () => page.evaluate(() => window.flashes);
    await button.click();
    await page.waitForTimeout(200);
    expect(await flashes()).toBe(0);

    await highlight.click();
    await button.click();
    await expect.poll(flashes).toBeGreaterThan(0);
    await expect(flash).toHaveCount(0);

    await page.keyboard.press("Alt+Shift+D");
    const before = await flashes();
    await button.click();
    await page.waitForTimeout(200);
    expect(await flashes()).toBe(before);
    await page.reload(); // it's remembered
    await expect(page.locator("fibra-devtools")).toBeAttached();
    await page.keyboard.press("Alt+Shift+D");
    await expect(highlight).toHaveAttribute("aria-pressed", "true");
  });
});
