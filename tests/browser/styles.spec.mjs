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
