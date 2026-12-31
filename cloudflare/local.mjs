import { spawn } from "node:child_process";
import { once } from "node:events";
import { access } from "node:fs/promises";
import { fileURLToPath } from "node:url";
import { localState, startLocal } from "./runtime.mjs";

const [mode, option] = process.argv.slice(2);
const preview = mode === "--preview";
const inbox = mode === "--inbox";
const check = preview && option === "--smoke-test";
const exe = fileURLToPath(new URL("../artifacts/SupportQA/Moss-Windows-local.exe", import.meta.url));

async function inspect(dashboard) {
  if (option) {
    if (!/^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$/.test(option))
      throw new Error("Expected one receipt ID.");
    const ticket = await dashboard.getTicket({ id: option });
    // Escape terminal controls in user text. Never send contact bodies to logs.
    console.log(ticket ? JSON.stringify(ticket, null, 2) : "Receipt missing or expired.");
    return;
  }
  const page = await dashboard.listTickets({ limit: 25 });
  const { total } = await dashboard.ticketSummary();
  console.log("Showing", page.items.length, "of", total, "local tickets. Email delivery is disabled.");
  for (const row of page.items)
    console.log(row.id, new Date(row.createdAt).toISOString(), row.kind, row.status,
      row.hasAttachment ? "with image" : "");
  if (!page.items.length) console.log("No local tickets.");
  console.log("Local Windows reports over 30 UTC days");
  console.log(JSON.stringify(await dashboard.insights(30), null, 2));
}

async function main() {
  if ((mode && !preview && !inbox) || (preview && option && !check) || process.argv.length > 4)
    throw new Error("Expected start, preview or inbox [receipt ID].");
  if (preview) {
    if (process.platform !== "win32") throw new Error("This preview needs Windows.");
    await access(exe).catch(() => { throw new Error("Build the local Windows preview first."); });
  }
  const port = Number(process.env.MOSS_LOCAL_PORT ?? 8787);
  if (!Number.isInteger(port) || port < 1024 || port > 65535) throw new Error("Invalid local port.");
  const { runtime, url, dashboard } = await startLocal({
    port: mode ? 0 : port, statePath: check ? undefined : localState
  });
  let timer;
  try {
    const worker = await runtime.getWorker("moss-support");
    const cleanup = async () => {
      if ((await worker.scheduled()).outcome !== "ok") throw new Error("Local cleanup failed.");
    };
    await cleanup();
    if (inbox) return await inspect(dashboard);
    // Local housekeeping runs only while this process is active.
    timer = setInterval(() => cleanup().catch(() => console.warn("Local cleanup will retry.")), 3600_000);
    console.log("Local Moss service ready at " + url.origin + ". Email delivery disabled.");
    const stopped = new Promise(resolve => {
      process.once("SIGINT", resolve);
      process.once("SIGTERM", resolve);
    });
    if (preview) {
      const args = check ? ["--smoke-test"] : ["--studio", "--support-preview"];
      const child = spawn(exe, args, {
        env: { ...process.env, MOSS_SERVICE_URL: url.origin },
        windowsHide: check, stdio: "ignore"
      });
      const [code] = await Promise.race([once(child, "exit"), stopped.then(() => [0])]);
      if (code === 2) throw new Error("Exit the existing Moss from its tray menu, then start this preview again.");
      if (code !== 0) throw new Error("The local Moss preview closed unexpectedly.");
    } else {
      console.log("Press Ctrl+C to stop.");
      await stopped;
    }
  } finally {
    clearInterval(timer);
    await runtime.dispose();
  }
}

main().catch(error => {
  console.error("Moss local service:", String(error.message).split(/\r?\n/)[0].slice(0, 200));
  process.exitCode = 1;
});
