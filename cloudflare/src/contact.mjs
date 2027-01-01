const DAY = 86_400_000;
const MAX_SCREENSHOT = 1024 * 1024;
const MAX_SIDE = 1920; // Match the Windows encoder, including rotated photos.
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;
const VERSION = /^(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)$/;
export const contactPlatforms = Object.freeze(["windows", "linux", "macos", "android"]);

function check(valid) {
  if (!valid) throw new RangeError("Invalid contact submission");
}

function fields(value, allowed) {
  check(value !== null && typeof value === "object" && !Array.isArray(value) &&
    Object.keys(value).every(key => allowed.includes(key)));
}

function text(value, limit, multiline = false) {
  check(typeof value === "string");
  const line = multiline ? value.replace(/[\t\r\n]/g, "") : value;
  check(!/[\p{Cc}\p{Cs}]/u.test(line) && (multiline || !/[\u2028\u2029]/.test(line)));
  const trimmed = value.trim();
  check(trimmed.length <= limit);
  return trimmed;
}

export function isValidEmail(value) {
  if (typeof value !== "string" || value.length > 254 || /[^\x21-\x7e]/.test(value)) return false;
  const [local, domain, extra] = value.split("@");
  if (!domain || extra !== undefined || !/^[a-zA-Z0-9!#$%&'*+/=?^_\x60{|}~.-]{1,64}$/.test(local) ||
      local.startsWith(".") || local.endsWith(".") || local.includes("..")) return false;
  const labels = domain.split(".");
  return labels.length >= 2 && /[a-zA-Z]/.test(labels.at(-1)) &&
    labels.every(label => /^[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?$/.test(label));
}

// Check the container before storing bytes. Never decode pixel data in the Worker.
function dimensions(width, height) {
  return width > 0 && width <= MAX_SIDE && height > 0 && height <= MAX_SIDE;
}

function png(data) {
  if (data.byteLength < 57 || data.getUint32(0) !== 0x89504e47 ||
      data.getUint32(4) !== 0x0d0a1a0a || data.getUint32(8) !== 13 ||
      data.getUint32(12) !== 0x49484452 || !dimensions(data.getUint32(16), data.getUint32(20))) return false;
  let pixels = false;
  for (let i = 33; i + 12 <= data.byteLength;) {
    const size = data.getUint32(i);
    const type = data.getUint32(i + 4);
    i += size + 12;
    if (type === 0x49444154 && size > 0) pixels = true; // IDAT
    if (type === 0x49454e44) return pixels && size === 0 && i === data.byteLength; // IEND
  }
  return false;
}

function jpeg(data) {
  const end = data.byteLength - 2;
  if (end < 12 || data.getUint16(0) !== 0xffd8 || data.getUint16(end) !== 0xffd9) return false;
  let frame = false;
  for (let i = 2; i + 4 <= end;) {
    if (data.getUint8(i++) !== 0xff) return false;
    while (i < end && data.getUint8(i) === 0xff) i++;
    if (i + 3 > end) return false;
    const marker = data.getUint8(i++);
    const size = data.getUint16(i);
    if (size < 2 || i + size > end) return false;
    if (marker >= 0xc0 && marker <= 0xc3) {
      if (frame || size < 8 || !dimensions(data.getUint16(i + 5), data.getUint16(i + 3))) return false;
      frame = true;
    }
    if (marker === 0xda) return frame && size >= 6 && i + size < end;
    i += size;
  }
  return false;
}

function screenshot(value) {
  fields(value, ["mime", "base64"]);
  const { mime, base64 } = value;
  check(mime === "image/png" || mime === "image/jpeg");
  check(typeof base64 === "string" && base64.length <= Math.ceil(MAX_SCREENSHOT / 3) * 4);
  let binary;
  try {
    binary = atob(base64);
  } catch {
    throw new RangeError("Invalid screenshot encoding");
  }
  check(binary.length <= MAX_SCREENSHOT && btoa(binary) === base64);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < bytes.length; i++) bytes[i] = binary.charCodeAt(i);
  const data = new DataView(bytes.buffer);
  check(mime === "image/png" ? png(data) : jpeg(data));
  return { mime, bytes };
}

function validate(payload) {
  fields(payload, ["id", "kind", "platform", "subject", "message", "name", "email", "technical", "screenshot"]);
  const { id, kind, technical } = payload;
  const { platform = technical?.platform ?? "windows" } = payload;
  check(typeof id === "string" && UUID.test(id));
  check(["bug", "idea", "question", "praise", "other"].includes(kind));
  check(contactPlatforms.includes(platform));
  const subject = text(payload.subject, 120);
  const message = text(payload.message, 4000, true);
  check(subject && message);
  const name = payload.name === undefined ? null : text(payload.name, 80) || null;
  const email = payload.email === undefined ? null : text(payload.email, 254) || null;
  check(!email || isValidEmail(email));
  if (technical !== undefined) {
    if (platform === "windows") {
      fields(technical, ["version", "windowsBuild", "mode"]);
      const { windowsBuild } = technical;
      check(Number.isInteger(windowsBuild) && windowsBuild >= 10000 && windowsBuild <= 99999);
    } else {
      fields(technical, ["platform", "version", "osMajor", "mode"]);
      const { osMajor } = technical;
      check(technical.platform === platform && Number.isInteger(osMajor) && osMajor >= 1 && osMajor <= 999);
    }
    const { version, mode } = technical;
    check(typeof version === "string" && version.length <= 32 && VERSION.test(version));
    check(mode === "2d" || mode === "3d");
  }
  const image = payload.screenshot === undefined ? null : screenshot(payload.screenshot);
  const values = [id, kind, subject, message, name, email, technical?.version ?? null,
    technical?.windowsBuild ?? null, technical?.mode ?? null, image?.mime ?? null];
  return { values, image, platform, osMajor: technical?.osMajor ?? null };
}

function replay(id, hash, existing) {
  if (existing.request_hash !== hash) {
    throw Object.assign(new Error("Contact ID already used"), { status: 409 });
  }
  return { saved: true, id, duplicate: true };
}

async function discardUpload(env, key) {
  // A lost D1 response may hide a committed insert. Claim only unowned
  // objects for deletion and prevent a late insert from adopting them.
  const pending = await env.DB.prepare(`UPDATE contact_uploads SET expires_at = 0
    WHERE screenshot_key = ? RETURNING screenshot_key`).bind(key).first();
  if (!pending) return;
  await env.ATTACHMENTS.delete(key);
  await env.DB.prepare("DELETE FROM contact_uploads WHERE screenshot_key = ?").bind(key).run();
}

export async function submitContact(env, payload, now = Date.now()) {
  const { values, image, platform, osMajor } = validate(payload);
  const id = values[0];
  // Legacy and explicitly tagged Windows retries share the pre-migration digest.
  const canonical = [...values, payload.screenshot?.base64 ?? null];
  if (platform !== "windows") canonical.push(platform, osMajor);
  const encoded = new TextEncoder().encode(JSON.stringify(canonical));
  const hash = btoa(String.fromCharCode(...new Uint8Array(await crypto.subtle.digest("SHA-256", encoded))));
  const lookup = env.DB.prepare("SELECT request_hash FROM contacts WHERE id = ?").bind(id);
  let key = null;
  if (image) {
    const prior = await lookup.first();
    if (prior) return replay(id, hash, prior);
    key = `contact/${crypto.randomUUID()}.${image.mime === "image/png" ? "png" : "jpg"}`;
    await env.DB.prepare("INSERT INTO contact_uploads(screenshot_key, expires_at) VALUES (?, ?)")
      .bind(key, now + 3_600_000).run();
  }

  let saved;
  try {
    if (image) {
      const stored = await env.ATTACHMENTS.put(key, image.bytes, {
        httpMetadata: { contentType: image.mime, contentDisposition: "attachment", cacheControl: "no-store" }
      });
      if (!stored) throw new Error("Screenshot unavailable");
    }
    // The contact_saved trigger creates exactly one outbox row in this same transaction.
    saved = await env.DB.prepare(`INSERT INTO contacts
      (id, kind, subject, message, name, email, version, windows_build, mode,
       screenshot_mime, platform, os_major, screenshot_key, request_hash, created_at, expires_at)
      SELECT ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?
      WHERE ? IS NULL OR EXISTS
        (SELECT 1 FROM contact_uploads WHERE screenshot_key = ? AND expires_at > 0)
      ON CONFLICT(id) DO NOTHING RETURNING id`)
      .bind(...values, platform, osMajor, key, hash, now, now + 90 * DAY, key, key).first();
  } finally {
    // A failed deletion leaves a durable marker for the scheduled sweep.
    if (key && !saved) await discardUpload(env, key).catch(() => {});
  }
  if (saved) return { saved: true, id, duplicate: false };
  const prior = await lookup.first();
  if (!prior) throw new Error("Contact unavailable");
  return replay(id, hash, prior);
}

export async function pruneContacts(env, now = Date.now()) {
  // Stage only opaque keys before deleting expired messages and their mail.
  // Both queries see the same ordered slice inside the D1 batch, even on ties.
  const expired = "SELECT id FROM contacts WHERE expires_at <= ? ORDER BY expires_at, id LIMIT 80";
  const [uploads, attachments] = await env.DB.batch([
    env.DB.prepare(`UPDATE contact_uploads SET expires_at = 0
      WHERE screenshot_key IN (SELECT screenshot_key FROM contact_uploads
        WHERE expires_at <= ? ORDER BY expires_at LIMIT 80) RETURNING screenshot_key`).bind(now),
    env.DB.prepare(`INSERT INTO contact_uploads(screenshot_key, expires_at)
      SELECT screenshot_key, 0 FROM contacts WHERE screenshot_key IS NOT NULL AND id IN (${expired})
      RETURNING screenshot_key`).bind(now),
    env.DB.prepare(`DELETE FROM contacts WHERE id IN (${expired})`).bind(now)
  ]);
  const keys = [...uploads.results, ...attachments.results].map(row => row.screenshot_key);
  if (!keys.length) return;
  await env.ATTACHMENTS.delete(keys);
  await env.DB.prepare(`DELETE FROM contact_uploads
    WHERE screenshot_key IN (SELECT value FROM json_each(?))`).bind(JSON.stringify(keys)).run();
}
