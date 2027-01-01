import assert from "node:assert/strict";
import test from "node:test";
import { crc32 } from "node:zlib";
import { isValidEmail, pruneContacts, submitContact } from "../src/contact.mjs";
import { makeEnv, migrationSql } from "./helpers.mjs";

const now = Date.UTC(2026, 0, 1);
const expires = now + 90 * 86_400_000;
const id = "240e8154-43e8-4828-a694-e02dd920334a";
const contact = { id, kind: "bug", subject: "Pocket", message: "Cannot open it." };
const technical = { version: "2.7.1", windowsBuild: 26100, mode: "2d" };
const screenshot = {
  mime: "image/png",
  base64: "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/w8AAgMBAJ+bKz8AAAAASUVORK5CYII="
};
const withImage = { ...contact, screenshot };

function setup(t) {
  const env = makeEnv();
  t.after(() => env.DB.close());
  return env;
}

async function counts(env) {
  return env.DB.prepare(`SELECT (SELECT count(*) FROM contacts) AS contacts,
    (SELECT count(*) FROM mail_outbox) AS mail, (SELECT count(*) FROM contact_uploads) AS uploads`).first();
}

test("only the submitted fields are stored and only a receipt is returned", async t => {
  const env = setup(t);
  delete env.ATTACHMENTS;
  const request = { ...contact, subject: " Pocket ", message: "  First\r\n\tSecond 🐱  " };
  assert.deepEqual(await submitContact(env, request, now), { saved: true, id, duplicate: false });
  const row = await env.DB.prepare(`SELECT subject, message, name, email, version, windows_build, mode,
    screenshot_key, screenshot_mime, created_at, expires_at FROM contacts`).first();
  assert.deepEqual(row, {
    subject: "Pocket", message: "First\r\n\tSecond 🐱", name: null, email: null, version: null,
    windows_build: null, mode: null, screenshot_key: null, screenshot_mime: null,
    created_at: now, expires_at: expires
  });
  const mail = await env.DB.prepare("SELECT contact_id, state, attempts, next_attempt_at FROM mail_outbox").first();
  assert.deepEqual(mail, { contact_id: id, state: "queued", attempts: 0, next_attempt_at: now });
});

test("pre-platform Windows receipts can be retried with or without the new tag", async t => {
  const env = makeEnv({ throughMigration: "0004_insights_platforms.sql" });
  t.after(() => env.DB.close());
  // The original digest was computed over the ordered Windows fields, including
  // a null placeholder for each missing optional value and screenshot.
  await env.DB.prepare(`INSERT INTO contacts
    (id, kind, subject, message, version, windows_build, mode, request_hash, created_at, expires_at)
    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`)
    .bind(id, contact.kind, contact.subject, contact.message, technical.version, technical.windowsBuild,
      technical.mode, "2NkYld2epdPzAS65u1v3tHGtTWlFyZHevtffXHDURJw=", now, expires).run();
  await env.DB.exec(migrationSql("0005_contact_platforms.sql"));
  for (const platform of [undefined, "windows"]) {
    const receipt = await submitContact(env, { ...contact, technical, platform }, now + 1);
    assert.deepEqual(receipt, { id, saved: true, duplicate: true });
  }
  assert.deepEqual(await counts(env), { contacts: 1, mail: 1, uploads: 0 });
  assert.deepEqual(await env.DB.prepare("SELECT platform, os_major FROM contacts").first(),
    { platform: "windows", os_major: null });
});

test("a platform alone does not collect technical details, and changing it conflicts", async t => {
  for (const platform of ["windows", "linux", "macos", "android"]) {
    const env = setup(t);
    const payload = { ...contact, platform };
    assert.equal((await submitContact(env, payload, now)).duplicate, false);
    assert.deepEqual(await env.DB.prepare("SELECT platform, os_major, version, windows_build, mode FROM contacts").first(),
      { platform, os_major: null, version: null, windows_build: null, mode: null });
    assert.equal((await submitContact(env, payload, now + 1)).duplicate, true);
    const other = platform === "windows" ? "android" : "windows";
    await assert.rejects(submitContact(env, { ...payload, platform: other }, now + 1), { status: 409 });
  }
});

