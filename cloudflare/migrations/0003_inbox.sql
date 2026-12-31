-- Only the private service binding changes triage fields. A duplicate keeps
-- its own lifetime and becomes independent if its original is removed.
ALTER TABLE contacts ADD COLUMN status TEXT NOT NULL DEFAULT 'new'
    CHECK (status IN ('new', 'investigating', 'resolved'));
ALTER TABLE contacts ADD COLUMN issue_number INTEGER
    CHECK (issue_number BETWEEN 1 AND 9007199254740991);
ALTER TABLE contacts ADD COLUMN duplicate_of TEXT REFERENCES contacts(id) ON DELETE SET NULL
    CHECK (duplicate_of <> id);

CREATE INDEX inbox_order ON contacts(created_at DESC, id DESC);
CREATE INDEX inbox_status ON contacts(status, created_at DESC, id DESC);
CREATE INDEX inbox_duplicates ON contacts(duplicate_of, expires_at);
