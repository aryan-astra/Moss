# Moss feedback and reporting service

Windows, Linux, macOS and Android share one submission contract. The repository runs a real Worker locally through Miniflare. The default HTTP handler accepts two kinds of submissions. An internal Worker entrypoint serves the owner dashboard. D1 holds support records and daily counters, and R2 holds optional images. This folder contains no production account, deployment target, scheduled trigger or provider credentials. The local runtime blocks Worker outbound requests, disables email and binds to 127.0.0.1.

## Try it on Windows

Use the repository's .NET SDK from `global.json`, Node 22.19 or newer and npm. The Node dependency is a development tool. It is absent from the Windows binary. Run the following from the repository root in PowerShell.

```powershell
npm --prefix cloudflare ci --ignore-scripts
.\scripts\SupportPreview.ps1 -Check -BuildOnly
npm --prefix cloudflare run preview
```

The first command is needed once per dependency change. The second builds only Windows x64, runs the support tests, exercises the Worker with a real Windows client, and smoke-tests the self-contained preview in `artifacts\SupportQA\Moss-Windows-local.exe`. Omit `-BuildOnly` to start it directly. For later sessions, use just the last command.

1. Exit any existing Moss instance from the tray. The launcher will decline to open a different running copy. It sets `MOSS_SERVICE_URL` only for its child, using a dynamically allocated loopback port. The preview shares ordinary Moss preferences with the installed app.
2. Keep the launcher running. Studio opens with your current companion. Press **Ctrl+5** and submit a synthetic message. Try an optional image with no personal information. Copy the receipt. The client confirms local storage only. No notification leaves the machine.
3. Choose **Settings → Privacy and reports**. All switches start off. Enable only the reports you want to test. Use the companion for at least a minute. For CPU buckets, allow a second sample about 15 minutes later. Choose **Turn off all** to withdraw.
4. Exit Moss from its tray menu. The launcher closes the Worker. Run `npm --prefix cloudflare run inbox` for the latest 25 receipt summaries and a 30-day aggregate report. To inspect a single ticket locally, run `npm --prefix cloudflare run inbox -- RECEIPT-ID` with the copied ID. This explicit operation prints the message and contact details to your terminal. Keep that output private. The image stays in R2.
5. To work with the HTTP endpoints separately, run `npm --prefix cloudflare start`. It uses port 8787 or `MOSS_LOCAL_PORT`. Stop it before starting another instance using the same local state. No account login is required.

Directly running the EXE without the launcher enables a manual mail draft or copy action. The preview accepts only a bare `http://127.0.0.1:PORT` origin with a port from 1024 to 65535. It disables HTTP redirects, proxy and cookie use. Only point it at your own local process. Local HTTP is intended for a single developer and synthetic submissions. Do not tunnel or publicly expose the simulator.

### Local data and tests

