// Serveur sur ce PC, avec une vraie base SQLite en mémoire, pour essayer sans Cloudflare : node serveur/local.mjs [port]
import { createServer } from "node:http";
import { readFileSync } from "node:fs";
import { DatabaseSync } from "node:sqlite";
import worker from "./worker.js";

export function environnement(limites = { PARTAGES: 10, IMPORTS: 60 }) {
  const base = new DatabaseSync(":memory:");
  base.exec(readFileSync(new URL("schema.sql", import.meta.url), "utf8"));
  const DB = { prepare: (sql) => ({ bind: (...v) => ({ first: async () => base.prepare(sql).get(...v) ?? null, run: async () => base.prepare(sql).run(...v) }) }) };
  const limite = (max) => { const n = {}; return { limit: async ({ key }) => ({ success: (n[key] = (n[key] ?? 0) + 1) <= max }) }; };
  return { base, env: { DB, PARTAGES: limite(limites.PARTAGES), IMPORTS: limite(limites.IMPORTS) } };
}

if (process.argv[1]?.endsWith("local.mjs")) {
  const port = Number(process.argv[2] ?? 8787);
  const { env } = environnement();
  createServer(async (req, res) => {
    const morceaux = [];
    for await (const m of req) morceaux.push(m);
    const corps = req.method === "POST" ? Buffer.concat(morceaux) : undefined;
    const r = await worker.fetch(new Request(`http://127.0.0.1:${port}${req.url}`, { method: req.method, headers: req.headers, body: corps }), env);
    res.writeHead(r.status, Object.fromEntries(r.headers)).end(await r.text());
  }).listen(port, "127.0.0.1", () => console.log(`http://127.0.0.1:${port}`));
}
