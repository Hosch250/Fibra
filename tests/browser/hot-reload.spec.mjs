import { spawn } from "node:child_process";
import { cpSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { repo } from "./apps.mjs";
import { expect, test } from "./fixture.mjs";

const url = "http://127.0.0.1:5414/";

// Starting takes most of it, on a slow computer.
test.setTimeout(180_000);
test.skip(process.env.npm_lifecycle_event === "test:published", "Published apps have no hot reload.");

/** A copy of an app that the test can edit, with "dotnet watch" running on it. */
const watched = test.extend({
  app: async ({ page }, use) => {
    const folder = mkdtempSync(join(tmpdir(), "fibra-watch-"));
    cpSync(new URL("watched", import.meta.url), folder, { recursive: true });
    const sdk = join(repo, "src/Fibra.Sdk/FromSource.targets");
    // The projects of this repo are built already, and other tests use them right now.
    writeFileSync(join(folder, "Directory.Build.targets"), `<Project><Import Project="${sdk}" /></Project>`);

    let log = "";
    const watch = spawn("dotnet", ["watch", "--non-interactive", "--property:BuildProjectReferences=false"], {
      cwd: folder,
      detached: process.platform !== "win32",
      env: { ...process.env, ASPNETCORE_URLS: url, DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER: "1", MSBUILDDISABLENODEREUSE: "1" },
    });
    for (const stream of [watch.stdout, watch.stderr]) stream.on("data", data => { log += data; });
    try {
      await expect.poll(() => log, { timeout: 90_000 }).toContain("App url:");
      await expect.poll(() => log).toContain("Waiting for changes");
      await page.goto(url);
      await expect(page.locator("#app > *").first()).toBeAttached({ timeout: 30_000 });
      await use({
        edit(from, to, file = "App.csxm") {
          const path = join(folder, file);
          const text = readFileSync(path, "utf8");
          expect(text).toContain(from);
          writeFileSync(path, text.replace(from, to));
        },
      });
    } catch (error) {
      console.log(log);
      throw error;
    } finally {
      await stop(watch);
      rmSync(folder, { recursive: true, force: true, maxRetries: 10, retryDelay: 500 });
    }
  },
});

/** Also stops the server and the builds that it has started. */
async function stop(watch) {
  const ended = new Promise(resolve => watch.once("exit", resolve));
  if (process.platform === "win32") spawn("taskkill", ["/pid", watch.pid, "/t", "/f"]);
  else process.kill(-watch.pid, "SIGKILL");
  await ended;
}

watched("dotnet watch shows edits, and keeps the state", async ({ page, app, errors }) => {
  const [count, label] = [page.locator("#count"), page.locator("#label")];
  const shows = (locator, text) => expect(locator).toHaveText(text, { timeout: 20_000 });
  await count.click();
  await label.click();
  await page.evaluate(() => { window.isSamePage = true; });

  app.edit("Count: ", "Total: ");
  await shows(count, "Total: 1");
  await shows(label, "label 11");

  // Other hooks: only this component starts over.
  app.edit("UseState(10)", "UseState(20)");
  await shows(label, "label 20");

  // App's own text stays the same, but it has to call another Create method now.
  app.edit("Label(string text)", "Label(string text, string end = \"!\")");
  app.edit("{text} {n}", "{text} {n}{end}");
  await shows(label, "label 20!");
  await shows(count, "Total: 1");

  await label.click();
  app.edit("return <p id=\"label\"", "if (n > 20) throw new Exception(\"oops\");\n  return <p id=\"label\"");
  await expect(page.locator("#error")).toHaveText("oops", { timeout: 20_000 });
  app.edit("if (n > 20) throw new Exception(\"oops\");", "");
  await shows(label, "label 21!");
  await shows(count, "Total: 1");

  const has = (locator, name, value) => expect(locator).toHaveCSS(name, value, { timeout: 20_000 });
  await has(label, "color", "rgb(1, 0, 0)");
  await has(label, "margin-top", "11px");
  // The rules of the file are replaced, also those that are gone.
  app.edit("color: rgb(1, 0, 0); padding-left: 5px;", "color: rgb(2, 0, 0);", "App.module.css");
  await has(label, "color", "rgb(2, 0, 0)");
  await has(label, "padding-left", "0px");
  app.edit("11px", "12px", "Page.css");
  await has(label, "margin-top", "12px");
  app.edit("red", "rgb(3, 0, 0)", "wwwroot/site.css");
  await has(count, "color", "rgb(3, 0, 0)");
  // Rider's script loads all style sheets again after an edit, in this way. They are still those of the last build.
  await page.evaluate(() => Promise.all([...document.querySelectorAll("link[rel=stylesheet]")].map(link => new Promise(loaded => {
    const again = link.cloneNode();
    again.href = `${link.href.split("?")[0]}?nonce=${Date.now()}`;
    again.addEventListener("load", () => { link.remove(); loaded(); });
    link.after(again);
  }))));
  await has(label, "color", "rgb(2, 0, 0)");
  await has(label, "margin-top", "12px");
  await shows(label, "label 21!");

  expect(await page.evaluate(() => window.isSamePage)).toBe(true);
  expect(errors.splice(0).join()).toContain("oops");
});
