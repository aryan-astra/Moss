-- All earlier insight rows came from Windows. Keep their hashes intact, including
-- the separate receipt table, so in-flight retries still find the same receipt.
-- The platform leads each key for bounded per-platform UTC range reads.
ALTER TABLE insight_activity RENAME TO insight_activity_windows;
CREATE TABLE insight_activity (
    platform TEXT NOT NULL CHECK (platform IN ('windows', 'linux', 'macos', 'android')),
    day TEXT NOT NULL,
    version TEXT NOT NULL,
    installation_hash TEXT NOT NULL CHECK (length(installation_hash) = 64),
    PRIMARY KEY (platform, day, version, installation_hash)
) WITHOUT ROWID;
INSERT INTO insight_activity(platform, day, version, installation_hash)
    SELECT 'windows', day, version, installation_hash FROM insight_activity_windows;
DROP TABLE insight_activity_windows;

ALTER TABLE insight_totals RENAME TO insight_totals_windows;
CREATE TABLE insight_totals (
    platform TEXT NOT NULL CHECK (platform IN ('windows', 'linux', 'macos', 'android')),
    day TEXT NOT NULL,
    version TEXT NOT NULL,
    category TEXT NOT NULL CHECK (category IN ('usage', 'errors', 'performance')),
    metric TEXT NOT NULL,
    feature TEXT NOT NULL,
    code TEXT NOT NULL,
    fingerprint TEXT NOT NULL,
    total INTEGER NOT NULL CHECK (total > 0),
    PRIMARY KEY (platform, day, version, category, metric, feature, code, fingerprint),
    CHECK (
        (category = 'errors' AND feature <> '' AND code <> '' AND length(fingerprint) = 16)
        OR (category <> 'errors' AND feature = '' AND code = '' AND fingerprint = '')
    )
) WITHOUT ROWID;
INSERT INTO insight_totals(platform, day, version, category, metric, feature, code, fingerprint, total)
    SELECT 'windows', day, version, category, metric, feature, code, fingerprint, total
    FROM insight_totals_windows;
DROP TABLE insight_totals_windows;

-- WITHOUT ROWID indexes already carry the primary key. Including total covers
-- the grouped error query without reading unrelated usage or timing buckets.
CREATE INDEX insight_errors ON insight_totals(platform, day, total) WHERE category = 'errors';
