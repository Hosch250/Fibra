import * as vscode from "vscode";
import { RenameRequest, State, type LanguageClient } from "vscode-languageclient/node";

const id = "csharp-rename";
const documentSelector = [{ language: "csharp", scheme: "file" }];

/**
 * Renames that start in a .cs file, and change .csxm files too. The server says no to all others, and then VS Code asks the
 * C# extension. That only works when the server is asked first, which is whoever registered last. So this registers again
 * when the C# extension has, and for each .cs file that the user goes to, because that extension can restart its server.
 */
export function registerCSharpRename(client: LanguageClient): vscode.Disposable {
  const feature = client.getFeature(RenameRequest.method);
  const register = (): void => {
    if (!client.isRunning()) return;
    feature.unregister(id);
    feature.register({ id, registerOptions: { documentSelector, prepareProvider: true } as { documentSelector: typeof documentSelector } });
  };
  void waitForCSharp().then(register);
  return vscode.Disposable.from(
    client.onDidChangeState(({ newState }) => { if (newState === State.Running) register(); }),
    vscode.window.onDidChangeActiveTextEditor(editor => { if (editor?.document.languageId === "csharp") register(); }));
}

async function waitForCSharp(): Promise<void> {
  try {
    const csharp = await vscode.extensions.getExtension<{ initializationFinished?(): Promise<void> }>("ms-dotnettools.csharp")?.activate();
    await csharp?.initializationFinished?.();
  } catch {
    // It reports its own problems.
  }
}
