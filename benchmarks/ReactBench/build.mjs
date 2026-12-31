// Builds the app as it would be published: minified, React's production version, and compressed with Brotli.
import { cpSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { brotliCompressSync } from "node:zlib";
import { build } from "esbuild";

const here = file => fileURLToPath(new URL(file, import.meta.url));
const output = here("../../artifacts/benchmarks/React/wwwroot/");

rmSync(output, { recursive: true, force: true });
mkdirSync(output, { recursive: true });
await build({
  entryPoints: [here("main.jsx")],
  outfile: `${output}main.js`,
  bundle: true,
  minify: true,
  format: "esm",
  jsx: "automatic",
  define: { "process.env.NODE_ENV": '"production"' },
});
cpSync(here("index.html"), `${output}index.html`);
for (const file of ["main.js", "index.html"]) writeFileSync(`${output}${file}.br`, brotliCompressSync(readFileSync(output + file)));
