# Progress report: Phase 9 (application)

Date: 2026-12-27. State: the application core (`MusicianTax.Archive`) and its CLI
(`mtax archive …`) are implemented as DESIGN.md §7.10 describes and tested on Linux.
Nothing is committed.

## Done

- SQLite store (Microsoft.Data.Sqlite 11.0.1): numbered, embedded migrations; foreign
  keys; WAL; audit log of every addition, correction, export, backup, restore and
  migration. Every value records the model versions that produced it.
- The add pipeline: SHA-256 dedup, original kept unchanged, ingest, classify, template
  match, extract, check, risk, named copy.
- Corrections parse the typed value, find its evidence on the page, mark the document
  reviewed and teach or version its template.
- Names valid on Windows, macOS and Linux, collision-safe; derived copies only.
- CSV and XLSX export with formula-injection escaping (D26, no new dependency).
- Backup (online SQLite backup plus files, one zip) and verified restore (integrity
  check, SHA-256 of every original, no paths outside the target).
- Tests: unit tests (names, export, store, backup tampering) and an integration test (add
  three fixture invoices, duplicate, confirm, template, export, backup, restore).

## Found on the way

- `string.Normalize` does nothing under `InvariantGlobalization` (set in
  Directory.Build.props). File names use a composition table for Latin letters. The same
  no-op affects text folding in features and OCR (open question).

## Not done / open

- The Avalonia desktop UI, and self-contained packages for every RID.
- Payment matches are computed on demand (`mtax reconcile`) but not stored in the archive.
- No real user has tried the workflow.
