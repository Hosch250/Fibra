import { fileURLToPath } from "node:url";

/** The apps that the tests open, each on a port of its own. */
export const apps = {
  app: { project: "tests/browser/app", port: 5411 },
  lazy: { project: "samples/Lazy/App", port: 5412 },
  routes: { project: "samples/Routes", port: 5413 },
  editor: { project: "samples/Editor", port: 5416 },
  menu: { project: "samples/Menu", port: 5417 },
};

export const repo = fileURLToPath(new URL("../../", import.meta.url));
export const publishFolder = name => `artifacts/browser/${name}`;
export const urlOf = name => `http://127.0.0.1:${apps[name].port}/`;