test("non-Windows details identify the platform and participate in retry matching", async t => {
  for (const platform of ["linux", "macos", "android"]) {
    const env = setup(t);
    const details = { platform, version: "2.7.1", mode: "3d", osMajor: 12 };
    const payload = { ...withImage, technical: details };
    await submitContact(env, payload, now);
    assert.deepEqual(await env.DB.prepare("SELECT platform, os_major, version, windows_build, mode FROM contacts").first(),
      { platform, os_major: 12, version: "2.7.1", windows_build: null, mode: "3d" });
    assert.equal((await submitContact(env, { ...payload, platform }, now + 1)).duplicate, true);
    for (const change of [{ osMajor: 13 }, { platform: platform === "linux" ? "android" : "linux" }]) {
      await assert.rejects(submitContact(env, { ...payload, technical: { ...details, ...change } }, now + 1), { status: 409 });
    }
    assert.equal((await env.ATTACHMENTS.list()).objects.length, 1);
    assert.deepEqual(await counts(env), { contacts: 1, mail: 1, uploads: 0 });
  }
});

test("rejects mismatched, malformed or identifying platform details before storing anything", async t => {
  const env = setup(t);
  const details = { platform: "macos", version: "2.7.1", mode: "2d", osMajor: 15 };
  for (const update of [
    ...[null, "", "MacOS", "ios", ["windows"], 0].map(platform => ({ platform })),
    { platform: "linux", technical }, { platform: "android", technical: details },
    { platform: "windows", technical: details }, { technical: { ...technical, osMajor: 10 } },
    ...[{ platform: undefined }, { platform: null }, { windowsBuild: 19045 }, { device: "private" },
      { version: "2" }, { mode: "4d" }, ...[undefined, null, -1, 0, 1.2, 1000, "15"].map(osMajor => ({ osMajor }))]
      .map(extra => ({ platform: "macos", technical: { ...details, ...extra } }))
  ]) {
    await assert.rejects(submitContact(env, { ...withImage, ...update }, now), RangeError);
  }
  assert.deepEqual(await counts(env), { contacts: 0, mail: 0, uploads: 0 });
  assert.equal((await env.ATTACHMENTS.list()).objects.length, 0);
});

test("validation rejects unknown fields, malformed values and header controls before storage", async t => {
  const env = setup(t);
  const invalid = [
    { id: id.toUpperCase() }, { id: id.replace("-4828", "-3828") }, { id: [id] }, { kind: "feedback" },
    { message: "  " }, { subject: "" }, { message: "x".repeat(4001) }, { subject: "🐱".repeat(61) },
    { subject: "\tInjected" }, { name: "Name\r\nBcc: someone" }, { subject: "a\u2029b" },
    { name: "x".repeat(81) }, { name: null }, { email: null }, { message: "A\u0000B" },
    { message: "Bad\ud800" }, { deviceId: "unused" }, { email: "user@example.test\r\n" },
    { technical: null }, { technical: [] }, { technical: { ...technical, username: "unused" } },
    { technical: { ...technical, version: "v2.7.1" } }, { technical: { ...technical, mode: "vr" } },
    { technical: { ...technical, windowsBuild: 100000 } }, { technical: { ...technical, windowsBuild: 9999 } },
    { technical: { ...technical, windowsBuild: 12345.5 } }, { technical: { version: "1.0.0" } },
    { screenshot: null }, { screenshot: { ...screenshot, path: "unused" } },
    { screenshot: { ...screenshot, mime: "image/jpeg" } }, { screenshot: { ...screenshot, mime: "image/gif" } },
    ...["", "???", screenshot.base64 + "\n", screenshot.base64.slice(0, -4), "iVBORw0KGgo=", "/9j/2Q=="]
      .map(base64 => ({ screenshot: { ...screenshot, base64 } }))
  ];
  for (const payload of [null, [], {}, ...invalid.map(fields => ({ ...contact, ...fields }))]) {
    await assert.rejects(submitContact(env, payload), RangeError);
  }
  assert.deepEqual(await counts(env), { contacts: 0, mail: 0, uploads: 0 });
  assert.equal((await env.ATTACHMENTS.list()).objects.length, 0);
});

test("only a single valid email address is usable for replies", () => {
  assert.equal(isValidEmail("a.b+tag@a-b.example"), true);
  for (const value of [null, [], "", "user@localhost", ".a@b.co", "a..b@b.co", "a@example-.test",
    "a@123.4", "Bob <b@example.co>", "a@example.co,b@example.co", "a@example.co\n",
    "a@b.co@b.co", "x".repeat(65) + "@x.test", "a@" + "x".repeat(64) + ".test"]) {
    assert.equal(isValidEmail(value), false);
  }
});

