-- Times are UTC milliseconds. Nothing here references an analytics identifier.
CREATE TABLE contacts (
    id TEXT PRIMARY KEY NOT NULL,
    request_hash TEXT NOT NULL,
    kind TEXT NOT NULL CHECK (kind IN ('bug', 'idea', 'question', 'praise', 'other')),
    subject TEXT NOT NULL,
    message TEXT NOT NULL,
    name TEXT,
    email TEXT,
    version TEXT,
    windows_build INTEGER,
    mode TEXT CHECK (mode IN ('2d', '3d')),
    screenshot_key TEXT UNIQUE,
    screenshot_mime TEXT CHECK (screenshot_mime IN ('image/png', 'image/jpeg')),
    created_at INTEGER NOT NULL,
    expires_at INTEGER NOT NULL,
    CHECK ((screenshot_key IS NULL) = (screenshot_mime IS NULL))
);
CREATE INDEX contacts_expiry ON contacts(expires_at);

CREATE TABLE mail_outbox (
    contact_id TEXT PRIMARY KEY NOT NULL REFERENCES contacts(id) ON DELETE CASCADE,
    state TEXT NOT NULL DEFAULT 'queued' CHECK (state IN ('queued', 'sending', 'sent', 'failed')),
    attempts INTEGER NOT NULL DEFAULT 0,
    next_attempt_at INTEGER,
    lease_until INTEGER,
    lease_id TEXT,
    sent_at INTEGER,
    last_error TEXT,
    first_attempt_at INTEGER
);
CREATE INDEX mail_due ON mail_outbox(state, next_attempt_at);
CREATE INDEX mail_leases ON mail_outbox(state, lease_until);

-- Register each object before putting it into R2. The sweeper can recover a
-- stranded upload even if the Worker stops before the contact is committed.
CREATE TABLE contact_uploads (
    screenshot_key TEXT PRIMARY KEY NOT NULL,
    expires_at INTEGER NOT NULL
);
CREATE INDEX contact_upload_expiry ON contact_uploads(expires_at);

-- The outbox row and ownership transfer commit with the contact. An ignored
-- duplicate insert cannot enqueue more mail or adopt a competing upload.
CREATE TRIGGER contact_saved AFTER INSERT ON contacts
BEGIN
    INSERT INTO mail_outbox(contact_id, next_attempt_at) VALUES (NEW.id, NEW.created_at);
    DELETE FROM contact_uploads WHERE screenshot_key = NEW.screenshot_key;
END;
