// Produce a dashboard integration example using disposable local bindings.
// Never read .local, credentials, the developer's inbox or a production service.
import { strict as assert } from "node:assert";
import { startLocal } from "../runtime.mjs";
import { ingestInsights } from "../src/insights.mjs";

const { runtime, url, db, dashboard } = await startLocal();
try {
  const day = 86_400_000;
  const now = Date.now();
  const date = daysAgo => new Date(now - daysAgo * day).toISOString().slice(0, 10);
  const range = { from: date(7), through: date(1) };
  const sample = { schema: 1, platform: "windows", version: "2.7.1" };
  let sequence = 0;
  const add = async (daysAgo, category, counts, data = {}) => {
    const id = (++sequence).toString(16).padStart(32, "0");
    const progress = await ingestInsights(db, { ...sample, id, category, counts, ...data }, now - daysAgo * day);
    assert.equal(progress.accepted, 1);
  };
  const usage = { installation: "b".repeat(32) };
  await add(7, "usage", { active: 1, launch: 1, studio_open: 1, illustrated: 1 }, usage);
  await add(4, "usage", { active: 1, launch: 1, pocket_open: 2, active_seconds: 420 }, usage);
  await add(4, "errors", { handled: 2 }, { feature: "storage", code: "io", fingerprint: "c".repeat(16) });
  await add(3, "performance", { frame_ontime: 97, frame_late: 3, frame_le_16ms: 97, frame_le_33ms: 3 });
  await add(1, "usage", { active: 1, launch: 1, toy_start: 1, toy_yarn: 1 }, { installation: "d".repeat(32) });

  const id = "11111111-1111-4111-8111-111111111111";
  const duplicate = "22222222-2222-4222-8222-222222222222";
  for (const input of [
    { id, kind: "idea", subject: "Reading nook", message: "Synthetic example. Could my pet rest by a book?",
      email: "reader@example.invalid", technical: { version: sample.version, windowsBuild: 26100, mode: "2d" } },
    { id: duplicate, kind: "idea", subject: "Books", message: "Synthetic example. A tiny book for Moss." }
  ]) {
    const result = await fetch(url.origin + "/v1/contact", { method: "POST",
      headers: { "Content-Type": "application/json" }, body: JSON.stringify(input) });
    assert.equal(result.status, 201);
    assert.equal((await result.json()).saved, true);
  }
  assert.ok(await dashboard.groupTickets({ id: duplicate, duplicateOf: id }));
  assert.ok(await dashboard.setTicketStatus({ id, status: "investigating" }));
  const fixture = JSON.parse(JSON.stringify({
    synthetic: true, utcDate: date(0), inputs: { id, range },
    results: {
      ticketSummary: await dashboard.ticketSummary(),
      listTickets: await dashboard.listTickets({}), listGroups: await dashboard.listGroups({}),
      getTicket: await dashboard.getTicket({ id }), insightsRange: await dashboard.insightsRange(range)
    }
  }));
  const result = fixture.results;
  assert.equal(result.ticketSummary.total, 2);
  assert.equal(result.ticketSummary.deliveryEnabled, false);
  assert.equal(result.listGroups.items[0].size, 2);
  assert.equal(result.getTicket.attempts, 0);
  assert.equal(result.insightsRange.usage.launch, 3);
  assert.equal(result.insightsRange.dailyMetrics.length, 4);
  assert.doesNotMatch(JSON.stringify(fixture), /installation_hash|batch_hash|request_hash|screenshot_key/);
  console.log(JSON.stringify(fixture, null, 2));
} finally {
  await runtime.dispose();
}
