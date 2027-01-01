import assert from 'node:assert/strict';
import test from 'node:test';
import { submitContact } from '../src/contact.mjs';
import { dispatchMail } from '../src/mail.mjs';
import { makeEnv } from './helpers.mjs';

const NOW = 1_800_000_000_000;
const MINUTE = 60_000;
const ID = '02aae5c3-5ad8-438f-957c-855da3db6cfe';
const MESSAGE = 'The trail disappeared.\n<window> 🪴\n' + 'Details. '.repeat(240).trim();
const accepted = () => Response.json({ id: 'mock-receipt' });

async function setup(t) {
  const env = {
    ...makeEnv(), MAIL_ENABLED: 'true', MAIL_FROM: 'moss@example.com', RESEND_API_KEY: 'mock-key',
  };
  t.after(() => env.DB.close());
  await submitContact(env, { id: ID, kind: 'bug', subject: 'Window size', message: MESSAGE }, NOW);
  return env;
}

function row(env) {
  return env.DB.prepare('SELECT * FROM mail_outbox WHERE contact_id = ?').bind(ID).first();
}

test('requires explicit enablement and complete server configuration before claiming work', async t => {
  const env = await setup(t);
  let calls = 0;
  for (const override of [
    { MAIL_ENABLED: undefined }, { MAIL_ENABLED: false }, { MAIL_ENABLED: true }, { MAIL_ENABLED: 'false' },
    { RESEND_API_KEY: '' }, { RESEND_API_KEY: ' ' }, { RESEND_API_KEY: 'mock\nkey' },
    { MAIL_FROM: undefined }, { MAIL_FROM: 'sender@example.com\r\nBcc: other@example.com' },
  ]) {
    const result = await dispatchMail({ ...env, ...override }, NOW, () => { calls++; });
    assert.equal(result.enabled, false);
  }
  assert.equal(calls, 0);
  assert.equal((await row(env)).attempts, 0);
});

test('a disabled queue cannot flush stale mail once delivery is enabled', async t => {
  const env = await setup(t);
  let calls = 0;
  const provider = () => { calls++; return accepted(); };
  const paused = { ...env, MAIL_ENABLED: 'false' };
  await dispatchMail(paused, NOW, provider);
  const resumeTime = NOW + 23 * 60 * MINUTE;
  const result = await dispatchMail(env, resumeTime, provider);
  assert.equal(result.failed, 1);
  assert.equal(calls, 0);
  const stored = await row(env);
  assert.equal(stored.attempts, 0);
  assert.equal(stored.last_error, 'expired');
  assert.equal(stored.next_attempt_at, null);
  assert.equal(await env.DB.prepare('SELECT COUNT(*) n FROM contacts').first('n'), 1);
});

test('the owner gets the selected platform but optional diagnostics only when provided', async t => {
  const env = await setup(t);
  const payload = { kind: 'idea', subject: 'Pocket', message: 'A bigger pocket' };
  for (const platform of ['linux', 'android', 'macos']) {
    const technical = platform === 'macos' ? undefined : { platform, version: '2.7.1', mode: '2d', osMajor: 12 };
    await submitContact(env, { ...payload, platform, id: crypto.randomUUID(), technical }, NOW);
  }
  const messages = [];
  const result = await dispatchMail(env, NOW, (_, init) => {
    messages.push(JSON.parse(init.body));
    return accepted();
  });
  assert.equal(result.sent, 4);
  for (const message of messages) assert.deepEqual(message.to, ['aryan.connectit@gmail.com']);
  for (const platform of ['linux', 'android', 'macos']) {
    const message = messages.find(mail => mail.text.includes(`Platform: ${platform}`));
    assert.ok(message);
    assert.doesNotMatch(message.text, /Windows build/);
    if (platform === 'macos') assert.doesNotMatch(message.text, /OS major|Moss version|Mode:/);
    else assert.match(message.text, /Moss version: 2\.7\.1\nOS major: 12\nMode: 2d/);
  }
});

