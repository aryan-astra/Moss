import assert from "node:assert/strict";
import { execFile } from "node:child_process";
import { mkdtemp, realpath, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { basename, dirname, join } from "node:path";
import { promisify } from "node:util";
import { startLocal } from "../runtime.mjs";

// Optional Windows checks are launched by the harness against this disposable
// instance. No saved drafts, credentials, provider bindings or persistent DB.
const { runtime, url, db, dashboard } = await startLocal();
const plain = object => JSON.parse(JSON.stringify(object));
try {
  assert.equal(url.hostname, "127.0.0.1");
  const http = (path, input) => fetch(url.origin + "/v1/" + path, {
    method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(input)
  });
  const worker = await runtime.getWorker("moss-support");
  assert.equal((await fetch(url.origin + "/v1/inbox")).status, 404);
  assert.equal((await fetch(url.origin + "/v1/contact")).status, 405);
  assert.deepEqual(plain(await dashboard.listTickets({})), { items: [], nextCursor: null });

  for (const [name, exe] of [["Windows", process.env.MOSS_CHECKS_EXE], ["Linux", process.env.MOSS_LINUX_CHECKS_EXE]]) {
    if (!exe) continue;
    const platform = name.toLowerCase();
    const { stdout } = await promisify(execFile)(exe, ["--support-local-checks"], {
      windowsHide: true, timeout: 45000, env: {
        ...process.env, MOSS_SERVICE_URL: url.origin, MOSS_EPHEMERAL_CHECK: "1"
      }
    });
    const id = stdout.trim();
    assert.match(id, /^[a-f0-9-]{36}$/);
    const detail = plain(await dashboard.getTicket({ id }));
    assert.equal(detail.subject, "Synthetic " + name + " test");
    assert.equal(detail.platform, platform);
    assert.equal((await dashboard.ticketSummary({ platform })).total, 1);
    assert.equal(detail.message, "One message.\r\nSecond line.");
    assert.equal(detail.mode, "2d");
    assert.equal(detail.notificationState, "queued");
    assert.equal(detail.attempts, 0);
    assert.equal(detail.hasAttachment, platform === "windows");
    assert.equal(JSON.stringify(detail).includes("synthetic-private-name"), false);
    if (detail.hasAttachment) {
      const attachment = await dashboard.getAttachment({ id });
      assert.equal(attachment.headers.get("content-type"), "image/png");
      assert.ok((await attachment.arrayBuffer()).byteLength > 50);
    }
    const report = plain(await dashboard.insights(1, platform));
    assert.equal(report.daily[0].activeInstallations, 1);
    assert.equal(report.usage.launch, undefined);
    assert.equal(report.usage.studio_open, 1);
    assert.equal(report.errors.handled, 1);
    assert.equal(report.errorGroups[0].feature, "storage");
    assert.equal(report.performance.frame_ontime, 1);
    assert.equal(report.performance.startup_le_500ms, 1);
    assert.equal(report.performance.ram_le_128mb, 1);
    assert.doesNotMatch(JSON.stringify(report), /synthetic|noreply|private-data|installation_hash/i);
    assert.ok(await dashboard.deleteTicket({ id }));
    assert.equal(await dashboard.getTicket({ id }), null);
    console.log(name + " client, independent opt-ins and private report passed.");
  }

  const id = crypto.randomUUID();
  const draft = { id, kind: "idea", subject: "Check", message: "Synthetic ticket",
    screenshot: { mime: "image/png",
      base64: "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/w8AAgMBAJ+bKz8AAAAASUVORK5CYII=" } };
  for (const duplicate of [false, true]) {
    const response = await http("contact", draft);
    assert.equal(response.status, duplicate ? 200 : 201);
    assert.deepEqual(await response.json(), { id, saved: true, duplicate });
  }
  assert.equal((await http("contact", { ...draft, message: "Changed" })).status, 409);
  const list = plain(await dashboard.listTickets({ limit: 1 }));
  const summary = plain(await dashboard.ticketSummary());
  assert.equal(summary.total, 1);
  assert.equal(summary.deliveryEnabled, false);
  assert.equal(summary.byNotification.queued, 1);
  assert.equal(list.items.length, 1);
  assert.equal(list.items[0].id, id);
  assert.ok(!("subject" in list.items[0]));
  assert.ok(await dashboard.setTicketStatus({ id, status: "investigating" }));
  assert.equal((await dashboard.getTicket({ id })).status, "investigating");
  const picture = await dashboard.getAttachment({ id });
  assert.equal(picture.status, 200);
  assert.equal(picture.headers.get("cache-control"), "private, no-store");
  assert.equal(Buffer.from(await picture.arrayBuffer()).toString("base64"), draft.screenshot.base64);

  const usage = { schema: 1, id: crypto.randomUUID().replaceAll("-", ""), category: "usage",
    version: "2.7.1", platform: "windows", installation: "a".repeat(32), counts: { launch: 1, active: 1 } };
  for (const accepted of [1, 0]) {
    const response = await http("insights", usage);
    assert.equal(response.status, 200);
    assert.deepEqual(await response.json(), { accepted });
  }
  assert.equal((await http("insights", { ...usage, message: "do not store" })).status, 400);
  assert.equal((await dashboard.insights(7)).usage.launch, 1);
  const today = new Date().toISOString().slice(0, 10);
  const range = plain(await dashboard.insightsRange({ from: today, through: today }));
  assert.equal(range.dailyMetrics[0].usage.launch, 1);
  for (const [index, platform] of ["macos", "android", "linux"].entries()) {
    const counts = { launch: index + 2, active: 1 };
    assert.deepEqual(await (await http("insights", { ...usage, platform, counts })).json(), { accepted: 1 });
    const other = await dashboard.insightsRange({ from: today, through: today, platform });
    assert.equal(other.platform, platform);
    assert.equal(other.usage.launch, counts.launch);
    assert.equal((await dashboard.ticketSummary({ platform })).total, 0);
  }
  assert.equal((await dashboard.insights(1)).usage.launch, 1);
  assert.equal((await worker.scheduled()).outcome, "ok");
  assert.equal((await dashboard.getTicket({ id })).attempts, 0);
  await db.prepare("UPDATE contacts SET expires_at = 0 WHERE id = ?").bind(id).run();
  assert.equal(await dashboard.getTicket({ id }), null);
  assert.equal((await worker.scheduled()).outcome, "ok");
  assert.equal((await dashboard.ticketSummary()).total, 0);
  for (const table of ["contacts", "mail_outbox", "contact_uploads"])
    assert.equal(await db.prepare("SELECT COUNT(*) AS n FROM " + table).first("n"), 0);
  const bucket = await runtime.getR2Bucket("ATTACHMENTS", "moss-support");
  assert.equal((await bucket.list()).objects.length, 0);

  let status;
  for (let i = 0; i < 10 && status !== 429; i++) status = (await http("contact", {})).status;
  assert.equal(status, 429);
  console.log("Worker HTTP, D1, R2, private RPC, rate limiting, disabled mail and retention passed.");
} finally {
  await runtime.dispose();
}

// A new preview can still read the prior receipt, without reapplying schema
// changes or re-enqueuing mail. Keep this isolated from the developer inbox.
const parent = await realpath(tmpdir());
const statePath = await mkdtemp(join(parent, "moss-worker-test-"));
try {
  const id = crypto.randomUUID();
  const draft = { id, subject: "Restart", message: "Synthetic", kind: "question" };
  for (const expected of [201, 200]) {
    const local = await startLocal({ statePath });
    try {
      const response = await fetch(local.url.origin + "/v1/contact", {
        method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(draft)
      });
      assert.equal(response.status, expected);
      assert.equal((await response.json()).duplicate, expected === 200);
      assert.equal((await local.dashboard.getTicket({ id })).attempts, 0);
      assert.equal(await local.db.prepare("SELECT COUNT(*) AS n FROM mail_outbox").first("n"), 1);
    } finally { await local.runtime.dispose(); }
  }
  console.log("Local restart retained exactly one ticket and one pending notification.");
} finally {
  const target = await realpath(statePath);
  if (dirname(target) === parent && basename(target).startsWith("moss-worker-test-") && target === statePath)
    await rm(target, { recursive: true, maxRetries: 3 });
}
