import * as fs from "node:fs";
import * as path from "node:path";
import * as vscode from "vscode";

export interface App {
  name: string;
  folder: string;
  url: string;
  /** Whether launchSettings.json has the address. Otherwise the app has to be told. */
  hasProfile: boolean;
}

/** Libraries and tests use Microsoft.NET.Sdk. */
const appSdk = /<Project\s[^>]*Sdk="(Fibra\.Sdk|Microsoft\.NET\.Sdk\.WebAssembly)["/]/i;

/** The app that the open file belongs to. Otherwise the only one, or the one that the user picks. */
export async function chooseApp(): Promise<App | undefined> {
  const files = await vscode.workspace.findFiles("**/*.csproj", "**/{bin,obj,node_modules}/**");
  const projects = files.map(file => file.fsPath).filter(file => appSdk.test(fs.readFileSync(file, "utf8")));
  if (projects.length === 0) {
    void vscode.window.showErrorMessage("There's no Fibra app in this folder.");
    return undefined;
  }
  const open = vscode.window.activeTextEditor?.document.uri.fsPath ?? "";
  const project = projects.find(file => open.startsWith(path.dirname(file) + path.sep)) ?? (projects.length === 1 ? projects[0] : await pick(projects));
  return project ? readApp(project) : undefined;
}

async function pick(projects: string[]): Promise<string | undefined> {
  const items = projects.map(file => ({ label: path.parse(file).name, description: vscode.workspace.asRelativePath(file), file }));
  return (await vscode.window.showQuickPick(items, { placeHolder: "Which app do you want to run?" }))?.file;
}

export function readApp(project: string): App {
  const folder = path.dirname(project);
  const url = profileUrl(path.join(folder, "Properties", "launchSettings.json"));
  return { name: path.parse(project).name, folder, url: url ?? `http://localhost:${portFor(folder)}`, hasProfile: url !== undefined };
}

/** The address in the first profile that has one, like "dotnet watch" uses it. */
function profileUrl(file: string): string | undefined {
  try {
    const { profiles } = JSON.parse(fs.readFileSync(file, "utf8").replace(/^\uFEFF/, "")) as { profiles: Record<string, { applicationUrl?: string }> };
    const urls = Object.values(profiles).find(profile => profile.applicationUrl)?.applicationUrl?.split(";");
    return urls?.find(url => url.startsWith("http:")) ?? urls?.[0];
  } catch {
    return undefined;
  }
}

/** Always the same for an app, so that the browser keeps what the app stored. */
function portFor(folder: string): number {
  return 5100 + [...folder].reduce((sum, character) => (sum * 31 + character.charCodeAt(0)) % 200, 0);
}
