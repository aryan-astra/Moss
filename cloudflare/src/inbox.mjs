import { contactPlatforms } from './contact.mjs';
import { mailEnabled } from './mail.mjs';

// Private service binding only. No caller-provided URLs, R2 keys, or SQL fields.
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;
const statuses = ['new', 'investigating', 'resolved'];
const mailError = /^(?:transport_error|invalid_response|retry_limit|expired|http_[1-5][0-9]{2})$/;

function check(valid) {
  if (!valid) throw new TypeError('Invalid inbox input');
}

function fields(input, allowed) {
  check(input && typeof input === 'object' && Object.getPrototypeOf(input) === Object.prototype &&
    Object.keys(input).every(key => allowed.includes(key)));
}

function validId(id) {
  return typeof id === 'string' && uuid.test(id);
}

function ticketId(input, ...extra) {
  fields(input, ['id', ...extra]);
  check(validId(input.id));
  return input.id;
}

// Seek by creation time and ID, so ties and new arrivals do not shift pages.
async function page(env, { cursor, limit = 25 }, query, params, groupBy = '') {
  check(Number.isInteger(limit) && limit >= 1 && limit <= 100);
  if (cursor !== undefined) {
    check(typeof cursor === 'string' && cursor.length <= 53);
    const [time, id, extra] = cursor.split(':');
    check(/^(0|[1-9][0-9]*)$/.test(time) && Number.isSafeInteger(Number(time)) && validId(id) && extra === undefined);
    query += ' AND (c.created_at, c.id) < (?, ?)';
    params.push(Number(time), id);
  }
  const { results } = await env.DB.prepare(`${query} ${groupBy} ORDER BY c.created_at DESC, c.id DESC LIMIT ?`)
    .bind(...params, limit + 1).all();
  const items = results.slice(0, limit);
  const last = items.at(-1);
  const nextCursor = results.length > limit ? `${last.createdAt}:${last.id ?? last.groupId}` : null;
  return { items, nextCursor };
}

// The inbox list deliberately excludes every free-text field, even subject.
const summary = `c.id, c.kind, c.platform, c.status, c.created_at AS createdAt, c.expires_at AS expiresAt,
  mail.state AS notificationState,
  c.issue_number AS issueNumber, original.id AS duplicateOf, c.screenshot_key IS NOT NULL AS hasAttachment`;
const liveContacts = `FROM contacts c
  LEFT JOIN mail_outbox mail ON mail.contact_id = c.id
  LEFT JOIN contacts original ON original.id = c.duplicate_of AND original.expires_at > ?1
  WHERE c.expires_at > ?1`;

function platformFilter(input, params) {
  if (input.platform === undefined) return '';
  check(contactPlatforms.includes(input.platform));
  params.push(input.platform);
  return ' AND c.platform = ?';
}

// Counts cover all live submissions including duplicates. No message or
// identifier needs to leave the support service to populate the overview.
export async function ticketSummary(env, input = {}) {
  fields(input, ['platform']);
  const params = [Date.now()];
  const filter = platformFilter(input, params);
  const { results } = await env.DB.prepare(`SELECT c.platform, c.status, c.kind, m.state, COUNT(*) AS n
    FROM contacts c LEFT JOIN mail_outbox m ON c.id = m.contact_id
    WHERE c.expires_at > ?${filter} GROUP BY c.platform, c.status, c.kind, m.state`).bind(...params).all();
  const result = {
    total: 0, deliveryEnabled: mailEnabled(env),
    byPlatform: Object.fromEntries(contactPlatforms.map(platform => [platform, 0])),
    byStatus: { new: 0, investigating: 0, resolved: 0 },
    byKind: { bug: 0, idea: 0, question: 0, praise: 0, other: 0 },
    byNotification: { queued: 0, sending: 0, sent: 0, failed: 0, unknown: 0 }
  };
  for (const { platform, status, kind, state, n } of results) {
    result.total += n;
    result.byPlatform[platform] += n;
    result.byStatus[status] += n;
    result.byKind[kind] += n;
    result.byNotification[state ?? 'unknown'] += n;
  }
  return result;
}

export async function listTickets(env, input = {}) {
  fields(input, ['platform', 'status', 'groupId', 'cursor', 'limit']);
  const params = [Date.now()];
  let query = `SELECT ${summary} ${liveContacts}${platformFilter(input, params)}`;
  if (input.status !== undefined) {
    check(statuses.includes(input.status));
    query += ' AND c.status = ?';
    params.push(input.status);
  }
  if (input.groupId !== undefined) {
    check(validId(input.groupId));
    query += ' AND ((c.id = ? AND original.id IS NULL) OR original.id = ?)';
    params.push(input.groupId, input.groupId);
  }
  const result = await page(env, input, query, params);
  for (const ticket of result.items) ticket.hasAttachment = Boolean(ticket.hasAttachment);
  return result;
}

