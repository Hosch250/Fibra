// Serves a published app: node serve.mjs <folder> <port>. Like the server of a real one, it answers other addresses with index.html.
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { extname, join, normalize } from "node:path";

const [folder, port] = process.argv.slice(2);
const TYPES = { ".html": "text/html", ".js": "text/javascript", ".css": "text/css", ".json": "application/json", ".wasm": "application/wasm" };

createServer(async (request, response) => {
  const path = normalize(decodeURIComponent(new URL(request.url, "http://localhost").pathname));
  const file = path.endsWith("/") || path.endsWith("\\") || extname(path) === "" ? "index.html" : path;
  try {
    const content = await readFile(join(folder, file));
    response.writeHead(200, { "Content-Type": TYPES[extname(file)] ?? "application/octet-stream" }).end(content);
  } catch { response.writeHead(404).end(); }
}).listen(Number(port), "127.0.0.1");