- The ignored `cloudflare/.local/` folder contains the local database, attachments and simulation state. A restart reapplies only missing schema migrations. Existing local data is preserved. Keep this directory private and outside any published artifacts. To reset a disposable development inbox, close the launcher first and remove only this directory after confirming you no longer need its contents.
- Contacts disappear from reads at expiry after 90 days. Cleanup runs at startup and hourly while the local process runs. Each pass removes up to 80 expired contacts and 80 abandoned uploads, retaining only opaque object keys for failed image removals. Expired contact and notification records are removed even if storage is unavailable. Aggregate reports cover at most 90 UTC days. A stopped development service performs no cleanup until the next start.
- Windows reporting settings and pending data are separate from the simulator. See [the Windows privacy guide](../windows/README.md#contact-and-optional-reports). With the checked-in disabled setting, only Windows and Linux allow a loopback preview. A change of destination requires fresh consent.
- `npm --prefix cloudflare test` runs the Node unit suite against SQLite and simulated bindings. `npm --prefix cloudflare run test:runtime` checks the Worker inside the local Cloudflare runtime, including D1, R2, RPC, rate limits, expiry and restart. `-Check` adds the real Windows transport via `MOSS_CHECKS_EXE`. Set MOSS_LINUX_CHECKS_EXE to the Linux test executable for the equivalent Linux contract check. Both clients can run in the same test. All integration writes use isolated temporary state. No real message provider participates. The Windows test runner also supports `--support-checks` for offline testing.

## Public write interface

Send a JSON object using POST and `Content-Type: application/json`. Requests with a browser Origin, cookies, query parameters or content encoding are refused. The receiver limits the body while streaming, rejects unknown payload fields and never echoes submitted text. Neither route accepts an email destination, user-supplied database query, file path or dashboard credential. A rate limiter uses a transient edge key. The application does not write IP addresses to D1, R2 or message bodies. Treat public submissions as unverified.

| Route | Input | Success |
| --- | --- | --- |
| `/v1/contact` | Up to 1,440,000 bytes. UUIDv4 `id`, `kind`, `subject`, `message` and optional platform, `name`, `email`, `technical`, `screenshot` | 201 on save, 200 for the same request. Returns `{saved:true,id,duplicate}` |
| `/v1/insights` | Up to 16,384 bytes. `schema:1`, random 32-character lowercase hex `id`, `platform`, version, category, counts and only the category-specific fields | 200 with `{accepted:1}` for a new batch or `{accepted:0}` on replay |

Platforms are windows, linux, macos and android. Legacy contacts without a platform default to Windows. A changed contact reusing an ID returns 409. Invalid requests, oversized bodies and wrong media types return 400, 413 and 415. Throttling returns 429. An unavailable binding returns 503. Clients keep a failed contact draft in the open form and retry unchanged content with its original ID. A contact insert and its notification record commit together. Failed or duplicate attachment writes leave no accessible orphan.

**Contact** accepts bug, idea, question, praise or other. Subject and message are required and limited to 120 and 4,000 characters respectively. Optional name and reply address allow 80 and 254 characters. `technical` can include version, Windows build or OS major, platform and rendering mode, depending on the client. The macOS client omits the technical block. `screenshot` contains an image/png or image/jpeg MIME type and base64 data. The Windows picker accepts up to 16 MiB, 24 MP and 8,192 pixels per side. It re-encodes the selection to at most 1 MiB and 1,920 pixels per side, discarding the source metadata. The Worker checks the encoded size, container framing and dimensions. Treat file contents as untrusted and serve them only through authorized download handlers.

**Reports** use sparse, positive integer counters from [the allowlist](src/insights.mjs). Usage alone includes a random installation value rotated monthly in UTC. Its monthly digest supports aggregate counts of participating installations. Error batches include feature, coarse code and a signature derived from app code locations. Performance batches use ranges. The reporter runs only after consent with a configured endpoint. On Windows it starts after about one minute and runs every 15 minutes, with one same-day retry. Pausing or withdrawing cancels pending sends. There is no flush on exit. Only one sanitized terminating-error signature can be saved for a subsequent launch with matching version and consent within seven days. Diagnostics currently cover terminating managed exceptions and selected handled update and preference-save failures. Reports are best effort.

## Dashboard interface

For cross-platform views, call the private binding once per platform. The two report methods default to Windows for compatibility. Use the explicit platform for each source and keep missing coverage distinct from zero. The ticket summary and list default to all platforms and accept an optional platform filter. The summary also returns counts by platform.

From the repository root, `node cloudflare/test/dashboard-sample.mjs` prints a synthetic JSON example of the real private responses for two grouped tickets and seven complete UTC days. It uses fresh disposable bindings. The generated sample contains gaps and independent reporting categories for UI testing.

Use the named `MossDashboard` entrypoint of [worker.mjs](src/worker.mjs) via a [Cloudflare service binding](https://developers.cloudflare.com/workers/runtime-apis/bindings/service-bindings/rpc/). Only the trusted, authenticated owner backend should hold this binding. The dashboard must verify the owner for every request, check mutation origins, encode untrusted text and avoid caching private data. No public read route exists. The test harness uses a dummy caller with no reader HTTP interface.

| Server call | Result |
| --- | --- |
| `env.MOSS.insights(30, "linux")` | 1–90 trailing UTC days, including today. Dates, daily and monthly activity, usage, errors, performance, versions, grouped errors and truncation flags |
| `env.MOSS.insightsRange({from,through,platform})` | Inclusive YYYY-MM-DD UTC dates within the last 90 days. Same report plus sparse `dailyMetrics` rows with day, usage, errors and performance. Use for completed-day comparisons |
| `env.MOSS.ticketSummary({platform})` | Total live submissions including duplicates, counts by status, kind and notification state, and a delivery-enabled flag. No identifiers or message details |
| `env.MOSS.listTickets({limit:25,platform})` | `items` and `nextCursor`, filtered optionally by status or groupId. No free text or reply addresses |
| `env.MOSS.getTicket({id})` | Individual details and notification state, or null after expiry or deletion |
| `env.MOSS.getAttachment({id})` | Private no-store attachment response, or 404 |
| `env.MOSS.setTicketStatus({id,status})` | Accepts new, investigating or resolved. Returns a success flag |
| `env.MOSS.groupTickets({id,duplicateOf})` | Groups under a live original, or detaches with null |
| `env.MOSS.listGroups({limit:25})` | Group IDs, creation times and sizes. Both list methods accept an opaque cursor and a limit of 1–100 |
| `env.MOSS.linkIssue({id,issueNumber})` | Links an existing aryan-astra/Moss issue number or clears the link with null. No issue is created |
| `env.MOSS.deleteTicket({id})` | Deletes the ticket, its stored image and the local notification row. Already accepted email cannot be withdrawn |

Returning installations have observations on at least two distinct days in the same UTC month within the requested window. Do not sum overlapping days, versions or different months into unique people. Separate consent populations prevent calculating crash rates per launch. Timing buckets are mutually exclusive. A late active frame exceeds 1.5 times that display's target interval. Missing coverage should remain unknown.

## Before any future online release

The following is a review checklist. The local preview creates none of these resources.

1. Authorize a production service, dedicated D1 database bound as `DB` and a private R2 bucket bound as `ATTACHMENTS`. Apply all five SQL migrations in numeric order. Existing installations must apply only missing migrations. Migrations 0004 and 0005 preserve Windows records. Avoid copying any preview state. Bind separate `CONTACT_LIMIT` and `INSIGHTS_LIMIT` rate limiters. Local defaults are 8 and 60 calls per minute per key. Review abuse controls, quotas, logging and backup retention before connecting public clients.
2. Protect the separate dashboard and all API and preview routes with an owner policy. Bind `MOSS` to `MossDashboard` internally. Keep the contact destination separate from the login allowlist. Verify owner authorization, attachment handling, retention and deletion end to end before enabling writes from released clients.
3. For email, use a verified sender as `MAIL_FROM`, store `RESEND_API_KEY` as a server secret and separately enable `MAIL_ENABLED` with the string `true` only for a reviewed environment. Review queued messages first. The sole recipient is **aryan.connectit@gmail.com**. The full plain-text submission and selected app details are included. Optional reply mail goes into Reply-To. Images are referenced only in the inbox. No Gmail password belongs in Moss.
4. Review an appropriate scheduled handler for retries and cleanup. The outbox claims up to five entries per run, allows up to six attempts within 23 hours of creation, even for first delivery, and uses the ticket ID under [Resend's idempotency policy](https://resend.com/docs/dashboard/emails/idempotency-keys). A sent state records provider acceptance. Inbox arrival is unverified. Test with authorized staging data before sending real notifications.
5. Require an explicit production HTTPS destination, new user-facing disclosures and fresh reporting choices in the client. After validating the Worker, replace the single word disabled in config/service-origin.txt with its bare lowercase HTTPS origin, without a trailing slash, port, path, query, or credentials. Rebuild all clients. This embeds the destination in the app, so an environment variable cannot switch a production build to a different service. Do not commit any provider secret. Validate the stable update path on an installed Windows build, use a newer release version and keep portable updates manual. No release is performed by this project folder.
