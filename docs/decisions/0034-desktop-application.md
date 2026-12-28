# D34: The desktop application is a thin Avalonia front end on ArchiveService

**Context.** DESIGN.md §3 chose Avalonia with CommunityToolkit.Mvvm for the desktop UI
(Phase 9, TODO.md S13). The CLI already held some application logic of its own: loading
and matching the models, and turning archive rows into tax-draft items. A second front end
would have copied it. The review also had no way to fix a document the classifier flagged
as out of scope, which corpus-v3 test shows for a compact bank statement in most cases.

**Decision.**
- `MusicianTax.Desktop` (Avalonia 12.1.6 and CommunityToolkit.Mvvm 8.4.2, the versions of
  hajde-ano) holds views, view models and dialogs only. Pages: review queue with the page
  view and fields, payments, tax draft, audit log; toolbar: open or create archive, import,
  export, backup.
- Logic both front ends need moved into the libraries: `ArchiveModels` (model loading),
  `ArchivePayments` (reconciliation of an archive, draft items), `PaymentFacts` (also used
  by `TaxEvaluator`, unchanged behaviour), `ArchiveService.FieldConfidence` and
  `ArchiveService.SetClass`. The CLI gained `mtax archive set-class` and
  `mtax tax draft --reconcile`; without the flag the draft is as before.
- The desktop draft uses reconciliation by default (copies of one transaction count once,
  payment dates, invoices unpaid on covered statements left out), as `mtax tax eval` does.
  Only reviewed documents count unless the user includes the others.
- Every archive call runs on a worker thread, one at a time (`ArchiveSession`): the SQLite
  connection, PDFium and OCR are not used concurrently.
- Errors show only messages of our own exceptions, else the exception type; crash handlers
  print no details (as in hajde-ano).
- Screenshots are rendered from the real window with Avalonia.Headless and Skia by
  `dev/screenshots` on fixture documents; PNGs go to Git LFS. Diagrams are hand-written SVG.

**Consequences.** The view models are tested headless with the shipped models and fixture
PDFs (`tests/MusicianTax.Desktop.Tests`). The ingestion worker process for untrusted files
(§7.3.7) and self-contained packages per platform are still open. The UI is English, the
tax draft German.
