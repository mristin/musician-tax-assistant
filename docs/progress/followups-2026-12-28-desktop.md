# Progress report: desktop application (TODO.md S13)

Date: 2026-12-28. State: S13 is done except self-contained packages per platform. No model
and no corpus changed; every number in the README is taken from
[followups-2026-12-28.md](followups-2026-12-28.md).

## What was built

- **`MusicianTax.Desktop`** (Avalonia 12.1.6, CommunityToolkit.Mvvm 8.4.2; executable
  `mtax-desktop`), D34:
  - open or create an archive (a folder), import PDFs and XML e-invoices on a worker
    thread with progress in the status line;
  - review queue: unreviewed documents by calibrated risk; the selected document's pages
    drawn by PDFium with the evidence box of every value, the selected field highlighted;
    editable fields with their confidence or state (ambiguous readings, illegible, not
    found); the reasons for review (failed checks, uncertain heads, VAT statement); the
    class decision for documents flagged out of scope; *Confirm and next*;
  - payments: matched transactions with their statement lines, documents without a
    payment, transfers without a document;
  - tax draft: headed *ENTWURF – Steuerjahr 2026 – nicht zur Abgabe*, reviewed documents
    only unless included, dated by the payments found, with warnings and every exclusion;
    saved as Markdown or JSON;
  - audit log, CSV / XLSX export, ZIP backup.
- **Shared logic moved into the libraries** so the CLI and the desktop application do not
  duplicate it: `ArchiveModels`, `ArchivePayments`, `PaymentFacts` (now also used by
  `TaxEvaluator`), `ArchiveService.FieldConfidence` and `ArchiveService.SetClass`.
- **CLI**: `mtax archive set-class <dir> <id> <class>` and `mtax tax draft --reconcile`.
  Without `--reconcile` the draft is unchanged.
- **Screenshots** rendered from the real window on fixture documents (`dev/screenshots`,
  Avalonia.Headless + Skia): `docs/images/{welcome,review,review-risky,payments,tax-draft,audit-log}.png`
  (Git LFS). **Diagrams** as SVG: `docs/images/{pipeline,architecture,data-flow}.svg`.
- **README.md** rewritten around them; ARCHITECTURE.md, DESIGN.md §7.10.8, CONTRIBUTING.md
  and THIRD_PARTY_NOTICES.md updated.

## Tests

- `tests/MusicianTax.Desktop.Tests` (8 tests, headless, shipped models, no OCR): the main
  window opens and renders; the whole workflow on four fixture PDFs (import, duplicate,
  queue order, page view and highlight, correction, reviewed filter, reconciliation, draft,
  export, backup, draft file); field view models; formats; options.
- New: `PaymentFacts` unit test; `SetClass` in the archive integration test.

## What the screenshots show

The screenshot run imports 16 fixture documents of one fictional musician-year. Four of
them are in layouts corpus-v3 holds out from training (hotel folio, till receipt in the
folio family, compact bank statement) or a scan of a known layout, and the classifier flags
them as out of scope, as the corpus-v3 test results predict. The script then sets their
class as a user would, which is why the class decision was added to the review.

## Open

- Self-contained packages per platform (win-x64, linux-x64, osx-arm64, osx-x64) and an
  application icon.
- The ingestion worker process for untrusted files (DESIGN.md §7.3.7); the desktop
  application ingests in a worker thread.
- Editing line items, statement lines, direction and purpose in the UI; restore from a
  backup in the UI (the CLI has `mtax archive restore`).
- A user profile editor (`profile.json` is written by hand).
