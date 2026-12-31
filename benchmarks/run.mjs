// Compares published apps: node benchmarks/run.mjs [part of a scenario's name]. README.md says how to publish them.
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";
import { installMeasuring } from "./in-page.mjs";
import { scenarios } from "./scenarios.mjs";
import { serve } from "./server.mjs";

const { chromium } = createRequire(new URL("../tests/browser/package.json", import.meta.url))("@playwright/test");
const folder = name => fileURLToPath(new URL(`../artifacts/benchmarks/${name}/wwwroot`, import.meta.url));

const ROUNDS = Number(process.env.ROUNDS ?? 2); // each in new pages, and the apps take turns
const WARM_UPS = 5; // .NET compiles code that runs often, so the first ones are slower
const REPEATS = 8;

const filter = process.argv[2]?.toLowerCase() ?? "";
const chosen = scenarios.filter(({ name }) => name.toLowerCase().includes(filter));
const median = values => values.toSorted((a, b) => a - b)[Math.floor(values.length / 2)];

async function open(browser, url) {
  const context = await browser.newContext();
  const page = await context.newPage();
  const session = await context.newCDPSession(page);
  await session.send("Network.enable");
  let bytes = 0;
  session.on("Network.loadingFinished", event => { bytes += event.encodedDataLength; });
  page.on("pageerror", error => { throw error; });
  await page.addInitScript(() => new MutationObserver((_, observer) => {
    if (!document.querySelector("#app button, #app input")) return;
    observer.disconnect();
    window.firstRender = performance.now();
  }).observe(document, { subtree: true, childList: true }));
  await page.goto(url);
  await page.waitForFunction(() => window.firstRender);
  await page.evaluate(installMeasuring);
  return { page, context, session, bytes: () => bytes };
}

async function runScenario(page, { prepare, step, before, slow }) {
  const times = [];
  const [warmUps, repeats] = slow ? [1, 2] : [WARM_UPS, REPEATS];
  for (let i = 0; i < warmUps + repeats; i++) {
    for (const each of prepare) await page.evaluate(each => window.measure(each), each);
    if (before) await page.evaluate(before);
    const time = await page.evaluate(each => window.measure(each), step);
    if (i >= warmUps) times.push(time);
  }
  return times;
}

function firstDifference(a, b) {
  const i = [...a].findIndex((letter, i) => letter !== b[i]);
  return [a, b].map(text => text.slice(Math.max(0, i - 60), i + 60)).join("\n");
}

async function readMemory({ page, session }) {
  await session.send("HeapProfiler.collectGarbage");
  const js = await page.evaluate(() => performance.memory.usedJSHeapSize);
  const wasm = await page.evaluate(() => globalThis.getDotnetRuntime?.(0).Module.HEAPU8.length ?? 0);
  return (js + wasm) / 1e6;
}

const browser = await chromium.launch({ channel: process.env.FIBRA_BROWSER || undefined, args: ["--enable-precise-memory-info"] });
const apps = await Promise.all(["Fibra", "React", "Blazor"].map(async name => ({ name, server: await serve(folder(name)), times: {}, start: [], bytes: 0, memory: {} })));
const shown = {};
try {
  for (let round = 0; round < ROUNDS; round++) {
    for (const app of round % 2 ? apps.toReversed() : apps) {
      for (const name of new Set(chosen.map(({ page }) => page))) {
        const opened = await open(browser, `${app.server.url}#${name}`);
        const { page, context } = opened;
        if (name === "rows") {
          app.start.push(await page.evaluate(() => window.firstRender));
          app.bytes = opened.bytes();
          if (!round) app.memory.start = await readMemory(opened);
        }
        for (const scenario of chosen.filter(({ page }) => page === name)) {
          const start = Date.now();
          (app.times[scenario.name] ??= []).push(...await runScenario(page, scenario));
          console.error(`${app.name}, round ${round + 1}: ${scenario.name} (${((Date.now() - start) / 1000).toFixed(1)} s)`);
          // The apps must show the same, or the comparison means nothing.
          const text = await page.evaluate(() => window.describe(document.querySelector("#app")));
          const other = shown[scenario.name + round] ??= text;
          if (other !== text) console.error(firstDifference(other, text));
          if (other !== text) throw new Error(`"${scenario.name}" doesn't show the same in all apps.`);
        }
        if (name === "rows" && !round) app.memory.end = await readMemory(opened);
        await context.close();
      }
    }
  }
} finally {
  await browser.close();
  for (const { server } of apps) server.close();
}

const line = (name, read, unit, digits = 1) => {
  const [fibra, ...others] = apps.map(read);
  return `| ${name} | ${[fibra, ...others].map(value => `${value.toFixed(digits)} ${unit}`).join(" | ")} | ${others.map(other => (fibra / other).toFixed(2)).join(" | ")} |`;
};
const range = times => { const all = times.map(({ update }) => update); return `${Math.min(...all).toFixed(1)}–${Math.max(...all).toFixed(1)}`; };
console.log("| | Fibra | React | Blazor | Fibra / React | Fibra / Blazor |\n|---|---|---|---|---|---|");
for (const { name } of chosen) console.log(line(name, app => median(app.times[name].map(({ update }) => update)), "ms"));
if (apps[0].start.length) {
  console.log(line("Download, compressed", app => app.bytes / 1e6, "MB", 2));
  console.log(line("Start, from this computer", app => median(app.start), "ms", 0));
  console.log(line("Memory at the start", app => app.memory.start, "MB"));
  console.log(line("Memory after all steps with rows", app => app.memory.end, "MB"));
}
console.log("\nLowest and highest, and the median with layout:");
for (const { name } of chosen) console.log(`${name}: ${apps.map(app => `${app.name} ${range(app.times[name])}, ${median(app.times[name].map(({ total }) => total)).toFixed(1)}`).join("; ")}`);
