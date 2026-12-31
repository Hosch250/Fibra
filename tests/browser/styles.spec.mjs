import { expect, test } from "./fixture.mjs";

test("Two files can each have an animation with the same name", async ({ page, open }) => {
  await open("app");
  await expect(page.locator("#slides")).toHaveCSS("margin-left", "30px");
  await expect(page.locator("#slides")).toHaveCSS("opacity", "1");
  for (const id of ["#fades", "#fades-inline"]) {
    await expect(page.locator(id)).toHaveCSS("opacity", "0.5");
    await expect(page.locator(id)).toHaveCSS("margin-left", "0px");
  }
  // The event has the same name as the constant.
  await expect(page.locator("#slides")).toHaveText("own");
});

test("A composed class has the styles of all its parts", async ({ page, open }) => {
  await open("app");
  const composed = page.locator("#composed");
  await expect(composed).toHaveCSS("color", "rgb(1, 2, 3)");
  await expect(composed).toHaveCSS("padding-left", "9px");
  await expect(composed).toHaveCSS("margin-left", "7px"); // its own comes last in the file
  await expect(composed).toHaveClass(/^big_\w+ base_\w+ box_\w+ page$/);
});
