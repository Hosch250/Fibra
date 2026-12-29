import { expect, test } from "./fixture.mjs";
import { urlOf } from "./apps.mjs";

// What hot reload in the debugger of Rider needs from the page. Rider itself isn't in these tests.
test.skip(process.env.npm_lifecycle_event === "test:published", "Published apps have no hot reload.");

test("a page with Rider's script can change running code", async ({ page, open }) => {
  await page.route(urlOf("app"), async route => {
    const response = await route.fetch();
    const script = "<script src=\"/_framework/aspnetcore-browser-refresh.js\"></script>";
    await route.fulfill({ response, body: (await response.text()).replace("</body>", `${script}</body>`) });
  });
  await page.route("**/aspnetcore-browser-refresh.js", route => route.fulfill({ contentType: "text/javascript", body: "" }));
  await open("app");
  // Rider's script loads the page again when there's no Blazor object, and gives it the changes when there is.
  expect(await page.evaluate(() => Blazor._internal.getApplyUpdateCapabilities())).toContain("Baseline");
  expect(await page.evaluate(() => Blazor._internal.applyHotReloadDeltas([], 0))).toEqual(expect.any(Array));
});
