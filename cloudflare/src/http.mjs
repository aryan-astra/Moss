import { submitContact } from "./contact.mjs";
import { ingestInsights } from "./insights.mjs";

function reply(status, data, headers = {}) {
  return Response.json(data, { status, headers: {
    "Cache-Control": "no-store", "X-Content-Type-Options": "nosniff", ...headers
  }});
}

async function parseBody(request, max) {
  const tooLarge = () => Object.assign(new Error(), { status: 413 });
  if (Number(request.headers.get("content-length")) > max) throw tooLarge();
  if (!request.body) throw new RangeError();
  const reader = request.body.getReader();
  const decoder = new TextDecoder("utf-8", { fatal: true });
  let bytes = 0;
  const parts = [];
  try {
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      bytes += value.byteLength;
      if (bytes > max) {
        await reader.cancel().catch(() => {});
        throw tooLarge();
      }
      parts.push(decoder.decode(value, { stream: true }));
    }
    parts.push(decoder.decode());
    return JSON.parse(parts.join(""));
  } catch (e) {
    if (e.status === 413) throw e;
    throw new RangeError();
  } finally {
    reader.releaseLock();
  }
}

// Native submissions only. There is deliberately no public inbox, admin path,
// analytics reader, provider callback or arbitrary email destination here.
export async function receive(request, env) {
  const url = new URL(request.url);
  const support = url.pathname === "/v1/contact";
  if (!support && url.pathname !== "/v1/insights") return reply(404, { error: "unknown_route" });
  if (request.method !== "POST") return reply(405, { error: "post_only" }, { Allow: "POST" });
  if (url.search || request.headers.has("origin") || request.headers.has("cookie"))
    return reply(400, { error: "unexpected_context" });
  if (request.headers.get("content-type")?.split(";")[0].trim().toLowerCase() !== "application/json" ||
      request.headers.has("content-encoding")) return reply(415, { error: "json_required" });

  try {
    const limiter = support ? env.CONTACT_LIMIT : env.INSIGHTS_LIMIT;
    // The rate limiter uses an ephemeral edge key. Never send it into D1, R2 or email.
    const result = await limiter.limit({ key: request.headers.get("cf-connecting-ip") || "local" });
    if (!result.success) return reply(429, { error: "slow_down" }, { "Retry-After": "60" });
    const payload = await parseBody(request, support ? 1_440_000 : 16_384);
    if (!support) return reply(200, await ingestInsights(env.DB, payload));
    const receipt = await submitContact(env, payload);
    return reply(receipt.duplicate ? 200 : 201, receipt);
  } catch (e) {
    if (e instanceof RangeError) return reply(400, { error: "invalid_request" });
    if (e.status === 413) return reply(413, { error: "too_large" });
    if (e.status === 409) return reply(409, { error: "id_conflict" });
    return reply(503, { error: "temporarily_unavailable" }, { "Retry-After": "60" });
  }
}