test("the Worker keeps the same maximum image dimensions as the Windows encoder", async t => {
  const env = setup(t);
  for (const offset of [16, 20]) {
    const data = Buffer.from(screenshot.base64, "base64");
    data.writeUInt32BE(1921, offset);
    await assert.rejects(submitContact(env, { ...contact,
      screenshot: { ...screenshot, base64: data.toString("base64") } }, now), RangeError);
  }
  assert.deepEqual(await counts(env), { contacts: 0, mail: 0, uploads: 0 });
});

test("canonical retries keep the original contact, mail state and private screenshot", async t => {
  const env = setup(t);
  const payload = { ...withImage, technical, email: "a+tag@example.test", name: "  Ada  " };
  await submitContact(env, payload, now);
  await env.DB.exec("UPDATE mail_outbox SET state = 'sent', attempts = 1");
  const row = await env.DB.prepare("SELECT * FROM contacts").first();
  assert.equal(row.name, "Ada");
  assert.equal(row.email, payload.email);
  assert.equal(row.version, technical.version);
  assert.equal(row.windows_build, technical.windowsBuild);
  assert.equal(row.mode, technical.mode);
  assert.match(row.screenshot_key, /^contact\/[a-f0-9-]{36}\.png$/);
  assert.ok(!row.screenshot_key.includes(id));
  const file = await env.ATTACHMENTS.get(row.screenshot_key);
  assert.equal(file.httpMetadata.contentType, screenshot.mime);
  assert.equal(file.httpMetadata.cacheControl, "no-store");
  assert.equal(Buffer.from(await file.arrayBuffer()).toString("base64"), screenshot.base64);
  env.ATTACHMENTS.put = () => assert.fail("Replay must not reupload");
  const retry = { ...payload, technical: { mode: "2d", windowsBuild: 26100, version: "2.7.1" }, name: "Ada" };
  assert.deepEqual(await submitContact(env, retry, now + 1), { saved: true, id, duplicate: true });
  for (const update of [{ message: "Different" }, { screenshot: undefined }, { email: "b@example.test" }]) {
    await assert.rejects(submitContact(env, { ...payload, ...update }, now + 1), { status: 409 });
  }
  assert.deepEqual(await counts(env), { contacts: 1, mail: 1, uploads: 0 });
  assert.equal(await env.DB.prepare("SELECT state FROM mail_outbox").first("state"), "sent");
  assert.deepEqual(await env.DB.prepare("SELECT * FROM contacts").first(), row);
});

test("accepts a Windows JPEG and rejects reusing its ID with a different screenshot", async t => {
  const env = setup(t);
  // A one-pixel image encoded by System.Drawing.
  const base64 =
    "/9j/4AAQSkZJRgABAQEAYABgAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQ" +
    "ERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQU" +
    "FBQUFBQUFBQUFBQUFBT/wAARCAABAAEDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAA" +
    "AgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6" +
    "Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXG" +
    "x8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREA" +
    "AgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5" +
    "OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPE" +
    "xcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwD8qqKKKAP/2Q==";
  const jpeg = { mime: "image/jpeg", base64 };
  await submitContact(env, { ...contact, screenshot: jpeg }, now);
  await assert.rejects(submitContact(env, withImage, now), { status: 409 });
  const { objects } = await env.ATTACHMENTS.list();
  assert.equal(objects.length, 1);
  assert.match(objects[0].key, /\.jpg$/);
  assert.equal(objects[0].httpMetadata.contentType, jpeg.mime);
});

test("concurrent uploads keep only the winning object and queue one notification", async t => {
  const env = setup(t);
  const put = env.ATTACHMENTS.put;
  const gate = Promise.withResolvers();
  let uploads = 0;
  env.ATTACHMENTS.put = async (...args) => {
    if (++uploads === 3) gate.resolve();
    await gate.promise;
    return put(...args);
  };
  const results = await Promise.all([1, 2, 3].map(() => submitContact(env, withImage, now)));
  assert.equal(results.filter(r => r.duplicate).length, 2);
  assert.deepEqual(await counts(env), { contacts: 1, mail: 1, uploads: 0 });
  const key = await env.DB.prepare("SELECT screenshot_key FROM contacts").first("screenshot_key");
  assert.deepEqual((await env.ATTACHMENTS.list()).objects.map(o => o.key), [key]);
});

