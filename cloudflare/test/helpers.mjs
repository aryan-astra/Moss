// A real in-memory SQLite engine under a small D1 facade. No remote bindings.
import { DatabaseSync } from "node:sqlite";
import { readFileSync, readdirSync } from "node:fs";

class Statement {
  constructor(db, sql, args = []) {
    this.db = db;
    this.sql = sql;
    this.args = args;
  }

  bind(...args) { return new Statement(this.db, this.sql, args); }

  execute() {
    const stmt = this.db.prepare(this.sql);
    const before = this.db.prepare("SELECT total_changes() n").get().n;
    const results = stmt.all(...this.args).map(row => ({ ...row }));
    const meta = this.db.prepare("SELECT changes() AS changes, last_insert_rowid() AS last_row_id, total_changes() AS total").get();
    return {
      success: true, results,
      meta: { changes: before === meta.total ? 0 : meta.changes, last_row_id: meta.last_row_id }
    };
  }

  async run() { return this.execute(); }
  async all() { return this.execute(); }
  async first(column) {
    const row = this.execute().results[0];
    if (!row) return null;
    return column === undefined ? row : row[column];
  }
}

const dir = new URL("../migrations/", import.meta.url);
const migrations = readdirSync(dir).filter(f => f.endsWith(".sql")).sort();

export function migrationSql(name) {
  return readFileSync(new URL(name, dir), "utf8");
}

export function makeEnv({ throughMigration = migrations.at(-1) } = {}) {
  if (!migrations.includes(throughMigration)) throw new Error("Unknown test migration");
  const db = new DatabaseSync(":memory:");
  db.exec("PRAGMA foreign_keys = ON");
  for (const name of migrations) {
    db.exec(migrationSql(name));
    if (name === throughMigration) break;
  }
  const objects = new Map();
  return {
    DB: {
      prepare(sql) { return new Statement(db, sql); },
      async exec(sql) { db.exec(sql); },
      async batch(queries) {
        db.exec("BEGIN");
        try {
          const results = queries.map(s => s.execute());
          db.exec("COMMIT");
          return results;
        } catch (error) {
          db.exec("ROLLBACK");
          throw error;
        }
      },
      close() { db.close(); }
    },
    ATTACHMENTS: {
      async put(key, value, options = {}) {
        const data = await new Response(value).arrayBuffer();
        objects.set(key, { key, size: data.byteLength, data, httpMetadata: options.httpMetadata ?? {} });
        return { key, size: data.byteLength };
      },
      async get(key) {
        const stored = objects.get(key);
        if (!stored) return null;
        return { ...stored, body: new Response(stored.data).body,
          async arrayBuffer() { return stored.data.slice(0); },
          writeHttpMetadata(headers) {
            if (stored.httpMetadata.contentType) headers.set("Content-Type", stored.httpMetadata.contentType);
          }
        };
      },
      async head(key) { return objects.get(key) ?? null; },
      async list() { return { objects: [...objects.values()], truncated: false }; },
      async delete(keys) { for (const key of Array.isArray(keys) ? keys : [keys]) objects.delete(key); }
    }
  };
}