test('sends the complete query to the fixed owner once, with private screenshot indicator only', async t => {
  const env = await setup(t);
  env.MAIL_TO = 'ignored@example.com';
  await env.DB.prepare(`
    UPDATE contacts SET name = 'Alex', email = 'alex+test@example.org',
      version = '1.2.3', windows_build = 26100, mode = '3d',
      screenshot_key = 'private-image', screenshot_mime = 'image/png'
  `).run();
  const calls = [];
  const provider = (url, init) => { calls.push({ url, ...init }); return accepted(); };
  assert.equal((await dispatchMail(env, NOW, provider)).sent, 1);
  await dispatchMail(env, NOW + MINUTE, provider);
  assert.equal(calls.length, 1);
  const request = calls[0];
  assert.equal(request.url, 'https://api.resend.com/emails');
  assert.equal(request.method, 'POST');
  assert.equal(request.redirect, 'error');
  assert.equal(request.headers.Authorization, 'Bearer mock-key');
  assert.equal(request.headers['User-Agent'], 'moss-contact/1.0');
  assert.equal(request.headers['Idempotency-Key'], 'moss-contact/' + ID);
  const mail = JSON.parse(request.body);
  assert.deepEqual(Object.keys(mail).sort(), ['from', 'reply_to', 'subject', 'text', 'to']);
  assert.deepEqual(mail.to, ['aryan.connectit@gmail.com']);
  assert.equal(mail.from, 'moss@example.com');
  assert.equal(mail.reply_to, 'alex+test@example.org');
  assert.doesNotMatch(mail.text, /Platform:|OS major:/); // Preserve legacy Windows retries.
  assert.ok(mail.subject.includes(ID));
  assert.ok(mail.text.endsWith(MESSAGE));
  for (const detail of [ID, 'bug', 'Window size', 'Alex', '1.2.3', '26100', '3d', 'private inbox']) {
    assert.ok(mail.text.includes(detail));
  }
  assert.doesNotMatch(request.body, /private-image|image\/png|mock-key/);
  const { request_hash } = await env.DB.prepare('SELECT request_hash FROM contacts').first();
  assert.ok(!request.body.includes(request_hash));
  const stored = await row(env);
  assert.equal(stored.state, 'sent');
  assert.equal(stored.sent_at, NOW);
  assert.equal(stored.lease_id, null);
  assert.equal(stored.next_attempt_at, null);
});

test('omits absent technical details and absent or unsafe reply addresses', async t => {
  for (const email of [null, 'a@example.com,other@example.org', 'a@example.com\r\nBcc: other@example.org']) {
    const env = await setup(t);
    await env.DB.prepare('UPDATE contacts SET email = ?').bind(email).run();
    let mail;
    await dispatchMail(env, NOW, (_, init) => { mail = JSON.parse(init.body); return accepted(); });
    assert.equal(mail.reply_to, undefined);
    assert.doesNotMatch(mail.text, /a@example|other@example|Windows build|Moss version|Mode:/);
    assert.match(mail.text, /Screenshot: None/);
  }
});

test('bounds retries, honors rate limits and stores no provider or exception details', async t => {
  const env = await setup(t);
  const keys = new Set();
  const failures = [
    () => { throw new Error('private network details'); },
    () => Response.json({ name: 'concurrent_idempotent_requests' }, { status: 409 }),
    () => Response.json({ message: 'private' }, { status: 429, headers: { 'Retry-After': '300' } }),
    () => Response.json({}),
    () => new Response('private', { status: 500 }),
    () => new Response('private', { status: 503 }),
  ];
  const provider = (_, init) => {
    keys.add(init.headers['Idempotency-Key']);
    return failures.shift()();
  };
  let now = NOW;
  for (const delay of [1, 2, 5, 8, 16]) {
    assert.equal((await dispatchMail(env, now, provider)).retried, 1);
    now += delay * MINUTE;
    const stored = await row(env);
    assert.equal(stored.next_attempt_at, now);
    assert.equal(stored.state, 'queued');
    assert.doesNotMatch(stored.last_error, /private/);
    assert.equal((await dispatchMail(env, now - 1, provider)).retried, 0);
  }
  assert.equal((await dispatchMail(env, now, provider)).failed, 1);
  await dispatchMail(env, now + 60 * MINUTE, provider);
  const stored = await row(env);
  assert.equal(stored.state, 'failed');
  assert.equal(stored.last_error, 'http_503');
  assert.equal(stored.attempts, 6);
  assert.equal(keys.size, 1);
});

test('a conflicting payload is a permanent failure', async t => {
  const env = await setup(t);
  await dispatchMail(env, NOW, () => Response.json({ name: 'invalid_idempotent_request' }, { status: 409 }));
  assert.equal((await row(env)).state, 'failed');
});

