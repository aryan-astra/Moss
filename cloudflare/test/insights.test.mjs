import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import test from 'node:test';
import { ingestInsights, pruneInsights, readInsights, readInsightsRange } from '../src/insights.mjs';
import { makeEnv, migrationSql } from './helpers.mjs';

const DAY = 86_400_000;
const NOW = Date.parse('2027-02-01T00:00:00Z');
const platforms = ['windows', 'linux', 'macos', 'android'];
const installation = '92b8b33297ae4ee094f91ac231a8637d';
const usage = {
  schema: 1, platform: 'windows', version: '2.7.1', id: '2bb16bff218449348f2df09e64c5972c',
  category: 'usage', installation, counts: { active: 1, launch: 1 },
};
const errors = {
  schema: 1, platform: 'windows', version: '2.7.1', id: 'a6e83baf28624daa9d1e08b67ac3996c',
  category: 'errors', feature: 'renderer', code: 'interop', fingerprint: '980ae17c3d943dc8',
  counts: { crash: 1, handled: 3 },
};
const performance = {
  schema: 1, platform: 'windows', version: '2.7.1', id: 'fd1a1531653141f3b052329d20be380f',
  category: 'performance', counts: { startup_gt_2000ms: 1, frame_le_16ms: 100, studio_open_le_100ms: 2,
    cpu_le_5pct: 4, ram_le_256mb: 4, frame_late: 3, frame_ontime: 97 },
};

function database(t, options) {
  const { DB } = makeEnv(options);
  t.after(() => DB.close());
  return DB;
}

function fresh(batch, changes = {}) {
  return { ...batch, id: crypto.randomUUID().replaceAll('-', ''), ...changes };
}

test('upgrading a Windows database preserves counts, retry receipts and returning installations', async t => {
  const db = database(t, { throughMigration: '0003_inbox.sql' });
  const day = '2027-01-30';
  const hash = input => createHash('sha256').update(input).digest('hex');
  await db.batch([
    db.prepare('INSERT INTO insight_receipts VALUES (?, ?)').bind(hash(`batch:${usage.id}`), day),
    db.prepare('INSERT INTO insight_activity VALUES (?, ?, ?)')
      .bind(day, usage.version, hash(`usage:2027-01:${installation}`)),
    db.prepare(`INSERT INTO insight_totals VALUES (?, ?, 'usage', 'launch', '', '', '', 7)`)
      .bind(day, usage.version),
    db.prepare(`INSERT INTO insight_totals VALUES (?, ?, 'errors', 'crash', ?, ?, ?, 2)`)
      .bind(day, errors.version, errors.feature, errors.code, errors.fingerprint),
  ]);
  await db.exec(migrationSql('0004_insights_platforms.sql'));
  assert.deepEqual(await ingestInsights(db, usage, NOW), { accepted: 0 });
  await ingestInsights(db, fresh(usage), NOW - DAY);
  assert.deepEqual(await ingestInsights(db, { ...usage, platform: 'linux' }, NOW), { accepted: 1 });
  const report = await readInsights(db, 3, NOW);
  assert.deepEqual(report, await readInsights(db, 3, NOW, 'windows'));
  assert.deepEqual(report.usage, { launch: 8 });
  assert.deepEqual(report.monthly, [{ month: '2027-01', activeInstallations: 1, returningInstallations: 1 }]);
  assert.deepEqual(report.errorGroups, [{
    version: errors.version, feature: errors.feature, code: errors.code,
    fingerprint: errors.fingerprint, crash: 2, handled: 0,
  }]);
  const linux = await readInsights(db, 3, NOW, 'linux');
  assert.deepEqual(linux.usage, { launch: 1 });
  assert.deepEqual(linux.errors, {});
  assert.equal(await db.prepare("SELECT COUNT(*) AS n FROM sqlite_schema WHERE name LIKE 'insight_%_windows'")
    .first('n'), 0);
});

