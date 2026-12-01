import { readFile, writeFile } from "node:fs/promises";

const template = await readFile(new URL("../public/web.config", import.meta.url), "utf8");
await writeFile(new URL("../dist/web.config", import.meta.url), template, "utf8");
console.log("IIS: dist/web.config preparado para servir la aplicación estática sin proxy de API.");
