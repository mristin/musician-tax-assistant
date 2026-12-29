# Architecture (as built)

This file describes the code as it is. `DESIGN.md` describes intent and decisions;
deviations from it are listed at the end and in `docs/decisions/`.

Phases 1–10 are implemented: synthesis, ingestion (DESIGN.md §7.3), classification
(§7.4), extraction (§7.5), constraints (§7.6), templates (§7.7), reconciliation (§7.8),
uncertainty (§7.9), the application core and CLI (§7.10) and tax drafts (§7.11). The
desktop application (Avalonia) is a first version (D34); self-contained packages per
platform are not built.

## Projects

```text
MusicianTax.Schema        records and JSON: Money, field states, geometry, IDs, checksums,
                          parties, transactions, payments, documents, annotations, manifests
MusicianTax.Synthesis     PRNG, configuration, supplier pool, world generator, ledger
                          validator, document specs, surface realization (formats, labels)
MusicianTax.Rendering     fonts, draw ops, layout engine (Composer), 32 layout families,
                          Skia PDF/raster renderer, token capture, PdfPig verification
MusicianTax.Degradation   scan simulation: sampling per severity, homography, pixel effects,
                          visibility of tokens
MusicianTax.Dataset       generator (planning, parallel rendering, writing), variants, raster
                          ink checks, CII XML, hybrid PDF embedding, quality gates, report,
                          comparer, atomic files
MusicianTax.Ingestion     file sniffing and limits, PdfPig text layers, layout (words, lines,
                          blocks, reading order), CII and UBL e-invoice readers, embedded
                          files, discrepancy check, PDFium renderer, PaddleOCR via ONNX Runtime
MusicianTax.Features      text normalization (markers out, digits masked, profile mentions
                          as placeholders), vocabularies, TF-IDF, dense layout and profile
                          features, labels, .npy reader/writer, `features export`
MusicianTax.Classification  model loading (model.json, .npy, ONNX), linear heads, LightGBM
                          fusion, e-invoice and VAT-statement rules, nearest-neighbour
                          out-of-scope detector, DocumentClassifier
MusicianTax.Extraction    value parsers (amounts, dates, rates, IBAN, VAT ID, tax number),
                          word labels from annotations, word graph and node/edge features,
                          keyword lexicon, rule tagger (M0), ONNX tagger, decoder (entities,
                          field states, table rows), DocumentExtractor, `extract export`
MusicianTax.Constraints   checks over integer minor units, choice among value candidates,
                          derivable values, ConstraintChecker (§7.6)
MusicianTax.Templates     fingerprints, IDF word weights, single-linkage clusters, learning,
                          locating and applying templates (§7.7)
MusicianTax.Reconciliation  Fellegi–Sunter pair models, blocking, grouping of evidence and of
                          statement lines, one-to-one payment assignment (§7.8)
MusicianTax.Uncertainty   isotonic calibration, split conformal sets, review risk (§7.9)
MusicianTax.Archive       application core: SQLite store with migrations and audit log, add
                          pipeline, corrections, class decisions, file names, CSV/XLSX
                          export, backup and verified restore (§7.10), the user profile
                          (ProfileEditing, D44); model loading (ArchiveModels), archive
                          reconciliation and draft input (ArchivePayments)
MusicianTax.Tax           tax mapping and pure draft builder (§7.11)
MusicianTax.Desktop       Avalonia desktop application (MVVM, CommunityToolkit.Mvvm): archive,
                          import, review queue with page view, payments, tax draft, audit
                          log, profile, export, backup and restore; executable `mtax-desktop`
MusicianTax.Evaluation    matching of words to tokens, CER/WER, box recall, field accuracy,
                          strata, reports; classification metrics, bootstrap, AUROC;
                          extraction metrics (field values, states, cells, exact rows);
                          constraint, template, reconciliation, uncertainty and tax evaluators
MusicianTax.Cli           `mtax synth generate|validate|report|fixtures|compare`,
                          `mtax ingest file|pages|eval|batch`, `mtax features export`,
                          `mtax classify file|eval|check`, `mtax extract export|file|eval|check`,
                          `mtax check file|eval`, `mtax template fingerprint|eval`,
                          `mtax reconcile train|eval`, `mtax calibrate fit|eval`,
                          `mtax archive init|add|list|show|correct|lines|set-class|export|backup|restore|profile|audit`,
                          `mtax tax draft|eval`, `mtax schema export`
```