test('reused identifiers, version and fingerprint stay isolated across platforms and late retries', async t => {
  const db = database(t);
  for (const [index, platform] of platforms.entries()) {
    const amount = index + 1;
    for (const batch of [
      { ...usage, platform, counts: { launch: amount, active: 1 } },
      { ...errors, platform, counts: { handled: amount } },
      { ...performance, platform, counts: { frame_late: amount } },
    ]) {
      assert.deepEqual(await ingestInsights(db, batch, NOW - 1), { accepted: 1 });
      assert.deepEqual(await ingestInsights(db, batch, NOW), { accepted: 0 });
    }
  }
  assert.equal(await db.prepare('SELECT COUNT(DISTINCT installation_hash) AS n FROM insight_activity')
    .first('n'), 4);
  assert.equal(await db.prepare('SELECT COUNT(*) AS n FROM insight_receipts').first('n'), 12);
  const range = { from: '2027-01-31', through: '2027-02-01' };
  for (const [index, platform] of platforms.entries()) {
    const amount = index + 1;
    const counts = { usage: { launch: amount }, errors: { handled: amount }, performance: { frame_late: amount } };
    const report = await readInsights(db, 2, NOW, platform);
    assert.deepEqual(report, {
      platform, ...range, days: 2, ...counts,
      daily: [{ day: range.from, activeInstallations: 1 }],
      monthly: [{ month: '2027-01', activeInstallations: 1, returningInstallations: 0 }],
      versions: [{ version: usage.version, activeByMonth: { '2027-01': 1 }, ...counts }],
      errorGroups: [{ version: errors.version, feature: errors.feature, code: errors.code,
        fingerprint: errors.fingerprint, crash: 0, handled: amount }],
      truncated: { versions: false, errorGroups: false },
    });
    const selected = await readInsightsRange(db, { ...range, platform }, NOW);
    assert.deepEqual(selected, { ...report, dailyMetrics: [{ day: range.from, ...counts }] });
    if (platform === 'windows') assert.deepEqual(selected, await readInsightsRange(db, range, NOW));
  }
});

test('only explicitly supported platform names can be written or selected', async t => {
  const db = database(t);
  const range = { from: '2027-01-31', through: '2027-02-01' };
  for (const platform of ['all', '*', 'web', 'macOS', 'linux ', '__proto__', ['windows'], {}, '', null, false]) {
    await assert.rejects(ingestInsights(db, { ...usage, platform }, NOW), RangeError);
    await assert.rejects(readInsights(db, 1, NOW, platform), RangeError);
    await assert.rejects(readInsightsRange(db, { ...range, platform }, NOW), RangeError);
  }
  await assert.rejects(ingestInsights(db, { ...usage, platform: undefined }, NOW), RangeError);
  await assert.rejects(readInsightsRange(db, { ...range, platform: undefined }, NOW), RangeError);
  await assert.rejects(readInsightsRange(db, { ...range, platform: 'linux', id: usage.id }, NOW), RangeError);
  assert.equal(await db.prepare('SELECT COUNT(*) AS n FROM insight_receipts').first('n'), 0);
});

test('completed UTC ranges preserve gaps, independent counters and window-specific returns', async t => {
  const db = database(t);
  await ingestInsights(db, usage, NOW - 3 * DAY);
  await ingestInsights(db, fresh(usage), NOW - DAY);
  await ingestInsights(db, errors, NOW - DAY);
  await ingestInsights(db, performance, NOW);
  const selected = await readInsightsRange(db, { from: '2027-01-29', through: '2027-01-31' }, NOW);
  assert.equal(selected.days, 3);
  assert.deepEqual(selected.usage, { launch: 2 });
  assert.deepEqual(selected.performance, {});
  assert.deepEqual(selected.dailyMetrics, [
    { day: '2027-01-29', usage: { launch: 1 }, errors: {}, performance: {} },
    { day: '2027-01-31', usage: { launch: 1 }, errors: errors.counts, performance: {} },
  ]);
  assert.equal(selected.monthly[0].returningInstallations, 1);
  assert.doesNotMatch(JSON.stringify(selected), /installation_hash|batch_hash/);
  const current = await readInsightsRange(db, { from: '2027-02-01', through: '2027-02-01' }, NOW);
  assert.deepEqual(current.daily, []);
  assert.equal(current.dailyMetrics[0].performance.frame_ontime, 97);
});

test('UTC ranges reject missing days, future dates, invalid dates and expired history', async t => {
  const db = database(t);
  const yesterday = '2027-01-31';
  for (const range of [null, {}, [], { from: yesterday }, { from: yesterday, through: yesterday, id: 1 },
    { from: '2027-02-01', through: yesterday }, { from: yesterday, through: '2027-02-02' },
    { from: '2027-01-00', through: yesterday }, { from: '2026-11-31', through: yesterday },
    { from: '2026-11-03', through: yesterday }, { from: '2027-01-31T00:00Z', through: yesterday }])
    await assert.rejects(readInsightsRange(db, range, NOW), RangeError);
  assert.equal((await readInsightsRange(db, { from: '2026-11-04', through: '2027-02-01' }, NOW)).days, 90);
});

