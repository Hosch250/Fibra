// Makes the .vsix file, with the version and the license that the rest of the repo has. The extension is called "vscode",
// because its full name has the publisher too: fibra.vscode. The file says fibra by itself.
import fs from "node:fs";
import { spawnSync } from "node:child_process";

const version = fs.readFileSync("../../src/Fibra.Sdk/Sdk/Fibra.Version.props", "utf8").match(/<FibraVersion>(.+)<\/FibraVersion>/)[1];
fs.copyFileSync("../../LICENSE", "LICENSE");
const { status } = spawnSync(process.execPath, ["node_modules/@vscode/vsce/vsce", "package", version, "--no-update-package-json", "--no-git-tag-version", "--no-dependencies", "--out", `fibra-vscode-${version}.vsix`], { stdio: "inherit" });
process.exit(status ?? 1);
