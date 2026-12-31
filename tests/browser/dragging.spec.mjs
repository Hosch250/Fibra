import { expect, test } from "./fixture.mjs";

/** Not dragTo of Playwright, which jumps to the target, so that nothing enters the place where it starts. */
async function drag(page, card, target) {
  const centerOf = async item => { const box = await item.boundingBox(); return [box.x + box.width / 2, box.y + box.height / 2]; };
  await card.scrollIntoViewIfNeeded();
  const [x, y] = await centerOf(card);
  await page.mouse.move(x, y);
  await page.mouse.down();
  for (const step of [6, 9, 12]) await page.mouse.move(x + step, y);
  await page.mouse.move(...await centerOf(target));
  await page.mouse.up();
}

// The first has no "end": the app has removed the element that was dragged.
// DraggingTests in Fibra.Testing.Tests expects the same from its page.
test("A card can be dragged to another column", async ({ page, open }) => {
  await open("app");
  const [card, log] = [page.getByRole("listitem").filter({ hasText: "milk" }), page.locator("#drag-log")];
  await drag(page, card, page.getByRole("list", { name: "done" }));
  await expect(page.getByRole("list", { name: "done" }).getByRole("listitem")).toHaveText("milk");
  await expect(log).toHaveText("start milk; enter todo; over todo [text/plain] '' move; enter done; leave todo; over done [text/plain] '' move; drop milk milk");

  await page.getByRole("button", { name: "Clear log" }).click();
  await drag(page, card, page.getByRole("list", { name: "locked" }));
  await expect(log).toHaveText("start milk; enter done; over done [text/plain] '' move; enter locked; leave done; over locked [text/plain] '' move; leave locked; end none");
  await expect(page.getByRole("list", { name: "done" }).getByRole("listitem")).toHaveText("milk");
});