export async function listGroups(env, input = {}) {
  fields(input, ['cursor', 'limit']);
  return page(env, input, `SELECT c.id AS groupId, c.created_at AS createdAt, 1 + COUNT(*) AS size
    FROM contacts c JOIN contacts d ON d.duplicate_of = c.id
    WHERE c.expires_at > ?1 AND d.expires_at > ?1`, [Date.now()], 'GROUP BY c.id');
}

export async function getTicket(env, input) {
  const id = ticketId(input);
  const row = await env.DB.prepare(`SELECT ${summary}, c.subject, c.message, c.name, c.email,
    mail.attempts, mail.sent_at AS sentAt, mail.next_attempt_at AS nextAttemptAt, mail.last_error AS lastError,
    c.version, c.windows_build AS windowsBuild, c.os_major AS osMajor, c.mode ${liveContacts} AND c.id = ?`)
    .bind(Date.now(), id).first();
  if (!row) return null;
  return {
    ...row, hasAttachment: Boolean(row.hasAttachment),
    lastError: mailError.test(row.lastError) ? row.lastError : null,
    issueUrl: row.issueNumber ? `https://github.com/aryan-astra/Moss/issues/${row.issueNumber}` : null,
  };
}

async function change(env, sql, ...params) {
  const result = await env.DB.prepare(sql).bind(...params).run();
  return result.meta.changes > 0;
}

export async function setTicketStatus(env, input) {
  const id = ticketId(input, 'status');
  check(statuses.includes(input.status));
  return change(env, 'UPDATE contacts SET status = ? WHERE id = ? AND expires_at > ?', input.status, id, Date.now());
}

export async function linkIssue(env, input) {
  const id = ticketId(input, 'issueNumber');
  const { issueNumber } = input;
  check(issueNumber === null || (Number.isSafeInteger(issueNumber) && issueNumber > 0));
  return change(env, 'UPDATE contacts SET issue_number = ? WHERE id = ? AND expires_at > ?', issueNumber, id, Date.now());
}

export async function groupTickets(env, input) {
  const id = ticketId(input, 'duplicateOf');
  const { duplicateOf } = input;
  check(duplicateOf === null || (validId(duplicateOf) && duplicateOf !== id));
  // Check both ends in the same write. No cycles, nested groups, or implicit
  // moves of other tickets. Null explicitly detaches this ticket.
  return change(env, `UPDATE contacts SET duplicate_of = ?1 WHERE id = ?2 AND expires_at > ?3
    AND (?1 IS NULL OR (
      NOT EXISTS (SELECT 1 FROM contacts WHERE duplicate_of = ?2 AND expires_at > ?3)
      AND EXISTS (SELECT 1 FROM contacts target
        LEFT JOIN contacts parent ON parent.id = target.duplicate_of AND parent.expires_at > ?3
        WHERE target.id = ?1 AND target.expires_at > ?3 AND parent.id IS NULL)
    ))`, duplicateOf, id, Date.now());
}

async function attachmentRecord(env, id) {
  const row = await env.DB.prepare(`SELECT screenshot_key, screenshot_mime, created_at FROM contacts
    WHERE id = ? AND expires_at > ?`).bind(id, Date.now()).first();
  if (row?.screenshot_key != null) {
    const extension = row.screenshot_mime === 'image/png' ? 'png' : 'jpg';
    const key = row.screenshot_key;
    if (!key.startsWith('contact/') || !validId(key.slice(8, -4)) || !key.endsWith(`.${extension}`)) {
      throw new Error('Invalid stored attachment');
    }
  }
  return row;
}

export async function getAttachment(env, input) {
  const row = await attachmentRecord(env, ticketId(input));
  const object = row?.screenshot_key && await env.ATTACHMENTS.get(row.screenshot_key);
  const headers = new Headers({ 'Cache-Control': 'private, no-store', 'X-Content-Type-Options': 'nosniff' });
  if (!object) return new Response(null, { status: 404, headers });
  headers.set('Content-Type', row.screenshot_mime);
  headers.set('Content-Disposition', `attachment; filename="screenshot.${row.screenshot_key.slice(-3)}"`);
  return new Response(object.body, { headers });
}

export async function deleteTicket(env, input) {
  const id = ticketId(input);
  const row = await attachmentRecord(env, id);
  if (!row) return false;
  // Keep the key for a retry if R2 fails. The foreign keys remove queued mail
  // and release duplicates when the matching contact is deleted.
  if (row.screenshot_key) await env.ATTACHMENTS.delete(row.screenshot_key);
  return change(env, 'DELETE FROM contacts WHERE id = ? AND created_at = ? AND screenshot_key IS ?',
    id, row.created_at, row.screenshot_key);
}
