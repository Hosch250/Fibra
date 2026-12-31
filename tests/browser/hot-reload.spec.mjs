import { spawn, spawnSync } from "node:child_process";
import { cpSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { repo } from "./apps.mjs";
import { expect, test } from "./fixture.mjs";

const url = "http://127.0.0.1:5414/";

// One after the other, because their builds write the same files in this repo's projects.
test.describe.configure({ mode: "default" });
// Starting takes most of it, on a slow computer.
test.setTimeout(180_000);
test.skip(process.env.npm_lifecycle_event === "test:published", "Published apps have no hot reload.");

/** DevTools load after the app has rendered. Firefox warns when the page or the server goes away during that. */
const devToolsLoad = page => expect(page.locator("fibra-devtools")).toBeAttached({ timeout: 30_000 });

/** A copy of an app that the test can edit, with "dotnet watch" running on it. */
const watched = test.extend({
  app: async ({ page }, use) => {
    const folder = mkdtempSync(join(tmpdir(), "fibra-watch-"));
    cpSync(new URL("watched", import.meta.url), folder, { recursive: true });
    const sdk = join(repo, "src/Fibra.Sdk/FromSource.targets");
    // The projects of this repo are built already, and other tests use them right now.
    writeFileSync(join(folder, "Directory.Build.targets"), `<Project><Import Project="${sdk}" /></Project>`);

    const env = { ...process.env, ASPNETCORE_URLS: url, DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER: "1", MSBUILDDISABLENODEREUSE: "1" };

    let log = "", watch;
    try {
      // So "dotnet watch" doesn't build the app's libraries either.
      for (const library of ["Library", "Base", "Lazy"]) {
        const build = spawnSync("dotnet", ["build", library, "--property:BuildProjectReferences=false"], { cwd: folder, env, encoding: "utf8" });
        expect(build.status, build.stdout).toBe(0);
      }
      watch = spawn("dotnet", ["watch", "--non-interactive", "--property:BuildProjectReferences=false"], {
        cwd: join(folder, "App"),
        detached: process.platform !== "win32",
        env,
      });
      for (const stream of [watch.stdout, watch.stderr]) stream.on("data", data => { log += data; });
      await expect.poll(() => log, { timeout: 90_000 }).toContain("App url:");
      await expect.poll(() => log).toContain("Waiting for changes");
      await page.goto(url);
      await expect(page.locator("#app > *").first()).toBeAttached({ timeout: 30_000 });
      await devToolsLoad(page);
      await use({
        edit(from, to, file = "App/App.csxm") {
          const path = join(folder, file);
          const text = readFileSync(path, "utf8");
          expect(text).toContain(from);
          writeFileSync(path, text.replace(from, to));
        },
        add: (file, text) => writeFileSync(join(folder, file), text),
      });
    } catch (error) {
      console.log(log);
      throw error;
    } finally {
      if (watch) await stop(watch);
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
  app.edit("color: rgb(1, 0, 0); padding-left: 5px;", "color: rgb(2, 0, 0);", "App/App.module.css");
  await has(label, "color", "rgb(2, 0, 0)");
  await has(label, "padding-left", "0px");
  app.edit("11px", "12px", "App/Page.css");
  await has(label, "margin-top", "12px");
  app.edit("red", "rgb(3, 0, 0)", "App/wwwroot/site.css");
  await has(count, "color", "rgb(3, 0, 0)");
  const badge = page.locator("#badge");
  app.edit("rgb(1, 0, 0)", "rgb(4, 0, 0)", "Library/Badge.module.css");
  await has(badge, "color", "rgb(4, 0, 0)");
  // Rider's script loads all style sheets again after an edit, in this way. They are still those of the last build.
  await page.evaluate(() => Promise.all([...document.querySelectorAll("link[rel=stylesheet]")].map(link => new Promise(loaded => {
    const again = link.cloneNode();
    again.href = `${link.href.split("?")[0]}?nonce=${Date.now()}`;
    again.addEventListener("load", () => { link.remove(); loaded(); });
    link.after(again);
  }))));
  await has(label, "color", "rgb(2, 0, 0)");
  await has(label, "margin-top", "12px");
  await has(badge, "color", "rgb(4, 0, 0)");
  // Edits after that arrive in the new ones.
  app.edit("rgb(4, 0, 0)", "rgb(5, 0, 0)", "Library/Badge.module.css");
  await has(badge, "color", "rgb(5, 0, 0)");
  await shows(label, "label 21!");

  expect(await page.evaluate(() => window.isSamePage)).toBe(true);
  expect(errors.splice(0).join()).toContain("oops");
});

watched("Edits to the CSS of libraries show, also after a reload", async ({ page, app, errors }) => {
  const [label, badge, late] = ["#label", "#badge", "#late"].map(id => page.locator(id));
  const has = (locator, name, value) => expect(locator).toHaveCSS(name, value, { timeout: 20_000 });
  let red = 1;
  // At the same time, because the app's bundle imports the library's.
  const editAll = async () => {
    for (const file of ["App/App.module.css", "Library/Badge.module.css", "Lazy/Late.module.css"]) app.edit(`rgb(${red}, 0, 0)`, `rgb(${red + 1}, 0, 0)`, file);
    red++;
    await showLatest();
  };
  const showLatest = async () => {
    await has(label, "color", `rgb(${red}, 0, 0)`);
    await has(badge, "color", `rgb(${red}, 0, 0)`);
  };

  // "dotnet watch" sends all earlier texts again after a reload. The last one has to win.
  for (let i = 0; i < 3; i++) await editAll();
  for (let i = 0; i < 3; i++) {
    await page.reload();
    await showLatest();
    await devToolsLoad(page);
    await page.waitForTimeout(500);
    await showLatest();
    await editAll();
  }
  await has(badge, "margin-left", "11px"); // the other files are still there

  // It wasn't loaded during the edits. What it needs can also arrive after it.
  await page.route(/WatchedBase/, async route => {
    await new Promise(resolve => setTimeout(resolve, 1000));
    await route.continue();
  });
  await page.locator("#count").click();
  await has(late, "color", `rgb(${red}, 0, 0)`);

  app.add("Library/Dot.css", "#badge { background-image: url(dot.svg); }");
  await has(badge, "background-image", /_content\/WatchedLibrary\/dot\.svg"\)$/);
  expect(errors).toEqual([]);
});

watched("A changed composes starts the app again", async ({ page, app, errors }) => {
  const label = page.locator("#label");
  const spacingIs = value => expect(label).toHaveCSS("letter-spacing", value, { timeout: 60_000 });
  const markPage = () => page.evaluate(() => { window.isSamePage = true; });
  const isSamePage = () => page.evaluate(() => window.isSamePage === true);

  await markPage();
  app.edit("color: rgb(1, 0, 0);", "color: rgb(2, 0, 0);", "App/App.module.css");
  await expect(label).toHaveCSS("color", "rgb(2, 0, 0)", { timeout: 20_000 });
  expect(await isSamePage()).toBe(true);

  // The constant gets another value, which .NET can't change in a running app.
  app.edit(".label {", ".wide { letter-spacing: 3px; }\n.wider { letter-spacing: 5px; }\n.label { composes: wide;", "App/App.module.css");
  await spacingIs("3px");
  await expect(label).toHaveClass(/^label_\w+ wide_\w+$/);
  expect(await isSamePage()).toBe(false);

  await devToolsLoad(page);
  await markPage();
  app.edit("composes: wide;", "composes: wider;", "App/App.module.css");
  await spacingIs("5px");
  await expect(label).toHaveClass(/^label_\w+ wider_\w+$/);
  expect(await isSamePage()).toBe(false);
  await expect(label).toHaveCSS("color", "rgb(2, 0, 0)");

  // While the app is stopped, scripts of the .NET SDK lose their connection and keep asking for a file.
  const others = errors.splice(0).filter(error => !/HotReload\.BrowserTools\.Config\.js|dotnet-browser-tools\/connect/.test(error));
  expect(others).toEqual([]);
});
