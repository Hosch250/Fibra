import { expect, test } from "./fixture.mjs";

test("Lazy libraries are only downloaded when they're shown", async ({ page, open }) => {
  const downloads = [];
  page.on("request", request => downloads.push(request.url()));
  await open("lazy");
  expect(downloads.filter(url => /LazyCharts|LazyHelp|Fractions/.test(url))).toEqual([]);
  await page.getByRole("button", { name: "Show the chart" }).click();
  await expect(page.getByText("Coffee per day")).toBeVisible();
  expect(downloads.some(url => /LazyCharts.*\.wasm/.test(url))).toBe(true);
  expect(downloads.some(url => /LazyHelp/.test(url))).toBe(false);
});

test("Links and the browser's buttons change the page without loading it again", async ({ page, open }) => {
  await open("routes");
  await page.evaluate(() => window.isSamePage = true);
  await page.getByRole("link", { name: "Planets" }).click();
  await expect(page.getByRole("heading", { level: 1 })).toHaveText("Planets");
  await page.getByLabel("Search").fill("giant");
  await expect(page).toHaveURL(/\?q=giant$/);
  await page.getByRole("link", { name: "Saturn" }).click();
  await expect(page).toHaveTitle("Saturn");
  await page.goBack();
  await expect(page.getByLabel("Search")).toHaveValue("giant");
  expect(await page.evaluate(() => window.isSamePage)).toBe(true);
});

test("An address in the app can be opened directly", async ({ page, open }) => {
  await open("routes", "planets/saturn");
  await expect(page.getByRole("heading", { level: 1 })).toHaveText("Saturn");
});
