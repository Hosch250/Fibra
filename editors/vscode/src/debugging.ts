import * as vscode from "vscode";
import { chooseApp, readApp } from "./appProject";
import { registerAppServer, startApp } from "./appServer";

/** Connects VS Code's browser debugger to that of .NET, which is in the app's development server. */
const inspectUri = "{wsProtocol}://{url.hostname}:{url.port}/_framework/debug/ws-proxy?browser={browserInspectUri}";
const basics = { type: "fibra", request: "launch", name: "Fibra app" };

/**
 * F5 for apps (spec 6.6). C# Dev Kit would start the app's .dll outside of a browser. So this runs "dotnet watch", which also
 * brings hot reload, and starts the browser debugger that comes with VS Code.
 */
export function registerDebugging(): vscode.Disposable {
  return vscode.Disposable.from(
    registerAppServer(),
    vscode.debug.registerDebugConfigurationProvider("fibra", { resolveDebugConfiguration: resolve }),
    // The list of what can be started, for folders without a launch.json.
    vscode.debug.registerDebugConfigurationProvider("fibra", { provideDebugConfigurations: () => [basics] },
      vscode.DebugConfigurationProviderTriggerKind.Dynamic),
  );
}

/** Without a launch.json, the configuration is empty. The result undefined ends the start without a message. */
async function resolve(folder: vscode.WorkspaceFolder | undefined, config: vscode.DebugConfiguration): Promise<vscode.DebugConfiguration | undefined> {
  const project = config.project?.replace("${workspaceFolder}", folder?.uri.fsPath ?? "");
  const app = project ? readApp(project) : await chooseApp();
  if (!app || !await startApp(app)) return undefined;
  const browser = config.browser ?? (process.platform === "win32" ? "edge" : "chrome");
  return {
    type: browser === "edge" ? "msedge" : "chrome",
    request: "launch",
    name: config.name || basics.name,
    url: app.url,
    webRoot: app.folder,
    inspectUri,
    noDebug: config.noDebug,
    fibraApp: app.folder,
  };
}
