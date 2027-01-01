import { test } from 'node:test';
import assert from 'node:assert/strict';
import { submitContact } from '../src/contact.mjs';
import {
  deleteTicket, getAttachment, getTicket, groupTickets, linkIssue, listGroups, listTickets, setTicketStatus, ticketSummary,
} from '../src/inbox.mjs';
import { makeEnv } from './helpers.mjs';

const time = Date.now() - 60_000;

test('overview counts live tickets across pages and never exposes submitted text or IDs', async t => {
  const env = await fixture(t, a, b, c, d);
  await env.DB.prepare("UPDATE contacts SET expires_at = 0 WHERE id = ?").bind(d).run();
  await setTicketStatus(env, { id: a, status: 'resolved' });
  await setTicketStatus(env, { id: b, status: 'investigating' });
  await groupTickets(env, { id: c, duplicateOf: b });
  await env.DB.prepare("UPDATE mail_outbox SET state = 'failed' WHERE contact_id = ?").bind(a).run();
  assert.equal((await listTickets(env, {limit: 1})).items.length, 1);
  assert.deepEqual(await ticketSummary(env), {
    total: 3, deliveryEnabled: false,
    byPlatform: {windows: 3, linux: 0, macos: 0, android: 0},
    byStatus: {new: 1, investigating: 1, resolved: 1},
    byKind: { bug: 3, idea: 0, question: 0, praise: 0, other: 0 },
    byNotification: {queued: 2, sending: 0, sent: 0, failed: 1, unknown: 0}
  });
  await deleteTicket(env, { id: c });
  assert.equal((await ticketSummary(env)).total, 2);
});
const png = {
  mime: 'image/png',
  base64: 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=',
};
const [a, b, c, d, e] = [1, 2, 3, 4, 5].map(n => `aaaaaaaa-aaaa-4aaa-aaaa-00000000000${n}`);

async function fixture(t, ...ids) {
  const env = makeEnv();
  t.after(() => env.DB.close());
  for (const id of ids) await add(env, id);
  return env;
}

function add(env, id, createdAt = time, screenshot) {
  return submitContact(env, {
    id, kind: 'bug', subject: 'Private subject', message: 'Private message',
    name: 'A reporter', email: 'reporter@example.com', screenshot,
    technical: { version: '2.7.1', mode: '2d', windowsBuild: 19045 },
  }, createdAt);
}

test('list pages are stable across timestamp ties and new arrivals and omit all submitted text', async t => {
  const env = await fixture(t, a, b, c);
  await add(env, d, time, png);
  const first = await listTickets(env, { limit: 2 });
  assert.deepEqual(first.items.map(row => row.id), [d, c]);
  assert.deepEqual(first.items[0], {
    id: d, kind: 'bug', platform: 'windows', status: 'new', hasAttachment: true, issueNumber: null, duplicateOf: null,
    createdAt: time, expiresAt: time + 90 * 86_400_000, notificationState: 'queued',
  });
  await add(env, e, time + 1);
  const second = await listTickets(env, { limit: 2, cursor: first.nextCursor });
  assert.deepEqual(second.items.map(row => row.id), [b, a]);
  assert.equal(second.nextCursor, null);
  const detail = await getTicket(env, { id: d });
  assert.deepEqual(detail, {
    ...first.items[0], subject: 'Private subject', message: 'Private message', name: 'A reporter',
    email: 'reporter@example.com', version: '2.7.1', mode: '2d', windowsBuild: 19045, osMajor: null, issueUrl: null,
    attempts: 0, sentAt: null, nextAttemptAt: time, lastError: null,
  });
});

test('platform counts, status filters and group pagination use live tickets only', async t => {
  const env = await fixture(t, a);
  const payload = { kind: 'idea', subject: 'Private', message: 'Private message', email: 'person@example.com' };
  for (const [id, platform] of [[b, 'macos'], [c, 'android'], [d, 'macos'], [e, 'macos']]) {
    const technical = { platform, version: '2.7.1', mode: '3d', osMajor: 15 };
    await submitContact(env, { ...payload, id, platform, technical }, time);
    await groupTickets(env, { id, duplicateOf: a });
  }
  await env.DB.prepare('UPDATE contacts SET expires_at = 0 WHERE id = ?').bind(e).run();
  assert.deepEqual((await ticketSummary(env)).byPlatform, { windows: 1, linux: 0, macos: 2, android: 1 });
  const filter = { platform: 'macos' };
  const summary = await ticketSummary(env, filter);
  assert.equal(summary.total, 2);
  assert.deepEqual(summary.byPlatform, { windows: 0, linux: 0, macos: 2, android: 0 });
  assert.equal(summary.byStatus.new, 2);
  assert.equal(summary.byKind.idea, 2);
  assert.equal(summary.byNotification.queued, 2);
  assert.equal((await ticketSummary(env, { platform: 'linux' })).total, 0);
  const query = { ...filter, groupId: a, status: 'new', limit: 1 };
  const first = await listTickets(env, query);
  assert.equal(first.items[0].platform, 'macos');
  assert.equal(first.items[0].id, d);
  const next = await listTickets(env, { ...query, cursor: first.nextCursor });
  assert.deepEqual(next.items.map(row => row.id), [b]);
  assert.equal(next.nextCursor, null);
  assert.doesNotMatch(JSON.stringify([summary, first, next]), /Private|person@|osMajor|2\.7\.1|3d/);
  const detail = await getTicket(env, { id: d });
  assert.equal(detail.platform, 'macos');
  assert.equal(detail.osMajor, 15);
  assert.equal(detail.windowsBuild, null);
  await setTicketStatus(env, { id: b, status: 'resolved' });
  assert.deepEqual((await listTickets(env, query)).items.map(item => item.id), [d]);
  assert.equal((await ticketSummary(env, filter)).byStatus.resolved, 1);
});

