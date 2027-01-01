-- All pre-migration clients were Windows builds. Their request hashes and
-- queued notifications must still work if retried after the upgrade.
ALTER TABLE contacts ADD COLUMN platform TEXT NOT NULL DEFAULT 'windows'
    CHECK (platform IN ('windows', 'linux', 'macos', 'android'));
ALTER TABLE contacts ADD COLUMN os_major INTEGER
    CHECK (os_major IS NULL OR
        (platform <> 'windows' AND typeof(os_major) = 'integer' AND os_major BETWEEN 1 AND 999))
    CHECK (platform = 'windows' OR windows_build IS NULL);

CREATE INDEX inbox_platform ON contacts(platform, created_at DESC, id DESC);