test('provider retry dates cannot exceed the ticket or delivery lifetime', async t => {
  const env = await setup(t);
  const retryAt = NOW + 10 * MINUTE;
  const provider = () => Response.json({}, {
    status: 429, headers: { 'Retry-After': new Date(retryAt).toUTCString() },
  });
  assert.equal((await dispatchMail(env, NOW, provider)).retried, 1);
  assert.equal((await row(env)).next_attempt_at, retryAt);
  await env.DB.prepare('UPDATE contacts SET expires_at = ?').bind(retryAt + MINUTE).run();
  assert.equal((await dispatchMail(env, retryAt, provider)).failed, 1);
  assert.equal((await row(env)).next_attempt_at, null);
});

test('stops the batch on throttling and processes at most five due rows per run', async t => {
  const env = await setup(t);
  for (let i = 0; i < 6; i++) {
    const request = { id: crypto.randomUUID(), kind: 'idea', subject: 'Suggestion', message: 'More plants' };
    await submitContact(env, request, NOW + 1);
  }
  const throttled = () => Response.json({}, { status: 429 });
  assert.equal((await dispatchMail(env, NOW + 1, throttled)).retried, 1);
  assert.equal((await dispatchMail(env, NOW + MINUTE + 1, accepted)).sent, 5);
  assert.equal((await dispatchMail(env, NOW + MINUTE + 1, accepted)).sent, 2);
});

test('an expired lease replays the same request and a late failure cannot overwrite success', async t => {
  const env = await setup(t);
  const pending = Promise.withResolvers();
  const started = Promise.withResolvers();
  const requests = [];
  const provider = (_, init) => {
    requests.push([init.headers['Idempotency-Key'], init.body]);
    started.resolve();
    return requests.length === 1 ? pending.promise : accepted();
  };
  const first = dispatchMail(env, NOW, provider);
  await Promise.race([started.promise, first]);
  await dispatchMail(env, NOW + MINUTE - 1, provider);
  assert.equal(requests.length, 1);
  assert.equal((await dispatchMail(env, NOW + MINUTE, provider)).sent, 1);
  pending.resolve(new Response(null, { status: 503 }));
  assert.equal((await first).retried, 0);
  assert.deepEqual(requests[0], requests[1]);
  assert.equal((await row(env)).state, 'sent');
});

test('reuses the provider receipt when D1 fails immediately after acceptance', async t => {
  const env = await setup(t);
  const receipts = new Map();
  const provider = (_, init) => {
    const key = init.headers['Idempotency-Key'];
    if (!receipts.has(key)) receipts.set(key, crypto.randomUUID());
    return Response.json({ id: receipts.get(key) });
  };
  await env.DB.exec(`CREATE TRIGGER interrupt_settlement BEFORE UPDATE OF sent_at ON mail_outbox
    BEGIN SELECT RAISE(ABORT, 'simulated storage interruption'); END;`);
  await assert.rejects(dispatchMail(env, NOW, provider), /simulated storage interruption/);
  assert.equal((await row(env)).state, 'sending');
  await env.DB.exec('DROP TRIGGER interrupt_settlement');
  assert.equal((await dispatchMail(env, NOW + MINUTE, provider)).sent, 1);
  assert.equal((await row(env)).attempts, 2);
  assert.equal(receipts.size, 1);
});

test('simultaneous dispatches claim a row only once', async t => {
  const env = await setup(t);
  let sends = 0;
  const provider = () => { sends++; return accepted(); };
  await Promise.all([dispatchMail(env, NOW, provider), dispatchMail(env, NOW, provider)]);
  assert.equal(sends, 1);
  assert.equal((await row(env)).attempts, 1);
});

test('does not replay exhausted, expired or deleted requests', async t => {
  let calls = 0;
  for (const change of [
    `UPDATE mail_outbox SET state = 'sending', attempts = 6, lease_until = 0`,
    `UPDATE mail_outbox SET state = 'sending', attempts = 1, lease_until = 0, first_attempt_at = 0`,
    'UPDATE contacts SET expires_at = 0',
    'DELETE FROM contacts',
  ]) {
    const env = await setup(t);
    await env.DB.prepare(change).run();
    await dispatchMail(env, NOW, () => { calls++; return accepted(); });
    assert.ok([undefined, 'failed'].includes((await row(env))?.state));
  }
  assert.equal(calls, 0);
});
