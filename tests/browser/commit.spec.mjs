import { countListeners, expect, test } from "./fixture.mjs";

test("A portal's events reach the parts around it, and it leaves no listeners behind", async ({ page, open }) => {
  const listeners = await countListeners(page, "body");
  await open("app");
  await page.click("#portal-toggle");
  await page.click("#in-dialog");
  await expect(page.locator("#portal-clicks")).toHaveText("2");
  const whileOpen = await listeners();
  expect(whileOpen).toBeGreaterThan(0);

  await page.click("#portal-toggle");
  await expect(page.locator("#dialog")).toHaveCount(0);
  expect(await listeners()).toBe(0);
  await page.click("#portal-toggle");
  await expect(page.locator("#dialog")).toBeVisible();
  expect(await listeners()).toBe(whileOpen);
});

test("Hidden content keeps the styles and text that it got while it was hidden", async ({ page, open }) => {
  let release;
  const released = new Promise(resolve => release = resolve);
  await page.route(/LazyHelp/, async route => { await released; await route.continue(); });
  await open("app");
  await page.click("#load");
  await expect(page.locator("#fallback")).toBeVisible();
  await expect(page.locator("#waiting")).toBeHidden();
  await expect(page.locator("#waiting-text")).toBeHidden();

  release();
  await expect(page.locator("#loaded")).toContainText("downloaded");
  await expect(page.locator("#waiting")).toHaveAttribute("style", "display: inline;");
  await expect(page.locator("#waiting-text")).toHaveText("after");
  await expect(page.locator("#fallback")).toHaveCount(0);
});

test("Elements move without being made again", async ({ page, open }) => {
  await open("app");
  await page.fill("#item-a input", "typed");
  await page.evaluate(() => window.before = document.getElementById("item-a"));
  await page.click("#next");
  await expect(page.locator("#list li")).toHaveCount(3);
  expect(await page.locator("#list li").evaluateAll(items => items.map(item => item.id))).toEqual(["item-c", "item-a", "item-b"]);
  expect(await page.evaluate(() => window.before === document.getElementById("item-a"))).toBe(true);
  await expect(page.locator("#item-a input")).toHaveValue("typed");
});

test("A page that something else changed still updates", async ({ page, open }) => {
  await open("app");
  // As the browser's translation does.
  await page.evaluate(() => {
    const node = document.getElementById("wrapped-last");
    const wrapper = document.createElement("font");
    node.replaceWith(wrapper);
    wrapper.append(node);
  });
  await page.click("#next");
  await expect(page.locator("#wrapped")).toHaveText("oddend 1");
  await page.click("#next");
  await expect(page.locator("#wrapped")).toHaveText("end 2");
  await expect(page.locator("#count")).toHaveText("2");
});

test("An unmounted root lets go of its element", async ({ page, open }) => {
  const listeners = await countListeners(page, "#second");
  await open("app");
  for (let i = 0; i < 2; i++) {
    await page.click("#mount");
    await page.click("#ticker");
    await expect(page.locator("#ticker")).toHaveText("1");
    expect(await listeners()).toBeGreaterThan(0);
    await page.click("#unmount");
    await expect(page.locator("#second")).toBeEmpty();
    expect(await listeners()).toBe(0);
  }
});

test("A shorthand doesn't take away the more specific styles", async ({ page, open }) => {
  await open("app");
  for (const [top, color] of [["0px", "blue"], ["1px", "green"], ["2px", "blue"]]) {
    await expect(page.locator("#margin")).toHaveCSS("margin-top", top);
    const styles = await page.evaluate(() => {
      const [margin, border, custom] = ["margin", "border", "custom"].map(id => document.getElementById(id).style);
      return [margin.marginLeft, border.borderTopColor, border.borderLeftColor, custom.getPropertyValue("--w"), custom.opacity];
    });
    expect(styles).toEqual(["40px", color, "red", top, "0.5"]);
    await page.click("#restyle");
  }
});

test("Attributes, SVG, media and the focus are set as each needs it", async ({ page, open }) => {
  await open("app");
  const text = "Grüße, 世界 🌍";
  await expect(page.locator("#titled")).toHaveText("<b>plain</b>");
  await expect(page.locator("#titled")).not.toHaveAttribute("title");
  const xlink = "http://www.w3.org/1999/xlink";
  expect(await page.evaluate(space => [
    document.getElementById("svg").namespaceURI, document.getElementById("use").getAttributeNS(space, "href"), document.getElementById("in-svg").namespaceURI,
  ], xlink)).toEqual(["http://www.w3.org/2000/svg", "#shape", "http://www.w3.org/1999/xhtml"]);

  await page.click("#switch");
  await expect(page.locator("#titled")).toHaveText(text);
  await expect(page.locator("#titled")).toHaveAttribute("title", text);
  await expect(page.locator("#titled")).toHaveAttribute("data-on", "yes");
  await expect(page.locator("#html b")).toHaveText("two");
  await expect(page.locator("#focused")).toBeFocused();
  expect(await page.evaluate(() => document.getElementById("video").muted)).toBe(true);

  await page.click("#switch");
  await expect(page.locator("#titled")).not.toHaveAttribute("title");
  expect(await page.evaluate(() => document.getElementById("video").muted)).toBe(false);
});