test('mail state is visible in lists but delivery details and allowlisted errors require a single ticket', async t => {
  const env = await fixture(t, a);
  await env.DB.prepare(`UPDATE mail_outbox SET attempts = 2, next_attempt_at = ?, lease_id = 'private lease',
    last_error = 'http_429' WHERE contact_id = ?`).bind(time + 300_000, a).run();
  const retry = await getTicket(env, { id: a });
  assert.equal(retry.notificationState, 'queued');
  assert.equal(retry.attempts, 2);
  assert.equal(retry.nextAttemptAt, time + 300_000);
  assert.equal(retry.lastError, 'http_429');
  assert.doesNotMatch(JSON.stringify(retry), /private lease/);
  for (const code of ['transport_error', 'invalid_response', 'retry_limit', 'expired', 'http_500']) {
    await env.DB.prepare('UPDATE mail_outbox SET last_error = ? WHERE contact_id = ?').bind(code, a).run();
    assert.equal((await getTicket(env, { id: a })).lastError, code);
  }
  await env.DB.prepare(`UPDATE mail_outbox SET state = 'failed', last_error = 'http_500 private response',
    next_attempt_at = NULL WHERE contact_id = ?`).bind(a).run();
  const [entry] = (await listTickets(env)).items;
  assert.equal(entry.notificationState, 'failed');
  assert.equal('lastError' in entry, false);
  const failed = await getTicket(env, { id: a });
  assert.equal(failed.notificationState, 'failed');
  assert.equal(failed.lastError, null);
  assert.doesNotMatch(JSON.stringify(failed), /private response/);
  await env.DB.prepare(`UPDATE mail_outbox SET state = 'sent', sent_at = ?, last_error = NULL
    WHERE contact_id = ?`).bind(time + 1, a).run();
  assert.equal((await getTicket(env, { id: a })).sentAt, time + 1);
});

test('status changes, reopening and Moss issue links leave queued mail alone', async t => {
  const env = await fixture(t, a, b);
  const outbox = () => env.DB.prepare('SELECT * FROM mail_outbox ORDER BY contact_id').all();
  const before = await outbox();
  for (const status of ['investigating', 'resolved', 'new']) {
    assert.equal(await setTicketStatus(env, { id: a, status }), true);
    assert.equal((await getTicket(env, { id: a })).status, status);
    if (status !== 'new') assert.deepEqual((await listTickets(env, { status })).items.map(row => row.id), [a]);
  }
  assert.equal(await linkIssue(env, { id: a, issueNumber: 123 }), true);
  assert.equal((await getTicket(env, { id: a })).issueUrl, 'https://github.com/aryan-astra/Moss/issues/123');
  assert.equal(await linkIssue(env, { id: a, issueNumber: null }), true);
  assert.equal((await getTicket(env, { id: a })).issueUrl, null);
  assert.equal(await setTicketStatus(env, { id: c, status: 'resolved' }), false);
  assert.deepEqual(await outbox(), before);
});

test('manual groups reject cycles and chains, paginate and release siblings on deletion', async t => {
  const env = await fixture(t, a, b, c, d, e);
  const move = (id, duplicateOf) => groupTickets(env, { id, duplicateOf });
  assert.equal(await move(b, a), true);
  assert.equal(await move(a, b), false);
  assert.equal(await move(a, c), false);
  assert.equal(await move(c, b), false);
  assert.equal(await move(c, a), true);
  assert.equal(await move(e, d), true);
  const first = await listGroups(env, { limit: 1 });
  assert.deepEqual(first.items, [{ groupId: d, createdAt: time, size: 2 }]);
  assert.deepEqual(await listGroups(env, { cursor: first.nextCursor }), {
    items: [{ groupId: a, createdAt: time, size: 3 }], nextCursor: null,
  });
  const members = await listTickets(env, { groupId: a, status: 'new', limit: 2 });
  assert.deepEqual(members.items.map(row => row.id), [c, b]);
  const tail = await listTickets(env, { groupId: a, status: 'new', cursor: members.nextCursor });
  assert.deepEqual(tail.items.map(row => row.id), [a]);
  assert.equal(await move(c, d), true);
  assert.equal(await move(c, null), true);
  assert.equal((await getTicket(env, { id: c })).duplicateOf, null);
  assert.equal(await deleteTicket(env, { id: a }), true);
  assert.equal((await getTicket(env, { id: b })).duplicateOf, null);
  assert.deepEqual((await listGroups(env)).items.map(row => row.groupId), [d]);
});