Dependencies point downwards: Schema ← Synthesis ← Rendering ← Degradation ←
Dataset ← Cli, Schema ← Ingestion ← Evaluation ← Cli, and Schema ← Features ←
Classification ← Extraction ← (Constraints, Templates) ← Archive ← (Cli, Desktop), with
Reconciliation, Uncertainty and Tax depending on Schema (and Features) only and used by
Archive; Dataset uses Ingestion's PDFium
renderer for the renderability gate. Schema and Synthesis are fully managed.

## Pipeline

1. **Plan** (`DatasetGenerator.Plan`): build the supplier pool and choose the held-out
   suppliers and families from the seed. For each split in a fixed order, generate
   worlds (`WorldGenerator.Generate(index, split)`) until the split's document target is
   reached. A world is one musician-year: parties, transactions, payments, document
   specs and variant specs. World indices are global, so every world has its own PRNG
   stream (`Rng.For(seed, "world/<index>")`).
2. **Render** (parallel over worlds, one font registry per thread): every clean spec is
   composed by its layout family into draw ops, the synthetic marker is added, tokens
   are measured from font metrics, and Skia writes the PDF. PdfPig re-reads it and every
   token must match the extracted letters (`PdfVerifier`). Invoices may become XML-only
   (CII) or hybrid (CII embedded in the PDF).
3. **Variants**: degraded, clean raster and mixed versions of clean documents. Pages are
   rasterized, raster ink is checked against the tokens, the degradation is applied,
   token boxes are transformed by the homography into quads and their visibility is
   computed from the parameters.
4. **Write**: `documents.jsonl`, `annotations/`, `pdf/`, `xml/`, the ledger tables,
   `splits.jsonl`, `worlds.json`, `dataset.json`, `reports/generation.json` and
   `reports/run.json` (timing, commit; the only non-deterministic file).
5. **Validate** (`DatasetValidator`): the hard gates of DESIGN.md §6.14 →
   `reports/quality.{json,md}`.
6. **Report** (`DatasetReport`): distributions, field states, visibility, hard cases,
   contact sheets per class and overlay pages.

## Ingestion (`Ingestor.Ingest`)

1. Sniff (PDF or XML), check the size limit, hash the bytes.
2. XML: CII or UBL → `EInvoice`. PDF: open with PdfPig (lenient); an embedded `*.xml`
   that is CII or UBL becomes the `EInvoice` (`embedded_xml`).
3. Per page: glyphs of the text layer; a page with fewer than 8 letters and an image is a
   scan → PDFium renders it at 200 dpi → `PaddleOcrEngine` (DB detection, CTC
   recognition, word quads from CTC time steps) → words as layout elements.
4. `TextLayout` (adapted from hajde-ano's `PdfText`) builds words, lines, blocks and the
   reading order for both sources.
5. Hybrids: XML values not shown in the PDF text become `discrepancies`.

`mtax ingest eval` runs this over a dataset and scores it (`PageMatcher`: overlap groups
for CER/WER, one-to-one IoU ≥ 0.5 for box recall; `FieldComparer` for e-invoices).
Evaluations switch off the page time limit, which would make scores depend on machine
load.

## Classification (`DocumentClassifier.Classify`)

1. `TextNormalizer`: words in reading order (for XML-only e-invoices, words from the
   parsed fields); generator-only words out (D21); the user's name, IBAN and tax IDs
   become `⟨self⟩`, `⟨self_iban⟩`, `⟨self_taxid⟩`; NFKC, lower case, digits → `0`.
2. `Featurizer`: TF-IDF of word uni/bigrams and char 3–5-grams over the shipped
   `vocabulary.json` (built on `train`), and 36 dense layout and profile features.
3. Linear SVM heads (class, subtype, purpose: `W·x + b` from `.npy` weights); where
   `model.json` has fusion heads, LightGBM (ONNX Runtime) over all SVM scores and the dense
   features replaces them.
4. An e-invoice decides class and subtype (type code; seller vs. profile). The subtype
   is chosen among the subtypes of the class; direction comes from the subtype (D19).
5. `VatRules`: the printed VAT statement with the matching words as evidence.
6. Out of scope: mean cosine similarity to the 5 nearest training documents, below the
   threshold fixed on `calibration`.
7. Review reasons (out of scope, low margins, no profile, VAT statement, e-invoice
   discrepancies) and explanations (the n-grams that added most to each linear score).

Training (`dev/training/train_classifier.py`) reads what `mtax features export` wrote,
fits the heads, writes `models/doc-classifier/`, and accepts the model only if
`mtax classify check` reproduces every score in C#.

## Extraction (`DocumentExtractor.Extract`)

1. An e-invoice's XML fields are the result (hybrids: evidence from the PDF is not yet
   attached).
