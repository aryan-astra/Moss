-- Receipt days are UTC. There is no common ID across these tables or with contacts.
CREATE TABLE insight_receipts (
    batch_hash TEXT PRIMARY KEY NOT NULL CHECK (length(batch_hash) = 64),
    day TEXT NOT NULL
) WITHOUT ROWID;
CREATE INDEX insight_receipts_day ON insight_receipts(day);

-- Only the opt-in usage heartbeat enters this table. The digest changes monthly.
CREATE TABLE insight_activity (
    day TEXT NOT NULL,
    version TEXT NOT NULL,
    installation_hash TEXT NOT NULL CHECK (length(installation_hash) = 64),
    PRIMARY KEY (day, version, installation_hash)
) WITHOUT ROWID;

-- Sparse daily totals. Never retain the batch payload, client IDs or event times.
CREATE TABLE insight_totals (
    day TEXT NOT NULL,
    version TEXT NOT NULL,
    category TEXT NOT NULL CHECK (category IN ('usage', 'errors', 'performance')),
    metric TEXT NOT NULL,
    feature TEXT NOT NULL,
    code TEXT NOT NULL,
    fingerprint TEXT NOT NULL,
    total INTEGER NOT NULL CHECK (total > 0),
    PRIMARY KEY (day, version, category, metric, feature, code, fingerprint),
    CHECK (
        (category = 'errors' AND feature <> '' AND code <> '' AND length(fingerprint) = 16)
        OR (category <> 'errors' AND feature = '' AND code = '' AND fingerprint = '')
    )
) WITHOUT ROWID;
