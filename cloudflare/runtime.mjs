import { Miniflare } from "miniflare";
import { fileURLToPath } from "node:url";
import { readFile, readdir } from "node:fs/promises";

const source = new URL("./src/", import.meta.url);
const migrations = new URL("./migrations/", import.meta.url);
export const localState = fileURLToPath(new URL("./.local/", import.meta.url));

// Top-level statements start in column one. Keep indented trigger bodies
// intact. D1.exec would treat each new line as a separate query.
async function migrate(db) {
  await db.prepare("CREATE TABLE IF NOT EXISTS local_schema(name TEXT PRIMARY KEY)").run();
  const applied = await db.prepare("SELECT name FROM local_schema").all();
  for (const name of (await readdir(migrations)).filter(x => x.endsWith(".sql")).sort()) {
    if (applied.results.some(row => row.name === name)) continue;
    const sql = await readFile(new URL(name, migrations), "utf8");
    const queries = sql.replace(/^[ \t]*--.*$/gm, "").trim().split(/;[ \t]*(?:\r?\n)+(?=(?:CREATE|ALTER|INSERT|DROP)\s)/i)
      .map(statement => db.prepare(statement));
    queries.push(db.prepare("INSERT INTO local_schema(name) VALUES (?)").bind(name));
    await db.batch(queries);
  }
}

export async function startLocal({ port = 0, statePath } = {}) {
  const modules = {};
  for (const name of await readdir(source)) {
    if (name.endsWith(".mjs"))
      modules[name] = { type: "esm", contents: await readFile(new URL(name, source), "utf8") };
  }
  const modulesRoot = fileURLToPath(source);
  const compatibilityDate = "2026-12-16";
  const dev = { outboundService: { type: "fetcher", handler: () => new Response(null, { status: 403 }) } };
  const runtime = new Miniflare({
    cf: false, host: "127.0.0.1", port, enableDevRegistry: false, logRequests: false,
    telemetry: { enabled: false },
    ...(statePath ? { resourcePersistencePath: statePath } : {}),
    workers: [{
      config: {
        name: "moss-support", compatibilityDate,
        manifest: { mainModule: "worker.mjs", modulesRoot, modules },
        env: {
          DB: { type: "d1", id: "moss-support-test" },
          ATTACHMENTS: { type: "r2", name: "moss-attachments-test" },
          MAIL_ENABLED: { type: "text", value: "false" },
          CONTACT_LIMIT: { type: "rate-limit", namespace: "101", simple: { limit: 8, period: 60 } },
          INSIGHTS_LIMIT: { type: "rate-limit", namespace: "102", simple: { limit: 60, period: 60 } }
        }
      }, dev
    }, {
      // Connected solely through a local service binding. No reader HTTP handlers.
      config: {
        name: "dashboard-test", compatibilityDate,
        manifest: { mainModule: "private.mjs", modulesRoot, modules: {
          "private.mjs": { type: "esm", contents:
            "export default { fetch() { return new Response(null, { status: 404 }) } }" }
        }},
        env: { MOSS: { type: "worker", worker: "moss-support", exportName: "MossDashboard" } }
      }, dev
    }]
  });
  try {
    const url = await runtime.ready;
    const db = await runtime.getD1Database("DB", "moss-support");
    await migrate(db);
    const { MOSS } = await runtime.getBindings("dashboard-test");
    return { runtime, url, db, dashboard: MOSS };
  } catch (error) {
    await runtime.dispose();
    throw error;
  }
}
