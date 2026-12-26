import { defineConfig } from "@playwright/test";
import { apps, publishFolder, repo, urlOf } from "./apps.mjs";

const isPublished = process.env.npm_lifecycle_event === "test:published";

export default defineConfig({
  testDir: ".",
  testMatch: "*.spec.mjs",
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  reporter: "list",
  // Such as "msedge" or "chrome", to use an installed browser instead of one that Playwright downloads.
  use: { channel: process.env.FIBRA_BROWSER || undefined },
  webServer: Object.entries(apps).map(([name, { project, port }]) => ({
    command: isPublished ? `node tests/browser/serve.mjs ${publishFolder(name)}/wwwroot ${port}` : `dotnet run --no-build --project ${project}`,
    cwd: repo,
    env: { ASPNETCORE_URLS: urlOf(name) },
    url: urlOf(name),
    reuseExistingServer: false,
  })),
});
