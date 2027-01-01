-- DESIGN.md §7.10.2. One row per original file (by SHA-256); JSON columns hold the
-- versioned schema records of the pipeline stages.
CREATE TABLE documents (
    id INTEGER PRIMARY KEY,
    sha256 TEXT NOT NULL UNIQUE,
    original_name TEXT NOT NULL,
    stored_path TEXT NOT NULL,
    named_path TEXT,
    added_at TEXT NOT NULL,
    class TEXT NOT NULL,
    direction TEXT NOT NULL,
    risk REAL NOT NULL,
    reviewed INTEGER NOT NULL DEFAULT 0,
    template_id TEXT,
    classifier_version TEXT NOT NULL,
    extractor_version TEXT NOT NULL,
    ingested_json TEXT NOT NULL,
    classification_json TEXT NOT NULL,
    extraction_json TEXT NOT NULL,
    constraints_json TEXT NOT NULL,
    fields_json TEXT NOT NULL,
    fingerprint TEXT NOT NULL
);

CREATE TABLE templates (
    id TEXT NOT NULL,
    version INTEGER NOT NULL,
    json TEXT NOT NULL,
    PRIMARY KEY (id, version)
);

CREATE TABLE audit_log (
    id INTEGER PRIMARY KEY,
    at TEXT NOT NULL,
    document_id INTEGER REFERENCES documents (id) ON DELETE SET NULL,
    action TEXT NOT NULL,
    detail_json TEXT NOT NULL
);

CREATE INDEX audit_log_document ON audit_log (document_id);