test('rejects extra data, unknown codes, cross-category fields and malformed batches before writing', async t => {
  const db = database(t);
  const invalid = [
    null, [], {}, { ...usage, schema: '1' }, { ...usage, platform: 'web' },
    { ...usage, id: 'invalid' }, { ...usage, version: '1.0.0-beta' }, { ...usage, version: '65536.0.0' },
    { ...usage, version: '1.01.2' }, { ...usage, category: '__proto__' }, { ...usage, installation: undefined },
    { ...usage, installation: ['a'.repeat(32)] }, { ...usage, ip: '127.0.0.1' },
    { ...usage, email: 'tester@example.invalid' }, { ...usage, time: NOW },
    { ...usage, counts: { pet_custom: 1 } }, { ...usage, counts: { launch: 1, crash: 1 } },
    { ...usage, counts: JSON.parse('{"__proto__":1}') }, { ...usage, counts: { constructor: 1 } },
    { ...errors, message: 'private exception' }, { ...errors, stack: 'C:\\private' },
    { ...errors, installation }, { ...errors, feature: 'unknown' }, { ...errors, code: 'Exception' },
    { ...errors, fingerprint: 'arbitrary string' }, { ...errors, counts: { launch: 1 } },
    { ...performance, installation }, { ...performance, counts: { ram_mb: 42 } },
    ...[[], null, {}, 'free text'].map(counts => ({ ...usage, counts })),
    ...[0, -1, 1.1, 1_000_001, Infinity, NaN, null, '1', true, {}, []]
      .map(launch => ({ ...usage, counts: { launch } })),
  ];
  for (const batch of invalid) {
    await assert.rejects(ingestInsights(db, batch, NOW), { name: 'RangeError', message: 'Invalid insights batch' });
  }
  for (const table of ['insight_activity', 'insight_totals', 'insight_receipts']) {
    assert.equal(await db.prepare(`SELECT COUNT(*) AS n FROM ${table}`).first('n'), 0);
  }
});

test('retries are atomic, with no retained raw identifiers or links between activity and counters', async t => {
  const db = database(t);
  await db.exec(`CREATE TRIGGER fail_receipt BEFORE INSERT ON insight_receipts
                 BEGIN SELECT RAISE(ABORT, 'simulated failure'); END;`);
  await assert.rejects(ingestInsights(db, usage, NOW), /simulated failure/);
  assert.deepEqual((await readInsights(db, 1, NOW)).daily, []);
  assert.deepEqual((await readInsights(db, 1, NOW)).usage, {});
  await db.exec('DROP TRIGGER fail_receipt');

  const attempts = await Promise.all(Array.from({ length: 6 }, () => ingestInsights(db, usage, NOW)));
  assert.equal(attempts.filter(result => result.accepted === 1).length, 1);
  assert.deepEqual(await ingestInsights(db, { ...usage, counts: { launch: 9 } }, NOW + DAY), { accepted: 0 });
  const counters = { launch: 1, toy_yarn: 2, pocket_open: 3, lamp_toggle: 4, pet_f1: 5,
    pet_midnight: 6, illustrated: 7, sculpted: 8, active_seconds: 1_000_000 };
  assert.deepEqual(await ingestInsights(db, fresh(usage, { counts: counters }), NOW), { accepted: 1 });
  const report = await readInsights(db, 1, NOW);
  assert.deepEqual(report.usage, { ...counters, launch: 2 });
  const receipt = await db.prepare('SELECT * FROM insight_receipts').first();
  const activity = await db.prepare('SELECT * FROM insight_activity').first();
  const total = await db.prepare('SELECT * FROM insight_totals').first();
  assert.deepEqual(Object.keys(receipt).sort(), ['batch_hash', 'day']);
  assert.deepEqual(Object.keys(activity).sort(), ['day', 'installation_hash', 'platform', 'version']);
  assert.deepEqual(Object.keys(total).sort(),
    ['category', 'code', 'day', 'feature', 'fingerprint', 'metric', 'platform', 'total', 'version']);
  for (const value of [usage.id, installation, activity.installation_hash, receipt.batch_hash]) {
    assert.equal(JSON.stringify(report).includes(value), false);
  }
  assert.match(activity.installation_hash, /^[0-9a-f]{64}$/);
  assert.match(receipt.batch_hash, /^[0-9a-f]{64}$/);
});

