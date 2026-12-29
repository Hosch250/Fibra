import * as vscode from "vscode";
import type { App } from "./appProject";

/** The terminals that run apps, by the app's folder. */
const terminals = new Map<string, vscode.Terminal>();

/** Ends an app with its debugging session. */
export function registerAppServer(): vscode.Disposable {
  return vscode.Disposable.from(
    vscode.debug.onDidTerminateDebugSession(({ configuration, parentSession }) => {
      if (!parentSession) terminals.get(configuration.fibraApp)?.dispose();
    }),
    vscode.window.onDidCloseTerminal(closed => {
      for (const [folder, terminal] of terminals) if (terminal === closed) terminals.delete(folder);
    }),
  );
}

/** Returns whether the app runs. An app that already does, such as in the user's own terminal, stays as it is. */
export async function startApp(app: App): Promise<boolean> {
  if (await answers(app.url)) return true;
  terminals.get(app.folder)?.dispose();
  const terminal = vscode.window.createTerminal({
    name: app.name,
    // VS Code has "c:". The .NET SDK compares paths with their case, and builds can fail when they see both.
    cwd: app.folder.replace(/^[a-z]:/, drive => drive.toUpperCase()),
    shellPath: vscode.workspace.getConfiguration("fibra").get<string>("dotnetPath") || "dotnet",
    shellArgs: ["watch", "--non-interactive"],
    // The debugger opens the browser. And no build server, because one that already runs may remember "c:".
    env: { DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER: "1", DOTNET_CLI_USE_MSBUILD_SERVER: "0", ...(app.hasProfile ? {} : { ASPNETCORE_URLS: app.url }) },
    isTransient: true,
  });
  terminals.set(app.folder, terminal);
  terminal.show(true);

  const options = { location: vscode.ProgressLocation.Notification, cancellable: true, title: `Starting ${app.name}. Errors appear in the terminal.` };
  const hasStarted = await vscode.window.withProgress(options, (_, token) => waitFor(app, terminal, token));
  if (!hasStarted) terminal.dispose();
  return hasStarted;
}

/** As long as it takes: after an error in the code, "dotnet watch" waits for it to be corrected. */
async function waitFor(app: App, terminal: vscode.Terminal, token: vscode.CancellationToken): Promise<boolean> {
  while (!token.isCancellationRequested && terminals.get(app.folder) === terminal) {
    if (await answers(app.url)) return true;
    await new Promise(done => setTimeout(done, 300));
  }
  return false;
}

async function answers(url: string): Promise<boolean> {
  try {
    await fetch(url, { signal: AbortSignal.timeout(2000) });
    return true;
  } catch {
    return false;
  }
}
