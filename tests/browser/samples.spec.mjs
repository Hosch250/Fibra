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

test("A page with unsaved changes asks before it's left", async ({ page, open }) => {
  await open("routes");
  await page.getByRole("link", { name: "Planets" }).click();
  await page.getByLabel("Your notes").fill("Rings");
  const dialog = page.getByRole("dialog");

  await page.getByRole("link", { name: "Saturn" }).click();
  await expect(page).toHaveTitle("Saturn");
  await page.goBack();
  await expect(page).toHaveTitle("Planets");
  await expect(dialog).toBeHidden();

  await page.getByLabel("Your notes").focus();
  await page.goBack();
  await expect(dialog).toBeVisible();
  await expect(page).toHaveURL(/\/planets$/);
  await page.keyboard.press("Escape");
  await expect(dialog).toBeHidden();
  await expect(page.getByLabel("Your notes")).toBeFocused();

  await page.getByRole("link", { name: "Home" }).click();
  await dialog.getByRole("button", { name: "Leave" }).click();
  await expect(page).toHaveTitle("Home");
});

test("The browser asks before a page with unsaved changes is closed", async ({ page, open }) => {
  await open("routes", "planets");
  const questions = [];
  page.on("dialog", dialog => {
    questions.push(dialog.type());
    return dialog.accept();
  });
  // Firefox warns about each module that a reload interrupts.
  const reload = () => page.waitForLoadState("networkidle").then(() => page.reload());
  await page.getByLabel("Your notes").fill("Rings");
  await reload();
  await expect(page.getByLabel("Your notes")).toHaveValue("");
  await reload();
  expect(questions).toEqual(["beforeunload"]);
});

test("The focus goes to the heading of a new page", async ({ page, open }) => {
  await open("routes");
  await expect(page.locator("body")).toBeFocused();
  await page.getByRole("link", { name: "Planets" }).press("Enter");
  const heading = page.getByRole("heading", { level: 1 });
  await expect(heading).toHaveText("Planets");
  await expect(heading).toBeFocused();
  // The next Tab goes on from there.
  await page.keyboard.press("Tab");
  await expect(page.getByLabel("Search")).toBeFocused();
  await expect(heading).not.toHaveAttribute("tabindex");

  // Changes the address with every letter, but not the page.
  await page.keyboard.type("sat");
  await expect(page).toHaveURL(/\?q=sat$/);
  await expect(page.getByLabel("Search")).toBeFocused();
  await page.getByRole("link", { name: "Saturn" }).click();
  await expect(heading).toBeFocused();
  expect(await page.evaluate(() => scrollY)).toBe(0);
});