test('counts distinct active and returning installations within the selected UTC month and days', async t => {
  const db = database(t);
  await ingestInsights(db, usage, NOW - 2 * DAY);
  await ingestInsights(db, fresh(usage), NOW - DAY);
  await ingestInsights(db, fresh(usage, { version: '2.8.0' }), NOW - 1);
  await ingestInsights(db, fresh(usage, { installation: 'b'.repeat(32) }), NOW - 1);
  // Even a client that reuses its pseudonym cannot link January to February.
  await ingestInsights(db, fresh(usage), NOW);
  const report = await readInsights(db, 3, NOW);
  assert.deepEqual(report.daily, [
    { day: '2027-01-30', activeInstallations: 1 },
    { day: '2027-01-31', activeInstallations: 2 },
    { day: '2027-02-01', activeInstallations: 1 },
  ]);
  assert.deepEqual(report.monthly, [
    { month: '2027-01', activeInstallations: 2, returningInstallations: 1 },
    { month: '2027-02', activeInstallations: 1, returningInstallations: 0 },
  ]);
  assert.deepEqual(report.versions.map(row => [row.version, row.activeByMonth, row.usage.launch]), [
    ['2.7.1', { '2027-01': 2, '2027-02': 1 }, 4], ['2.8.0', { '2027-01': 1 }, 1],
  ]);
  assert.equal((await readInsights(db, 2, NOW)).monthly[0].returningInstallations, 0);
  assert.equal(await db.prepare('SELECT COUNT(DISTINCT installation_hash) AS n FROM insight_activity').first('n'), 3);
});

test('groups error codes and performance buckets without requiring or inferring usage consent', async t => {
  const db = database(t);
  await ingestInsights(db, errors, NOW - DAY);
  await ingestInsights(db, fresh(errors), NOW);
  await ingestInsights(db, fresh(errors, { feature: 'update', code: 'io', counts: { handled: 2 } }), NOW);
  await ingestInsights(db, performance, NOW);
  await ingestInsights(db, fresh(performance, { version: '2.8.0', counts: { frame_late: 6 } }), NOW);
  const report = await readInsights(db, 7, NOW);
  assert.deepEqual(report.usage, {});
  assert.deepEqual(report.daily, []);
  assert.deepEqual(report.monthly, []);
  assert.deepEqual(report.performance, { ...performance.counts, frame_late: 9 });
  assert.deepEqual(report.errors, { crash: 2, handled: 8 });
  assert.deepEqual(report.errorGroups, [
    { version: '2.7.1', feature: 'renderer', code: 'interop', fingerprint: errors.fingerprint, crash: 2, handled: 6 },
    { version: '2.7.1', feature: 'update', code: 'io', fingerprint: errors.fingerprint, crash: 0, handled: 2 },
  ]);
  assert.deepEqual(report.versions[0].performance, performance.counts);
  assert.deepEqual(report.versions[1].performance, { frame_late: 6 });
  assert.deepEqual(report.truncated, { versions: false, errorGroups: false });
});

test('the 90-day window excludes expired data before cleanup and prunes all three tables', async t => {
  const db = database(t);
  for (const days of [0, 1.5, '7', 91, null, NaN]) {
    await assert.rejects(readInsights(db, days, NOW), RangeError);
  }
  for (const platform of platforms) {
    await ingestInsights(db, { ...usage, platform }, NOW - 89 * DAY - 1);
    await ingestInsights(db, fresh(usage, { platform }), NOW - 89 * DAY);
    await ingestInsights(db, fresh(usage, { platform }), NOW + DAY);
  }
  const before = await readInsights(db, 90, NOW);
  assert.equal(before.from, '2026-11-04');
  assert.equal(before.through, '2027-02-01');
  assert.deepEqual(before.usage, { launch: 1 });
  assert.deepEqual(before.daily, [{ day: '2026-11-04', activeInstallations: 1 }]);
  await pruneInsights(db, NOW);
  for (const platform of platforms) {
    assert.deepEqual(await readInsights(db, 90, NOW, platform), { ...before, platform });
  }
  for (const table of ['insight_activity', 'insight_totals', 'insight_receipts']) {
    assert.equal(await db.prepare(`SELECT MIN(day) AS day FROM ${table}`).first('day'), before.from);
    assert.equal(await db.prepare(`SELECT COUNT(*) AS n FROM ${table}`).first('n'), 8);
  }
});

test('caps detail lists without clipping summary counts', async t => {
  const db = database(t);
  for (let patch = 0; patch < 101; patch++) {
    await ingestInsights(db, fresh(errors, { version: `2.7.${patch}` }), NOW - DAY);
  }
  await ingestInsights(db, fresh(errors, { version: '3.0.0', counts: { crash: 5 } }), NOW);
  const report = await readInsights(db, 30, NOW);
  assert.deepEqual(report.truncated, { versions: true, errorGroups: true });
  assert.equal(report.versions.length, 50);
  assert.equal(report.versions[0].version, '3.0.0');
  assert.equal(report.errorGroups.length, 100);
  assert.equal(report.errorGroups[0].version, '3.0.0');
  assert.deepEqual(report.errors, { crash: 106, handled: 303 });
});
