// Shows where the time of one step goes: node benchmarks/profile.mjs <part of a scenario's name>
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";
import { installMeasuring } from "./in-page.mjs";
import { scenarios } from "./scenarios.mjs";
import { serve } from "./server.mjs";

const { chromium } = createRequire(new URL("../tests/browser/package.json", import.meta.url))("@playwright/test");
const REPEATS = 10;
const scenario = scenarios.find(({ name }) => name.toLowerCase().includes((process.argv[2] ?? "").toLowerCase()));

const browser = await chromium.launch({ channel: process.env.FIBRA_BROWSER || undefined });
for (const app of ["Fibra", "React", "Blazor"]) {
  const server = await serve(fileURLToPath(new URL(`../artifacts/benchmarks/${app}/wwwroot`, import.meta.url)));
  const context = await browser.newContext();
  const page = await context.newPage();
  await page.goto(`${server.url}#${scenario.page}`);
  await page.waitForSelector("#app button, #app input");
  await page.evaluate(installMeasuring);
  const session = await context.newCDPSession(page);
  await session.send("Profiler.enable");
  await session.send("Profiler.setSamplingInterval", { interval: 100 });
  const totals = new Map();
  for (let i = -5; i < REPEATS; i++) {
    for (const each of scenario.prepare) await page.evaluate(each => window.measure(each), each);
    if (scenario.before) await page.evaluate(scenario.before);
    if (i >= 0) await session.send("Profiler.start");
    await page.evaluate(each => window.measure(each), scenario.step);
    if (i >= 0) add(totals, (await session.send("Profiler.stop")).profile);
  }
  console.log(`\n${app}: ${scenario.name}, ms per step`);
  for (const [name, time] of [...totals].sort((a, b) => b[1] - a[1]).slice(0, 14)) console.log(`${(time / REPEATS / 1000).toFixed(2).padStart(8)}  ${name}`);
  await context.close();
  server.close();
}
await browser.close();

/** Adds up the time in each function, with all of WebAssembly as one. */
function add(totals, { nodes, samples, timeDeltas }) {
  const byId = new Map(nodes.map(node => [node.id, node.callFrame]));
  samples.forEach((id, i) => {
    const { functionName, url } = byId.get(id);
    if (functionName === "(idle)" || functionName === "(program)") return;
    const name = url.startsWith("wasm:") || url.endsWith(".wasm") ? ".NET (WebAssembly)" : `${functionName || "(no name)"} ${url.split("/").at(-1)}`;
    totals.set(name, (totals.get(name) ?? 0) + timeDeltas[i]);
  });
}
