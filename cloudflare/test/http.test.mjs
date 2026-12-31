import test from "node:test";
import assert from "node:assert/strict";
import { receive } from "../src/http.mjs";
import { makeEnv } from "./helpers.mjs";

const endpoint = "http://127.0.0.1:8787";
const contact = { id: crypto.randomUUID(), kind: "idea", subject: "Local", message: "Synthetic" };
function post(path, body, headers = {}) {
  return new Request(endpoint + path, {
    method: "POST", headers: { "content-type": "application/json; charset=utf-8", ...headers },
    body, duplex: "half"
  });
}

function setup(t) {
  const env = makeEnv();
  t.after(() => env.DB.close());
  env.CONTACT_LIMIT = env.INSIGHTS_LIMIT = { async limit() { return { success: true }; } };
  return env;
}

test("no public read paths, browser submissions or forwarded context", async t => {
  const env = setup(t);
  for (const path of ["/", "/admin", "/v1/contact/" + contact.id, "/v1/inbox", "/v1/analytics", "/v1/insights/"])
    assert.equal((await receive(new Request(endpoint + path), env)).status, 404);
  for (const method of ["GET", "OPTIONS", "DELETE"]) {
    const response = await receive(new Request(endpoint + "/v1/contact", { method }), env);
    assert.equal(response.status, 405);
    assert.equal(response.headers.get("allow"), "POST");
    assert.equal(response.headers.get("access-control-allow-origin"), null);
  }
  const json = JSON.stringify(contact);
  for (const headers of [{ origin: "null" }, { cookie: "sid=123" }])
    assert.equal((await receive(post("/v1/contact", json, headers), env)).status, 400);
  assert.equal((await receive(post("/v1/contact?debug", json), env)).status, 400);
  for (const headers of [{ "content-type": "text/plain" }, { "content-encoding": "gzip" }])
    assert.equal((await receive(post("/v1/contact", json, headers), env)).status, 415);
  assert.equal((await env.DB.prepare("SELECT COUNT(*) n FROM contacts").first()).n, 0);
});

test("body limits include streamed bytes, invalid UTF-8, and requests without Content-Length", async t => {
  const env = setup(t);
  const stream = new ReadableStream({
    start(controller) {
      controller.enqueue(new Uint8Array(16_384));
      controller.enqueue(new Uint8Array([1]));
      controller.close();
    }
  });
  assert.equal((await receive(post("/v1/insights", stream), env)).status, 413);
  assert.equal((await receive(post("/v1/contact", "{}", { "content-length": "1440001" }), env)).status, 413);
  for (const body of ["", "x", null, new Uint8Array([0x22, 0xff, 0x22])])
    assert.equal((await receive(post("/v1/contact", body), env)).status, 400);
});

test("writes return acknowledgements only, preserve idempotency and reject mismatched retries", async t => {
  const env = setup(t);
  const submit = draft => receive(post("/v1/contact", JSON.stringify(draft)), env);
  for (const duplicate of [false, true]) {
    const r = await submit(contact);
    assert.equal(r.status, duplicate ? 200 : 201);
    assert.equal(r.headers.get("cache-control"), "no-store");
    assert.equal(r.headers.get("x-content-type-options"), "nosniff");
    assert.deepEqual(await r.json(), { saved: true, id: contact.id, duplicate });
  }
  assert.equal((await submit({ ...contact, subject: "Changed" })).status, 409);
  assert.equal((await submit({ ...contact, to: "unknown@example.invalid" })).status, 400);
});

test("a failed or exhausted limiter cannot be bypassed and errors never echo private information", async t => {
  const env = setup(t);
  env.CONTACT_LIMIT = { async limit() { return { success: false }; } };
  const send = () => receive(post("/v1/contact", JSON.stringify(contact)), env);
  const limited = await send();
  assert.equal(limited.status, 429);
  assert.equal(limited.headers.get("retry-after"), "60");
  delete env.CONTACT_LIMIT;
  const failed = await send();
  assert.equal(failed.status, 503);
  assert.deepEqual(await failed.json(), { error: "temporarily_unavailable" });
  assert.equal((await env.DB.prepare("SELECT COUNT(*) n FROM contacts").first()).n, 0);
});
