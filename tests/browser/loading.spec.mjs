import { expect, test } from "./fixture.mjs";

test("Data shows a fallback first, and later the old data until the new is there", async ({ page, open }) => {
  await open("app");
  const [data, state] = [page.locator("#data"), page.locator("#data-state")];
  await expect(page.locator("#data-fallback")).toBeVisible();
  await page.click("#data-count"); // the rest of the page works meanwhile
  await expect(page.locator("#data-count")).toHaveText("1");
  await page.click("#data-answer");
  await expect(data).toHaveText("Page 0");
  await expect(page.locator("#data-fallback")).toHaveCount(0);

  await page.click("#data-next");
  await expect(state).toHaveText("pending");
  await expect(data).toBeVisible();
  await expect(data).toHaveText("Page 0");
  await page.click("#data-answer");
  await expect(data).toHaveText("Page 1");
  await expect(state).toHaveText("ready");

  await page.click("#data-next");
  await expect(state).toHaveText("pending");
  await page.click("#data-answer");
  await page.click("#data-error");
  await expect(page.locator("#data-fallback")).toBeVisible();
  await page.click("#data-answer");
  await expect(data).toHaveText("Page 2");
});