test("a failed outbox insert rolls back contact and attachment together", async t => {
  const env = setup(t);
  await env.DB.exec(`CREATE TRIGGER reject_mail BEFORE INSERT ON mail_outbox
    BEGIN SELECT RAISE(ABORT, 'No mail'); END;`);
  await assert.rejects(submitContact(env, withImage, now), /No mail/);
  assert.deepEqual(await counts(env), { contacts: 0, mail: 0, uploads: 0 });
  assert.equal((await env.ATTACHMENTS.list()).objects.length, 0);
});

test("a lost D1 acknowledgement cannot erase a committed screenshot", async t => {
  const env = setup(t);
  const prepare = env.DB.prepare;
  env.DB.prepare = sql => {
    const query = prepare(sql);
    if (!sql.startsWith("INSERT INTO contacts")) return query;
    return { bind: (...args) => ({ async first() {
      await query.bind(...args).first();
      throw new Error("Lost acknowledgement");
    } }) };
  };
  await assert.rejects(submitContact(env, withImage, now), /Lost acknowledgement/);
  env.DB.prepare = prepare;
  assert.equal((await submitContact(env, withImage, now)).duplicate, true);
  assert.deepEqual(await counts(env), { contacts: 1, mail: 1, uploads: 0 });
  assert.equal((await env.ATTACHMENTS.list()).objects.length, 1);
});

test("a failed upload and failed rollback leave a durable cleanup record", async t => {
  const env = setup(t);
  const { put, delete: remove } = env.ATTACHMENTS;
  env.ATTACHMENTS.put = async (...args) => {
    await put(...args);
    throw new Error("Upload timeout");
  };
  env.ATTACHMENTS.delete = async () => { throw new Error("R2 offline"); };
  await assert.rejects(submitContact(env, withImage, now), /Upload timeout/);
  assert.deepEqual(await counts(env), { contacts: 0, mail: 0, uploads: 1 });
  env.ATTACHMENTS.delete = remove;
  await pruneContacts(env, now + 1);
  assert.deepEqual(await counts(env), { contacts: 0, mail: 0, uploads: 0 });
  assert.equal((await env.ATTACHMENTS.list()).objects.length, 0);
});

test("R2 downtime retains an opaque retry key while expired messages and mail are removed", async t => {
  const env = setup(t);
  await submitContact(env, withImage, now);
  await submitContact(env, { ...withImage, id: crypto.randomUUID() }, now + 1);
  await pruneContacts(env, expires - 1);
  assert.deepEqual(await counts(env), { contacts: 2, mail: 2, uploads: 0 });
  const remove = env.ATTACHMENTS.delete;
  env.ATTACHMENTS.delete = async () => { throw new Error("R2 offline"); };
  await assert.rejects(pruneContacts(env, expires), /R2 offline/);
  assert.deepEqual(await counts(env), { contacts: 1, mail: 1, uploads: 1 });
  assert.equal(await env.DB.prepare("SELECT id FROM contacts WHERE id = ?").bind(id).first(), null);
  assert.equal((await env.ATTACHMENTS.list()).objects.length, 2);
  env.ATTACHMENTS.delete = remove;
  await pruneContacts(env, expires);
  assert.deepEqual(await counts(env), { contacts: 1, mail: 1, uploads: 0 });
  assert.equal((await env.ATTACHMENTS.list()).objects.length, 1);
  assert.notEqual(await env.DB.prepare("SELECT id FROM contacts").first("id"), id);
});

test("decoded screenshot size is capped at exactly one MiB", async t => {
  const env = setup(t);
  function padded(size) {
    const png = Buffer.from(screenshot.base64, "base64");
    const chunk = Buffer.alloc(size - png.length);
    chunk.writeUInt32BE(chunk.length - 12);
    chunk.write("teST", 4);
    chunk.writeUInt32BE(crc32(chunk.subarray(4, -4)), chunk.length - 4);
    const base64 = Buffer.concat([png.subarray(0, -12), chunk, png.subarray(-12)]).toString("base64");
    return { ...contact, screenshot: { ...screenshot, base64 } };
  }
  await assert.rejects(submitContact(env, padded(1_048_577), now), RangeError);
  assert.equal((await submitContact(env, padded(1_048_576), now)).saved, true);
});
