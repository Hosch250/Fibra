// Publishes the apps, for "npm run test:published". One after the other, because they build the same projects.
import { spawnSync } from "node:child_process";
import { rmSync } from "node:fs";
import { apps, publishFolder, repo } from "./apps.mjs";

for (const [name, { project }] of Object.entries(apps)) {
  rmSync(repo + publishFolder(name), { recursive: true, force: true });
  const { status } = spawnSync("dotnet", ["publish", project, "-o", publishFolder(name), "-v", "q", "--nologo", "-p:UseSharedCompilation=false"],
    { cwd: repo, stdio: "inherit" });
  if (status !== 0) process.exit(status ?? 1);
}
