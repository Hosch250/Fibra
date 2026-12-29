import { expect, test } from "./fixture.mjs";

// samples/Editor: ProseMirror in a JsComponent, with a toolbar in Fibra.
test.beforeEach(async ({ open, page }) => {
  await open("editor");
  await expect(text(page)).toHaveText("Some bold text.");
});

const text = page => page.getByRole("textbox", { name: "Text" });
const button = (page, name) => page.getByRole("button", { name, exact: true });

test("Typing, undoing and redoing", async ({ page }) => {
  await expect(button(page, "Undo")).toBeDisabled();
  await text(page).click();
  await page.keyboard.press("Control+End");
  await page.keyboard.type(" And more, typed quickly.");
  await expect(text(page)).toHaveText("Some bold text. And more, typed quickly.");
  await expect(page.getByText("7 words")).toBeVisible();
  await button(page, "Undo").click();
  await expect(text(page)).toHaveText("Some bold text.");
  await expect(text(page)).toBeFocused();
  await button(page, "Redo").click();
  await expect(text(page)).toHaveText("Some bold text. And more, typed quickly.");
});

test("The toolbar formats the selection, and shows its format", async ({ page }) => {
  await text(page).click();
  await page.keyboard.press("Control+A");
  await button(page, "Italic").click();
  await expect(button(page, "Italic")).toHaveAttribute("aria-pressed", "true");
  await button(page, "Save").click();
  await expect(page.locator("pre")).toHaveText("<p><em>Some <strong>bold</strong> text.</em></p>");
});

test("New props reach the editor without replacing it", async ({ page }) => {
  await text(page).evaluate(element => { window.editor = element; });
  await page.getByLabel("Read only").check();
  await expect(text(page)).toHaveAttribute("contenteditable", "false");
  await page.getByLabel("Read only").uncheck();
  await expect(text(page)).toHaveAttribute("contenteditable", "true");
  expect(await text(page).evaluate(element => element === window.editor)).toBe(true);
});

test("The editor can go away and come back", async ({ page }) => {
  await text(page).click();
  await page.keyboard.type("x");
  await page.getByLabel("Show the editor").uncheck();
  await expect(page.locator(".ProseMirror")).toHaveCount(0);
  await page.getByLabel("Show the editor").check();
  await expect(text(page)).toHaveText("Some bold text.");
});