2. `GraphBuilder`: the words (marker out, "(fiktiv)" kept) become nodes; visual rows are
   rebuilt from the boxes after removing the page's skew; edges join row neighbours,
   vertical neighbours with horizontal overlap and the 6 nearest words. 171 node features
   (geometry, value types, keyword groups of the word and of the labels to its left and
   above, neighbours' types, predicted class) and 9 edge features.
3. The tagger gives each word a probability per tag (30 fields + `O`): LightGBM (M1) or
   the graph network (M2, which also scores whether two words are one value and one row),
   both through ONNX Runtime; `RuleTagger` (M0) is the baseline.
4. `Decoder`: adjacent words with the same tag form entities (M2: its edge head); each
   header field takes the best entity that parses as its type → present / ambiguous
   (a rival value within 0.8 of the score) / illegible (nothing parses) / absent, and
   `not_applicable` for fields never seen on the class in `train`. Table rows start at
   each anchor cell (line total, amount, VAT amount); other cells join the row of the
   nearest anchor on the same deskewed line, else the one above.
5. The VAT statement comes from Phase 3's `VatRules`, with its words as evidence.

Training (`dev/training/train_extractor.py`) reads what `mtax extract export` wrote and
accepts a model only if `mtax extract check` reproduces its outputs in C#.

## Application (`ArchiveService`)

`Add`: SHA-256 (duplicates are audited, not added) → original copied to `originals/` →
ingest → classify → fingerprint and best stored template at ≥ 0.55 → extract (with the
template's `resolve` policy) → `ConstraintChecker` → risk (`ReviewPriority`, calibrated
when `models/calibration` matches the model versions) → named copy → one row and one
audit entry in a transaction. `Correct`: parse and locate each typed value
(`Corrections`), mark reviewed, `TemplateLearner.Learn` (new template version), rename the
named copy, audit before/after. With line items (D43), `LineItemCorrections.Apply` turns
the new table (`LineItemInput`s: continue a stored line or add one; the rest are deleted)
into corrected lines, errors and the warnings of `LineItemCorrections.Check`; the line
purposes go to `documents.line_purposes_json`, a business share (D48, `BusinessShares.Parse`)
to `documents.business_share`. `ArchiveStore` owns SQLite: migrations from embedded
`Migrations/NNNN_*.sql` (version in `PRAGMA user_version`), online backup into a zip,
verified restore (`ArchiveStore.Backup.cs`: `VerifyBackup` reads the zip without
unpacking it, `Restore` stages next to the target and swaps by renaming, D42). The tax draft (`TaxDraftBuilder`) is pure; `mtax tax draft` feeds it
from the archive. Corrected line items reach it as `DraftItem.Lines`; `LineSplit` (in Tax,
also used by the line checks) decides net or gross lines and shares a document's amounts
over its lines' purposes and rates; `DraftItem.BusinessShare` scales an expense to its
business part (`TaxDraftBuilder.BusinessPart`) before that split. In Classification,
`MixedUseGoods` sets the purpose `mixed` for purchases that name goods used privately too.

`SetClass` is the user's class decision (mostly for a document flagged out of scope): the
fields are extracted again for the class, with the classifier's subtype and direction if
it is the classifier's own best class, else the direction every subtype of the class has
(unknown for invoices). The document stays unreviewed; the change is audited.
`SaveProfile` (D44) checks the profile with `ProfileEditing.Check` (errors block, warnings
do not; entries normalized), writes `profile.json` by renaming a temporary file, audits
`profile_saved` and keeps the new profile for every later call; then it classifies every
unreviewed, in-scope document again and stores the new classification, direction, risk
and named copy where the class stays and subtype, direction or review reasons change
(`profile_applied`).
`ArchiveModels` loads classifier, extractor, calibration (dropped when fitted for other
versions), reconciler and OCR for the CLI and the desktop application alike.
`ArchivePayments.Reconcile` runs the reconciler over every evidence document and statement
line of an archive; `PaymentFacts` (in Reconciliation, shared with `TaxEvaluator`) turns the
result into a group, payment date and EUR amount per document, and
`ArchivePayments.DraftItems` feeds the draft builder (`mtax tax draft --reconcile`, and the
desktop application by default).

## Desktop application (`MusicianTax.Desktop`)

- `MainWindowViewModel` owns the open `ArchiveSession` (store + `ArchiveService`, every
  call on a worker thread, one at a time) and implements `IWorkspace` for the pages:
  `ReviewViewModel`, `PaymentsViewModel`, `TaxDraftViewModel`, `AuditViewModel`,
  `ProfileViewModel` (loaded from `ArchiveService.Profile` when an archive is opened;
  checked by `ProfileEditing.Check` on every edit; *Save* calls `SaveProfile`, then every
  page is read again). Views are AXAML with compiled bindings; file dialogs sit behind
  `IDialogService`.
- Models load once, in the background, through `ModelSource`; `DesktopOptions` finds
  `models/` and the tax mapping above the application folder or the working directory.
- The review queue orders unreviewed documents by risk. The selected document's pages are
  drawn by PDFium (`PageRenderer`) into `PageView`, which marks the evidence box of every
  extracted value and highlights the selected field. Fields are edited as text; *Confirm*
  calls `ArchiveService.Correct` with the changed fields (empty = absent) and, if a line
  was edited, added or deleted, the line table (`LineItemViewModel` per card, checked by
  `LineItemCorrections.Apply` on every edit; *Confirm* is disabled while a line has an
  error).
- Errors show in the status line: messages of our own exceptions, otherwise only the type
  name; crash handlers print no details.
- Interface languages (D35): one JSON catalogue per language in
  `Localization/Languages/<code>.json` (embedded, found by `UiLanguages`), read into the
  typed `Texts`; plural forms by `PluralRules`. `Localizer.Current` holds the language;
  AXAML binds texts with `{l:Tr Key}` (`TrExtension`), view models use `T.Key` and
  rebuild their texts when the language changes (`Relocalize`), keeping the user's edits.
  `Display` formats dates and amounts with the language's patterns (no ICU). The tax draft
  stays German. The choice is saved by `SettingsStore` in
  `<LocalApplicationData>/MusicianTaxAssistant/settings.json`; without one,
  `MainWindowViewModel` shows the first-start chooser, preselected by `SystemLanguage`.
- `tests/MusicianTax.Desktop.Tests` drive the view models in the real window with
  Avalonia.Headless on fixture PDFs and the shipped models (no OCR);
  `dev/screenshots` renders the README screenshots the same way.

## Determinism

- Own PCG64 with hierarchical streams seeded from SHA-256 of seed and path; DetMath for
  sin/cos/exp/log, so no result depends on the platform's math library.
- Geometry comes only from font metrics of bundled fonts (linear metrics, no hinting).
- Output order is sorted by ID; parallel rendering cannot change any file.
- PDFs carry fixed timestamps; the hybrid embedding is an incremental update that adds
  no IDs or dates.
- JSON: snake_case, LF, no timing (except `reports/run.json`).
- Visibility is computed analytically from the degradation parameters, so labels are the
  same even where Skia's pixels differ between platforms. Binaries are therefore compared
  only on Linux; JSON on every platform (ignoring the binaries' SHA-256).

## Deviations from DESIGN.md

- **System.Text.Json uses reflection**, not source generation: simpler while the schema
  changes; switch when trimming or AOT is needed.
- **No Bogus**: names, streets and companies come from our own pools in `Pools.cs`, so the
  output does not depend on a package's data.
- **Fonts are subsets** (`dev/subset_fonts.py`); Liberation subsets are renamed (OFL
  reserved names). IBM Plex, Source and Courier Prime are not bundled.
- **Token/PDF agreement** accepts IoU ≥ 0.9 *or* every edge within 0.6 pt, because PDF
  widths are stored in integer 1/1000 em and single-character tokens drift by ~0.2 pt.
- **PDFsharp was dropped** (AGPL-3.0-only from 6.x, license key required); the hybrid
  PDF is written by `HybridPdf` (incremental update).
- **PDFium** renders every page in the renderability gate (36 dpi, ink check) and scans for
  OCR; the report's contact sheets still redraw native pages from annotations.
- **XML conformance is unverified**: the CII follows EN 16931 / XRechnung 3.0 structure,
  but has not been validated against the official XSD and Schematron.
- **Reading order** uses hajde-ano's XY-cut, which prefers column cuts: table columns
  are read column by column, not row by row. The geometry of every word is kept, so later
  phases do not depend on the order.
- **OCR speed**: about 15–20 s per A4 page on one core (detection at full page size is
  about half). Sessions use one thread for determinism; parallelism is across pages.
- **No worker process** yet for untrusted files (postponed to Phase 9, DESIGN.md §7.3.7);
  the desktop application ingests in a worker thread of its own process.
- **Direction** is a table from the subtype, not a learned head (D19); **payment status**
  is not a head (D20).
- **No FastText or thumbnail CNN** in Phase 3 (DESIGN.md §7.4.4: deferred until the
  validation errors show a need).
- Coverage of every family and of every class per split is required only for datasets
  with ≥ 200 documents (not for the ~30-document fixture).