test('expired contacts and attachments disappear immediately, even before the scheduled purge', async t => {
  const env = await fixture(t, b, c);
  await add(env, a, time, png);
  await groupTickets(env, { id: b, duplicateOf: a });
  await env.DB.prepare('UPDATE contacts SET expires_at = ? WHERE id = ?').bind(Date.now(), a).run();
  env.ATTACHMENTS.get = () => assert.fail('Expired object was read');
  assert.equal(await getTicket(env, { id: a }), null);
  assert.equal((await getAttachment(env, { id: a })).status, 404);
  assert.deepEqual((await listTickets(env)).items.map(row => row.id), [c, b]);
  assert.deepEqual((await listTickets(env, { groupId: a })).items, []);
  assert.deepEqual((await listGroups(env)).items, []);
  assert.equal((await getTicket(env, { id: b })).duplicateOf, null);
  assert.equal(await setTicketStatus(env, { id: a, status: 'resolved' }), false);
  assert.equal(await linkIssue(env, { id: a, issueNumber: 1 }), false);
  assert.equal(await groupTickets(env, { id: b, duplicateOf: a }), false);
  assert.equal(await groupTickets(env, { id: a, duplicateOf: b }), false);
  assert.equal(await groupTickets(env, { id: c, duplicateOf: b }), true);
});

test('private downloads are bound to the ticket and deletion retries R2 before removing mail', async t => {
  const env = await fixture(t, b);
  await add(env, a, time, png);
  const file = await getAttachment(env, { id: a });
  assert.equal(file.headers.get('Content-Type'), 'image/png');
  assert.equal(file.headers.get('Content-Disposition'), 'attachment; filename="screenshot.png"');
  assert.equal(file.headers.get('Cache-Control'), 'private, no-store');
  assert.equal(file.headers.get('X-Content-Type-Options'), 'nosniff');
  assert.equal(Buffer.from(await file.arrayBuffer()).toString('base64'), png.base64);
  assert.equal((await getAttachment(env, { id: b })).status, 404);
  const remove = env.ATTACHMENTS.delete;
  env.ATTACHMENTS.delete = async () => { throw new Error('R2 unavailable'); };
  await assert.rejects(deleteTicket(env, { id: a }), /R2 unavailable/);
  assert.equal((await getTicket(env, { id: a })).hasAttachment, true);
  env.ATTACHMENTS.delete = remove;
  assert.equal(await deleteTicket(env, { id: a }), true);
  assert.equal(await deleteTicket(env, { id: a }), false);
  assert.equal(await getTicket(env, { id: a }), null);
  assert.equal((await getAttachment(env, { id: a })).status, 404);
  assert.deepEqual((await env.ATTACHMENTS.list()).objects, []);
  assert.deepEqual((await env.DB.prepare('SELECT contact_id FROM mail_outbox').all()).results, [{ contact_id: b }]);
});

test('RPC arguments reject bulk access, unknown fields, URLs, invalid limits and arbitrary storage keys', async t => {
  const env = await fixture(t, a);
  for (const platform of [null, '', 'all', 'Android', ['windows'], 'ios', 1, {}]) {
    await assert.rejects(listTickets(env, { platform }), TypeError);
    await assert.rejects(ticketSummary(env, { platform }), TypeError);
  }
  await assert.rejects(ticketSummary(env, { field: 'message' }), TypeError);
  for (const input of [null, [], {}, { id: [a] }, { id: a.toUpperCase() }, { id: a, include: '*' }]) {
    await assert.rejects(getTicket(env, input), TypeError);
  }
  for (const input of [{ limit: 0 }, { limit: 101 }, { limit: 1.1 }, { limit: '1' }, { cursor: null },
    { cursor: `1:${a}:` }, { cursor: `-1:${a}` }, { cursor: 'forged' }, { offset: 10 }]) {
    await assert.rejects(listTickets(env, input), TypeError);
    await assert.rejects(listGroups(env, input), TypeError);
  }
  for (const issueNumber of [undefined, 0, -1, 2.5, 2 ** 53, 'https://example.com/1']) {
    await assert.rejects(linkIssue(env, { id: a, issueNumber }), TypeError);
  }
  await assert.rejects(listTickets(env, { groupId: '*' }), TypeError);
  await assert.rejects(listTickets(env, { status: 'deleted' }), TypeError);
  await assert.rejects(setTicketStatus(env, { id: a, status: 'deleted' }), TypeError);
  await assert.rejects(groupTickets(env, { id: a, duplicateOf: a }), TypeError);
  await assert.rejects(getAttachment(env, { id: a, key: 'other' }), TypeError);
  await assert.rejects(deleteTicket(env, { id: a, key: 'other' }), TypeError);
  assert.equal((await getTicket(env, { id: a })).status, 'new');
});
