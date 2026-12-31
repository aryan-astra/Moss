import { isValidEmail } from './contact.mjs';

const OWNER = 'aryan.connectit@gmail.com';
const MINUTE = 60_000;
const MAX_ATTEMPTS = 6;
// Resend retains idempotency keys for 24 hours. Leave a margin for slow runs.
const RETRY_WINDOW = 23 * 60 * MINUTE;
const DUE = `(state = 'queued' AND next_attempt_at <= ?)
          OR (state = 'sending' AND lease_until <= ?)`;

function notification(from, contact) {
  const email = isValidEmail(contact.email) ? contact.email : undefined;
  const lines = [
    `Reference: ${contact.id}`,
    `Category: ${contact.kind}`,
    `Name: ${contact.name || 'Not supplied'}`,
    `Reply email: ${email || 'Not supplied'}`,
    `Screenshot: ${contact.has_screenshot ? 'Stored separately in the private inbox' : 'None'}`,
  ];
  if (contact.version) lines.push(`Moss version: ${contact.version}`);
  if (contact.windows_build) lines.push(`Windows build: ${contact.windows_build}`);
  if (contact.mode) lines.push(`Mode: ${contact.mode}`);
  lines.push('', `Subject: ${contact.subject}`, '', contact.message);

  return {
    from,
    to: [OWNER],
    reply_to: email,
    subject: `Moss contact · ${contact.id}`,
    text: lines.join('\n'),
  };
}

async function send(env, contact, fetcher) {
  try {
    const response = await fetcher('https://api.resend.com/emails', {
      method: 'POST',
      redirect: 'error',
      signal: AbortSignal.timeout(5_000),
      headers: {
        Authorization: `Bearer ${env.RESEND_API_KEY}`,
        'Content-Type': 'application/json',
        'User-Agent': 'moss-contact/1.0',
        'Idempotency-Key': `moss-contact/${contact.id}`,
      },
      body: JSON.stringify(notification(env.MAIL_FROM, contact)),
    });
    const data = await response.json().catch(() => null);
    if (response.ok) {
      return typeof data?.id === 'string' && data.id
        ? {}
        : { error: 'invalid_response', retry: true };
    }
    const status = response.status;
    return {
      error: `http_${status}`,
      retry: status >= 500 || status === 408 || status === 429 ||
        (status === 409 && data?.name === 'concurrent_idempotent_requests'),
      retryAfter: Number(response.headers.get('Retry-After')) * 1_000 || 0,
    };
  } catch {
    // Provider errors may contain addresses or submitted text.
    return { error: 'transport_error', retry: true };
  }
}

export function mailEnabled(env) {
  return env.MAIL_ENABLED === 'true' && isValidEmail(env.MAIL_FROM) &&
    typeof env.RESEND_API_KEY === 'string' && /^\S+$/.test(env.RESEND_API_KEY);
}

export async function dispatchMail(env, now = Date.now(), fetcher = fetch) {
  const enabled = mailEnabled(env);
  const counts = { enabled, sent: 0, retried: 0, failed: 0 };
  if (!enabled) return counts;

  const { DB } = env;
  const due = await DB.prepare(`
    SELECT contact_id, attempts, first_attempt_at
    FROM mail_outbox WHERE ${DUE}
    ORDER BY next_attempt_at, contact_id LIMIT 5
  `).bind(now, now).all();

  for (const { contact_id: id, attempts, first_attempt_at } of due.results) {
    const deadline = (first_attempt_at ?? now) + RETRY_WINDOW;
    // A Worker may have stopped during its final attempt.
    if (attempts >= MAX_ATTEMPTS || now >= deadline) {
      const expired = await DB.prepare(`
        UPDATE mail_outbox SET state = 'failed', last_error = 'retry_limit',
          next_attempt_at = NULL, lease_id = NULL, lease_until = NULL
        WHERE contact_id = ? AND attempts = ? AND (${DUE})
      `).bind(id, attempts, now, now).run();
      if (expired.meta.changes) counts.failed++;
      continue;
    }

    const lease = crypto.randomUUID();
    // Two workers can see the same due row. Only the winner can send or settle it.
    const claim = await DB.prepare(`
      UPDATE mail_outbox
      SET state = 'sending', attempts = attempts + 1, first_attempt_at = COALESCE(first_attempt_at, ?),
          lease_id = ?, lease_until = ?, last_error = NULL
      WHERE contact_id = ? AND attempts = ? AND (${DUE})
    `).bind(now, lease, now + MINUTE, id, attempts, now, now).run();
    if (!claim.meta.changes) continue;

    const contact = await DB.prepare(`
      SELECT id, kind, subject, message, name, email, version, windows_build, mode,
             screenshot_key IS NOT NULL AS has_screenshot
      FROM contacts JOIN mail_outbox ON contact_id = id
      WHERE id = ? AND lease_id = ? AND expires_at > ?
    `).bind(id, lease, now).first();
    const result = contact ? await send(env, contact, fetcher) : { error: 'expired' };
    const next = now + Math.max(MINUTE * 2 ** attempts, result.retryAfter || 0);
    const retry = result.retry && attempts + 1 < MAX_ATTEMPTS && next < deadline;
    const state = !result.error ? 'sent' : retry ? 'queued' : 'failed';
    const settled = await DB.prepare(`
      UPDATE mail_outbox
      SET state = ?, next_attempt_at = ?, lease_id = NULL, lease_until = NULL,
          sent_at = ?, last_error = ?
      WHERE contact_id = ? AND state = 'sending' AND lease_id = ?
    `).bind(state, retry ? next : null, state === 'sent' ? now : null, result.error ?? null, id, lease).run();
    if (settled.meta.changes) counts[retry ? 'retried' : state]++;
    if (result.error === 'http_429') break;
  }
  return counts;
}
