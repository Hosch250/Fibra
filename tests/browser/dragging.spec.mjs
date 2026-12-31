import { expect, test } from "./fixture.mjs";

/** Not dragTo of Playwright, which jumps to the target, so that nothing enters the place where it starts. */
async function drag(page, card, target) {
  const centerOf = async item => { const box = await item.boundingBox(); return [box.x + box.width / 2, box.y + box.height / 2]; };
  await card.scrollIntoViewIfNeeded();
  const [from, to] = [await centerOf(card), await centerOf(target)];
  await page.mouse.move(...from);
  await page.mouse.down();
  for (const step of [6, 9, 12]) await page.mouse.move(from[0] + step, from[1]);
  for (const step of [0, 3, 6]) await page.mouse.move(to[0] + step, to[1]);
  await page.mouse.up();
}

test("A card can be dragged to another column", async ({ page, open, browserName }) => {
  await open("app");
  const [card, done] = [page.getByRole("listitem").filter({ hasText: "milk" }), page.getByRole("list", { name: "done" })];
  // Firefox lets the page read its own data before the drop, and WebKit has more types and no suggested effect. When a drop
  // is refused, only Chromium always tells the column that the card has left. In the others it depends on the computer.
  const data = browserName === "chromium" ? " [text/plain] '' move" : "";
  const expectLog = text => expect.poll(async () => {
    const log = await page.locator("#drag-log").textContent();
    return data ? log : log.replace(/(over \w+) \[.*?\] '\w*' \w+/g, "$1").replace("leave locked; ", "");
  }).toBe(text);

  // DraggingTests in Fibra.Testing.Tests expects the same from its page. There's no "end", because the app has removed
  // the element that was dragged.
  await drag(page, card, done);
  await expect(done.getByRole("listitem")).toHaveText("milk");
  await expectLog(`start milk; enter todo; over todo${data}; enter done; leave todo; over done${data}; drop milk milk`);

  await page.getByRole("button", { name: "Clear log" }).click();
  await drag(page, card, page.getByRole("list", { name: "locked" }));
  const leave = browserName === "chromium" ? "leave locked; " : "";
  await expectLog(`start milk; enter done; over done${data}; enter locked; leave done; over locked${data}; ${leave}end none`);
  await expect(done.getByRole("listitem")).toHaveText("milk");
});
