package dev.aryanastra.moss;

import android.annotation.SuppressLint;
import android.content.Context;
import android.net.Uri;
import android.view.ViewGroup;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.util.HashMap;
import java.util.regex.Pattern;

/** Both surfaces are entirely local. The virtual origin gives ES modules a shared origin. */
final class PetWebView {
    static final String ORIGIN = "https://appassets.androidplatform.net";
    private static final Pattern ASSET = Pattern.compile(
            "/(?:studio|float|pet)/(?:[A-Za-z0-9_-]+/)*[A-Za-z0-9_-]+\\.(?:js|css|html|webp|png|woff2|mp3|svg)");

    private PetWebView() {}

    @SuppressLint("SetJavaScriptEnabled")
    @SuppressWarnings("deprecation")
    static WebView create(Context context, Runnable ready, Runnable rendererGone) {
        WebView view = new WebView(context);
        WebSettings settings = view.getSettings();
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        settings.setAllowFileAccessFromFileURLs(false);
        settings.setAllowUniversalAccessFromFileURLs(false);
        settings.setBlockNetworkLoads(true);
        settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        settings.setJavaScriptEnabled(true);
        view.setWebViewClient(new WebViewClient() {
            @Override public void onPageFinished(WebView v, String url) {
                if (ready != null && (ORIGIN + "/studio/index.html").equals(url)) ready.run();
            }

            @Override public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail detail) {
                // Android can reclaim a renderer under memory pressure. Both
                // surfaces may share it, so each owner retires only its own view.
                if (v.getParent() instanceof ViewGroup parent) parent.removeView(v);
                v.destroy();
                rendererGone.run();
                return true;
            }

            @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest request) {
                // Only the initial, native loadUrl() is allowed to select a page.
                return true;
            }

            @Override public WebResourceResponse shouldInterceptRequest(WebView v, WebResourceRequest request) {
                if (!"GET".equals(request.getMethod())) return missing();
                return respond(context, request.getUrl());
            }
        });
        return view;
    }

    static WebResourceResponse respond(Context context, Uri url) {
        String path = url.getEncodedPath();
        if (!"https".equals(url.getScheme()) || !"appassets.androidplatform.net".equals(url.getEncodedAuthority())
                || path == null || !ASSET.matcher(path).matches()) return missing();
        String mime = switch (path.substring(path.lastIndexOf('.') + 1)) {
            case "js" -> "text/javascript";
            case "css" -> "text/css";
            case "html" -> "text/html";
            case "woff2" -> "font/woff2";
            case "mp3" -> "audio/mpeg";
            case "svg" -> "image/svg+xml";
            case "webp" -> "image/webp";
            default -> "image/png";
        };
        var headers = new HashMap<String, String>();
        headers.put("Cache-Control", "no-store");
        headers.put("X-Content-Type-Options", "nosniff");
        headers.put("Content-Security-Policy", "default-src 'self'; style-src 'self' 'unsafe-inline'; "
                + "media-src 'none'; object-src 'none'; frame-src 'none'; frame-ancestors 'none'; connect-src 'none'; "
                + "worker-src 'none'; base-uri 'none'; form-action 'none'");
        try {
            // Use the native sound bridge instead of HTML media so a short
            // reaction never asks another app to surrender audio focus.
            String asset = "/pet/art/sound.js".equals(path) ? "studio/sound.js" : path.substring(1);
            return new WebResourceResponse(mime, mime.startsWith("text/") ? "UTF-8" : null,
                    200, "OK", headers, context.getAssets().open(asset));
        } catch (IOException missing) {
            return missing();
        }
    }

    private static WebResourceResponse missing() {
        return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found", null,
                new ByteArrayInputStream(new byte[0]));
    }
}
