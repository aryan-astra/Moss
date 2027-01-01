package dev.aryanastra.moss;

import org.json.JSONException;
import org.json.JSONObject;
import org.json.JSONTokener;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;

import javax.net.ssl.HttpsURLConnection;

/** Native requests only. The WebView never gets an origin, URL or raw response. */
final class MossService {
    static final boolean AVAILABLE = !BuildConfig.SERVICE_ORIGIN.isEmpty();

    private MossService() {}

    static JSONObject contact(Feedback.Submission submission) throws JSONException {
        Feedback draft = submission.draft();
        var body = new JSONObject().put("id", submission.id()).put("kind", draft.kind())
                .put("platform", "android").put("subject", draft.subject()).put("message", draft.message());
        if (!draft.email().isEmpty()) body.put("email", draft.email());
        if (draft.osMajor() != 0) body.put("technical", new JSONObject()
                .put("platform", "android").put("version", BuildConfig.VERSION_NAME)
                .put("osMajor", draft.osMajor()).put("mode", "2d"));
        return body;
    }

    static boolean send(Feedback.Submission submission) {
        try {
            var reply = post("/v1/contact", contact(submission), null);
            return Boolean.TRUE.equals(reply.opt("saved")) && submission.id().equals(reply.opt("id"));
        } catch (IOException | JSONException | RuntimeException unavailable) {
            return false;
        }
    }

    static JSONObject payload(Insights.Batch batch) throws JSONException {
        var group = batch.group();
        var body = new JSONObject().put("schema", 1).put("platform", "android")
                .put("version", BuildConfig.VERSION_NAME).put("id", batch.id())
                .put("category", group.wire).put("counts", new JSONObject(batch.counts()));
        if (group == Insights.Group.USAGE) body.put("installation", batch.installation());
        if (group.category == Insights.Category.DIAGNOSTICS) {
            // Fingerprint a constant site name only, never a Throwable or its stack.
            body.put("feature", group.feature).put("code", group.code).put("fingerprint", fingerprint(group));
        }
        return body;
    }

    private static String fingerprint(Insights.Group group) {
        try {
            byte[] bytes = MessageDigest.getInstance("SHA-256")
                    .digest(("android:" + group.name()).getBytes(StandardCharsets.UTF_8));
            var text = new StringBuilder(16);
            for (int i = 0; i < 8; i++) text.append(Character.forDigit((bytes[i] >>> 4) & 15, 16))
                    .append(Character.forDigit(bytes[i] & 15, 16));
            return text.toString();
        } catch (NoSuchAlgorithmException impossible) { throw new AssertionError(impossible); }
    }

    static boolean report(Insights.Batch batch) {
        if (!batch.consent().active()) return false;
        try {
            var reply = post("/v1/insights", payload(batch), batch.consent());
            Object accepted = reply.opt("accepted");
            return Integer.valueOf(0).equals(accepted) || Integer.valueOf(1).equals(accepted);
        } catch (IOException | JSONException | RuntimeException unavailable) {
            return false;
        }
    }

    private static JSONObject post(String route, JSONObject payload, Insights.Consent consent)
            throws IOException, JSONException {
        if (!AVAILABLE) throw new IOException();
        byte[] bytes = payload.toString().getBytes(StandardCharsets.UTF_8);
        var request = (HttpsURLConnection) new URL(BuildConfig.SERVICE_ORIGIN + route).openConnection();
        try {
            request.setInstanceFollowRedirects(false);
            request.setUseCaches(false);
            request.setConnectTimeout(5000);
            request.setReadTimeout(10000);
            request.setRequestMethod("POST");
            request.setRequestProperty("User-Agent", "Moss-Android");
            request.setRequestProperty("Accept", "application/json");
            request.setRequestProperty("Content-Type", "application/json");
            request.setDoOutput(true);
            request.setFixedLengthStreamingMode(bytes.length);
            if (consent != null && !consent.attach(request::disconnect)) throw new IOException();
            try (var out = request.getOutputStream()) {
                if (consent != null && !consent.active()) throw new IOException();
                out.write(bytes);
            }
            int status = request.getResponseCode();
            if (status != 200 && !(status == 201 && route.equals("/v1/contact"))) throw new IOException();
            String type = request.getContentType();
            if (type == null || !type.split(";", 2)[0].trim().equalsIgnoreCase("application/json"))
                throw new IOException();
            var response = new ByteArrayOutputStream();
            try (var in = request.getInputStream()) {
                byte[] buffer = new byte[512];
                for (int n; (n = in.read(buffer)) != -1;) {
                    if (response.size() + n > 4096) throw new IOException();
                    response.write(buffer, 0, n);
                }
            }
            var json = new JSONTokener(response.toString("UTF-8"));
            var reply = new JSONObject(json);
            if (json.nextClean() != 0) throw new IOException();
            return reply;
        } finally {
            if (consent != null) consent.detach();
            request.disconnect();
        }
    }
}
