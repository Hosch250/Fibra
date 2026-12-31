import { defineConfig } from "@playwright/test";
import { apps, publishFolder, repo, urlOf } from "./apps.mjs";

const isPublished = process.env.npm_lifecycle_event === "test:published";

// "chromium", "firefox" or "webkit" (the engine of Safari), which Playwright downloads. Or such as "msedge" or "chrome", to use an
// installed browser. Chromium when it isn't set.
const browser = process.env.FIBRA_BROWSER || undefined;
const isEngine = ["chromium", "firefox", "webkit"].includes(browser);
// Without it, Firefox asks a person before a page can read the clipboard.
const launchOptions = browser === "firefox" ? { firefoxUserPrefs: { "dom.events.testing.asyncClipboard": true } } : {};

export default defineConfig({
  testDir: ".",
  testMatch: "*.spec.mjs",
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  reporter: "list",
  // On a busy computer, a page can take several seconds to load again.
  timeout: 60_000,
  expect: { timeout: 15_000 },
  use: isEngine ? { browserName: browser, launchOptions } : { channel: browser },
  webServer: Object.entries(apps).map(([name, { project, port }]) => ({
    command: isPublished ? `node tests/browser/serve.mjs ${publishFolder(name)}/wwwroot ${port}` : `dotnet run --no-build --project ${project}`,
    cwd: repo,
    env: { ASPNETCORE_URLS: urlOf(name) },
    url: urlOf(name),
    reuseExistingServer: false,
  })),
});
