# DESIGN — Offline document intelligence for German freelance musicians

Status: **draft for review** · Date: 2026-12-26 · Scope: whole system, detailed for Phase 1

This document turns the project brief (`CLAUDE.md`) into a concrete design. It
also records two major deviations from that brief:

1. **The product is C# on .NET 10 (LTS)**, not Python. The application, the
   synthetic data generator, feature extraction, inference and evaluation of
   shipped models are all C#. Every Python-specific tool in the brief
   (Pydantic, pytest, Ruff, mypy, ReportLab, Faker, OpenCV, PySide6, …) is
   mapped to a .NET equivalent in §3.
2. **Windows, Linux and macOS are supported from the start**, all three
   equally, and every native dependency must be available for all three.

Python is allowed **only in `dev/`**, for model training and development
scripts. Every trained model is exported to ONNX (or plain data such as JSON
weights) and run from C#. Nothing in Python ships. The repository structure
and tooling follow the sibling project `../hajde-ano` (§4.4). The goals and the
non-negotiable constraints do not change.

The application assists with bookkeeping. It does not give tax advice and it
does not file anything.

---

## 1. Goals and non-goals

**Goals**

- Import PDFs, scans and e-invoices (XRechnung/ZUGFeRD) entirely offline.
- Extract structured, auditable data. Every value points back to its evidence
  (page, bounding box, tokens) and can be corrected by the user.
- Classify documents and economic transactions, reconcile documents with bank
  entries, propose deterministic filenames, and prepare draft annual
  bookkeeping and tax summaries (EÜR, VAT).
- Run on CPU on an ordinary 16 GB laptop, on Windows (x64, arm64 if natives
  allow), Linux (x64) and macOS (arm64 and x64). The user installs neither
  .NET nor Python nor any OCR engine.

**Non-goals (for now)**

- Autonomous tax decisions, ELSTER submission, any online filing.
- LLMs or generative models of any kind, at runtime or as data generators.
- Production accuracy claims based on synthetic data.

## 2. Non-negotiable constraints, restated as design rules

| Constraint | Design rule |
|---|---|
| No LLM/GenAI, no network at runtime | A static guard (`dev/continuous_integration/check_offline.py`, as in hajde-ano) fails if `src/` uses network, socket, telemetry, logging or process APIs. Build telemetry is also off (`DOTNET_CLI_TELEMETRY_OPTOUT`, and Avalonia's `AvaloniaStats` target is overridden in `Directory.Build.targets`). Models ship with the application (in Git LFS, §4.2). Anything that is not bundled is fetched only by an explicit developer setup script that checks pinned SHA-256 hashes. |
| Synthetic data first | Phase 1 builds the generator. Real documents never leave the machine; nothing in the repository or the tooling uploads data. |
| CPU, 16 GB | Inference budget: ≤ 2 GB resident memory, ONNX Runtime CPU. Training (in `dev/`) may use a GPU if one exists. |
| Preserve originals | Originals live in a content-addressed store (`sha256/ab/cdef….pdf`), written once with temp file + fsync + atomic rename, then marked read-only. Derived files are copies or links. Nothing deletes originals automatically. |
| Money and dates | `Money` = `long` minor units + ISO 4217 `Currency` (with exponent). Intermediate arithmetic uses `decimal`. Dates are `DateOnly`. Unknown values are explicit field states, never `0`. Schemas carry a version. |
| Untrusted input | XML: `DtdProcessing.Prohibit`, `XmlResolver = null`, size limits. PDF: limits on file size, page count, object count and render pixels; parsers and OCR run in a separate worker process with a timeout; embedded JavaScript, attachments and actions are never executed. |
| Separation of concerns | Extraction, accounting rules and tax-year rules are separate assemblies. Tax-year data (rates, form fields) is versioned data, not code. Legally consequential results always require review. |

## 3. Technology choices (.NET)

All versions are pinned with Central Package Management
(`Directory.Packages.props`) and NuGet lock files (`packages.lock.json`,
restore in locked mode in CI). Where hajde-ano already pins a package, we
start from the same version. Licenses are re-checked whenever a version is
pinned and recorded in `THIRD_PARTY_NOTICES.md`.

**Rule for native code:** a package is acceptable only if it provides native
binaries for `win-x64`, `linux-x64`, `osx-arm64` and `osx-x64` (and ideally
`win-arm64`), or is fully managed. CI proves this on all three systems (§4.1).

| Need (brief) | Python in brief | .NET choice | License | Notes |
|---|---|---|---|---|
| Language/runtime | Python 3.12 | .NET 10 LTS, C# 14 | MIT | `global.json` as in hajde-ano (`10.0.100`, `latestFeature`). |
| Typed schema | Pydantic | C# `record`s + `System.Text.Json` source generation; JSON Schema export with `JsonSchemaExporter` | MIT | Schemas exported to `schemas/` and snapshot-tested. |
| Type checking / lint / format | mypy, Ruff | Nullable reference types, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`, build with `-warnaserror`; **CSharpier** (local dotnet tool) for formatting | MIT | Same setup as hajde-ano. Python in `dev/` uses black, ruff and mypy `--strict`. |
| Tests | pytest | xUnit (as hajde-ano) + FsCheck for property tests | Apache-2.0 / BSD | Snapshot tests are hand-written file comparisons. |
| CLI | — | System.CommandLine 2.x (or a small hand-written parser as in hajde-ano) | MIT | |
| Fake data | Faker de_DE | **Bogus** (`de` locale), seeded from our own RNG streams | MIT | Name/street lists only; all randomness comes from our PRNG (§5.3). |
| PDF generation | ReportLab | **SkiaSharp** (`SKDocument.CreatePdf`) | MIT (Skia BSD-3) | The same drawing code renders to a PDF canvas and to a raster canvas, so token boxes are exact for both. Natives for all three systems (`SkiaSharp.NativeAssets.Linux` added for Linux). |
| PDF post-processing (attachments, ZUGFeRD) | — | PDFsharp 6 | MIT | Fully managed. Only to embed XML into PDF (PDF/A-3 conformance is not claimed, §6.9). |
| PDF text extraction | PyMuPDF/pdfplumber | **PdfPig** | Apache-2.0 | Fully managed. hajde-ano's geometric text reconstruction (`PdfText`) is a starting point for Phase 2. MuPDF (AGPL) is avoided. |
| PDF rasterization | PyMuPDF | **PDFium**: `bblanchon.PDFium.{Win32,Linux,macOS}` with source-generated P/Invoke, as in hajde-ano | BSD-3 / Apache-2.0 | Builds without V8/JavaScript. |
| Image degradation | OpenCV/Pillow | SkiaSharp (warps, blur, JPEG) + our own pixel kernels | MIT | No OpenCV, so there is one native dependency less. ImageSharp is excluded (Six Labors split license). |
| OCR (Phase 2) | Tesseract | **Shipped OCR must run on all three systems without installation.** Candidates: PaddleOCR (PP-OCR) detection + recognition models run through ONNX Runtime; Tesseract only as a development benchmark where installed | Apache-2.0 | Decided by benchmark in Phase 2 (§7). Tesseract cannot be assumed on Windows/macOS and needs `Process.Start`, which the offline guard forbids in `src/`. |
| Inference | — | **ONNX Runtime** (`Microsoft.ML.OnnxRuntime`, CPU) | MIT | The single runtime for all neural and tree models, as in hajde-ano. |
| Training (Phases 3–4, 6, 8) | scikit-learn, LightGBM, PyTorch, PyG | **Python in `dev/`**: scikit-learn, LightGBM, PyTorch (+ PyTorch Geometric if the export works), exported with `torch.onnx`, `skl2onnx`, `onnxmltools` | BSD / MIT | Feature extraction stays in C# (§7.1), so training and runtime see identical inputs. Shipped numbers are measured in C# with ONNX Runtime. |
| Embeddings | FastText | Own reader for FastText `.bin` (subword hashing) in C# | code MIT; `cc.de.300` vectors CC BY-SA 3.0 | Vector license must be reviewed before redistribution; a vocabulary-pruned copy may be needed for size. |
| Constraint solving (Phase 5) | OR-Tools | Google.OrTools (CP-SAT, MinCostFlow) | Apache-2.0 | Natives for all three systems; to be verified on `osx-x64` before adopting. A small custom solver is the fallback. |
| Clustering / retrieval (Phase 6) | HDBSCAN, FAISS | Own HDBSCAN (or a vetted port), own MinHash and perceptual hashes, brute-force kNN | — | Corpus sizes per user are small; brute force is enough at first. |
| Storage (Phase 9) | SQLite | Microsoft.Data.Sqlite with hand-written, numbered SQL migrations | MIT | Foreign keys on, WAL, explicit transactions. |
| Desktop UI (Phase 9) | PySide6 | **Avalonia** + CommunityToolkit.Mvvm (versions as in hajde-ano) | MIT | Runs on Windows, Linux and macOS. Avalonia build telemetry is disabled. |
| XLSX export (Phase 9) | — | DocumentFormat.OpenXml or ClosedXML | MIT | Cells beginning with `= + - @ \t \r` are escaped against formula injection. |

Explicitly excluded: QuestPDF (community license, not OSI), iText (AGPL),
MuPDF (AGPL), ImageSharp (split license), any cloud SDK, and any package
without macOS natives.

**Portability.** Core libraries target `net10.0` and contain no OS-specific
code. Paths are handled with `Path` APIs only; tests run with
case-sensitive (Linux) and case-insensitive (Windows, macOS default)
filesystems. Text files use LF (`.editorconfig`, `.gitattributes`). Atomic
writes follow hajde-ano's `AtomicFile`, including its handling of Windows'
replace semantics.

## 4. Repository layout and tooling

```text
MusicianTax.slnx
global.json  Directory.Build.props  Directory.Build.targets  Directory.Packages.props
.editorconfig  .gitattributes  .gitignore  .config/dotnet-tools.json (CSharpier)
.github/workflows/ci.yml            # matrix: ubuntu, windows, macos (§4.1)
src/
  MusicianTax.Schema/        # records, enums, field states, Money, IDs, JSON (fully managed)
  MusicianTax.Synthesis/     # world, parties, transactions, payments, document specs, text realization
  MusicianTax.Rendering/     # layout engine, layout families, Skia PDF/raster rendering, token capture
  MusicianTax.Degradation/   # scan simulation, homographies, visibility
  MusicianTax.Dataset/       # storage, manifests, splits, quality gates, reports, contact sheets
  MusicianTax.Cli/           # `mtax` command
  (later) Ingestion/ Features/ Classification/ Extraction/ Constraints/
          Templates/ Reconciliation/ Uncertainty/ Storage/ Tax/ Export/ App/
tests/
  MusicianTax.UnitTests/
  MusicianTax.IntegrationTests/
  fixtures/synthetic/        # small checked-in dataset (§6.11); binaries in LFS
assets/fonts/                # bundled OFL/Bitstream-licensed fonts + license files (LFS)
configs/synthesis/           # fixture.json, smoke.json, corpus-v1/v2/v3.json
schemas/                     # exported JSON Schemas (checked in, snapshot-tested)
dev/
  build.py  dotnet_env.py    # build/test/run with telemetry off (as hajde-ano)
  continuous_integration/    # precommit.py, check_offline.py, check_lfs.py, ruff.toml
  training/                  # Python training scripts → ONNX (from Phase 3)
  requirements.txt           # small dev tools; heavy training deps documented separately
models/                      # shipped ONNX models (LFS), each with a model card + SHA-256
docs/decisions/              # decision log (ADR-style, one file per decision)
README.md CONTRIBUTING.md ARCHITECTURE.md DATASET.md EVALUATION.md DESIGN.md THIRD_PARTY_NOTICES.md
artifacts/                   # git-ignored: datasets, training runs, reports
```

Projects are created only when a phase needs them, so there are no empty
placeholders. `ARCHITECTURE.md` describes the code as built; this file
describes intent and decisions.

### 4.1 Platforms and CI

- CI matrix from the first commit with code: `ubuntu-latest`,
  `windows-latest`, `macos-15-intel`, plus `macos-latest` (arm64) when
  capacity allows. hajde-ano notes that the arm64 runners are often out of
  capacity.
- Every CI job builds, runs all tests, generates the fixture dataset, runs
  `mtax synth validate` on it, and compares annotation hashes with the
  checked-in fixture. This proves that generation produces the same JSON
  outputs on all three systems (§5.3).
- A separate pre-commit job (Linux) runs CSharpier, the analyzers, the
  offline guard, the LFS check, and black/ruff/mypy for `dev/`.
- Later: a release workflow builds self-contained packages per RID
  (`win-x64`, `win-arm64`, `linux-x64`, `osx-arm64`, `osx-x64`) with a
  post-publish self-test, then macOS signing and notarization, following
  hajde-ano's `dev/publish.py` and `release.yml`.

### 4.2 Git LFS

LFS stores every binary in the repository: fonts, fixture PDFs and PNGs,
ONNX models, icons and screenshots. Text stays in Git: JSON, JSONL, XML, CSV
and Markdown, including fixture annotations, so diffs remain readable.

- `.gitattributes` from the first commit:
  `*.pdf *.png *.jpg *.ttf *.otf *.onnx *.zip *.dmg *.ico *.icns` →
  `filter=lfs diff=lfs merge=lfs -text`; plus `* text=auto eol=lf`.
- **`dev/continuous_integration/check_lfs.py`** (pre-commit and CI) fails if:
  - a file matching an LFS pattern is committed as a normal Git blob;
  - a checked-out LFS file is still a pointer (starts with
    `version https://git-lfs.github.com/spec/v1`), which means
    `git lfs pull` was forgotten;
  - a file larger than 1 MB is committed outside LFS.
- **Tests fail clearly on pointers.** Test helpers that load fixtures or
  fonts check for the LFS pointer header and fail with
  "run `git lfs install && git lfs pull`" instead of a confusing parse error.
- **CI caches `.git/lfs`**, keyed on the hash of `git lfs ls-files --long`,
  exactly as in hajde-ano, because the free LFS bandwidth is 1 GB per month.
- **Budget:** keep LFS content small. Fonts are about 5 MB, the fixture set
  is a few MB, and shipped models are expected to be tens of MB. Large
  generated datasets and training runs never go into LFS; they stay in
  `artifacts/`.
- `CONTRIBUTING.md` documents `git lfs install && git lfs pull` after
  cloning.

### 4.3 Developer tooling

As in hajde-ano:

- `python3 dev/build.py build|test|run|cli -- …` wraps `dotnet` with
  telemetry turned off.
- `python3 dev/continuous_integration/precommit.py [--overwrite]` runs these
  steps: `reformat-csharp` (CSharpier), `lint-csharp` (build with
  `-warnaserror`), `reformat-python` (black), `lint-python` (ruff), `mypy`,
  `check-offline`, `check-lfs`, `test`.
- The application and the generator never need Python. `dotnet build` and
  `dotnet test` work on their own; the Python scripts only add convenience
  and checks.

### 4.4 What we take from hajde-ano

- Repository conventions: `Directory.Build.props/.targets`, central package
  versions, `.editorconfig` analyzer severities, CSharpier, the `dev/`
  scripts, the CI layout with LFS caching, and the release/publish scripts.
- Code to adapt (same author, MIT): PDFium P/Invoke page rendering
  (`PdfPageRenderer`), the PdfPig-based text reconstruction (`PdfText`), PDF
  matrix helpers (`PdfMatrix`), and `AtomicFile`.
- Practices: the offline guard, no logging of private content, models trained
  in Python, exported to ONNX and **evaluated with ONNX Runtime**, so that
  measured quality and speed are those of the shipped file. Grouped
  validation sets are recorded next to the model.
- Code is copied and adapted, not shared as a package, until a common
  library is clearly worth it.

## 5. Cross-cutting design

### 5.1 Field states

Every extractable field on a document has an explicit state:

```csharp
public abstract record FieldValue<T>
{
    public sealed record Present(T Value, string VisibleText, IReadOnlyList<EvidenceRef> Evidence) : FieldValue<T>;
    public sealed record Absent : FieldValue<T>;                 // not printed on this document
    public sealed record Illegible(IReadOnlyList<EvidenceRef> Evidence, Visibility Reason) : FieldValue<T>; // printed, not recoverable
    public sealed record Ambiguous(IReadOnlyList<Candidate<T>> Candidates) : FieldValue<T>;              // conflicting or unclear printed values
    public sealed record NotApplicable : FieldValue<T>;          // the field makes no sense for this document type
}
```

Serialized as `{"state": "present", "value": …, "visible_text": …, "evidence": […]}`.
**Transaction truth** (what happened economically) and **document truth** (what
a document shows) are kept apart. A receipt without an invoice number has
`invoice_number = absent` in its annotation even though the transaction may
have a number.

### 5.2 Money and arithmetic

- `Currency` record: ISO code + minor-unit exponent (EUR 2, JPY 0, …).
- `Money(long Minor, Currency Currency)`. Adding two different currencies
  throws an exception.
- Quantities and unit prices are `decimal` with an explicit scale, because unit
  prices can have more than two decimals.
- Rounding is a value, not a habit: `RoundingPolicy { Mode (HalfUp | HalfEven),
  Level (PerLine | PerVatGroup | PerDocument) }`. It is stored with the
  document so validators can recompute every total.
- Both pricing modes exist: **net pricing** (invoice: net + VAT = gross) and
  **gross pricing** (receipt: prices include VAT, "enthaltene MwSt.").

### 5.3 Determinism and stable IDs

- Our own PRNG (PCG64 / SplitMix64 seeding). `System.Random` with a seed is
  not guaranteed to keep the same algorithm across .NET versions, and Bogus
  internals can change between versions.
- **Hierarchical streams**: `Rng.For(seed, "world/17/txn/42/render")` derives
  a stream by hashing the path. Generation therefore does not depend on order
  and can run in parallel; output manifests are sorted.
- IDs are derived from the same paths: `doc_` + 20 Crockford-base32
  characters of SHA-256(dataset seed, generator major version, path). They do
  not change when unrelated config changes.
- PDF metadata uses fixed timestamps. **Guarantee:** JSON outputs
  (annotations, manifests, transactions, splits) are byte-identical on
  Windows, Linux and macOS, and CI checks this (§4.1). To make that possible,
  annotation geometry comes only from font metrics (bundled fonts, our own
  arithmetic, rounded to a fixed precision), never from rasterized pixels.
  PDF and PNG bytes are identical on the same platform and CPU type with the
  same pinned Skia build. Across platforms, small anti-aliasing differences in
  rasters are allowed; across CPUs, only in simulated scans, because Skia warps
  and blurs with the CPU's vector instructions. Raster-derived values, such as visibility after degradation,
  are computed with tolerance bands and tested for equality of the resulting
  class, not of the pixels.

### 5.4 Coordinate system

- Origin top-left. x grows to the right and y grows downwards. Values are
  normalized to `[0, 1]` relative to the displayed page (after `/Rotate`).
- Each page stores `width_pt`, `height_pt`, and for rasters `width_px`,
  `height_px`, `dpi`.
- `BBox(x0, y0, x1, y1)` is normalized and axis-aligned. Rotated or warped
  variants also store a `Quad` (4 points), plus `transform_from_parent`, a
  3×3 homography in normalized coordinates that maps the clean page to the
  variant page.
- Conversion to PDF user space (bottom-left origin, points) happens in one
  documented function, which is tested.

### 5.5 Schema versioning

Every top-level record has `schema_version` (SemVer). A minor version adds
optional fields; a major version breaks compatibility and needs a migration
function. Exported JSON Schemas are checked in and a snapshot test fails on an
unintended change.

## 6. Phase 1 — Synthetic data synthesis (detailed)

### 6.1 Pipeline

```text
config + seed
  └─► World (per musician-year): parties, accounts, house styles
        └─► Economic events: transactions, line items, VAT groups
              └─► Payment events: delays, partial, combined, refunds, cancellations
                    └─► Document plan: which documents exist (or are missing) per transaction
                          └─► DocumentSpec: canonical field values + document truth
                                └─► Surface realization: labels, language, number/date formats → visible strings
                                      └─► Layout family → LayoutPlan → pagination → draw ops (tagged)
                                            ├─► Native PDF (Skia PDF) ─► PdfPig verification
                                            ├─► Clean raster pages (Skia raster, same draw ops)
                                            │     └─► Degradation → scan variants (+ transformed annotations)
                                            │           └─► Raster-only / mixed PDFs
                                            └─► XRechnung / ZUGFeRD XML (from DocumentSpec)
                                                  └─► Dataset writer → manifests, splits → quality gates → report
```

Ground truth always flows **downwards** from the transaction. Nothing is
extracted back from a rendered file to make labels; extraction is used only to
*verify* labels.

### 6.2 The world: unit of generation and of splitting

A **world** is one fictitious musician over one tax year. It contains the
musician, their bank accounts, their counterparties, all transactions, and all
documents (including bank statements that cover many transactions).

Why worlds: bank statements and combined transfers link many transactions. If
splitting were done per transaction, union-find over those links would merge
nearly everything into one group. A world is a natural group that is closed
under all links. Clean/degraded variants and duplicates stay in their world
automatically.

Musician profiles vary: instrument, genre, teacher/performer/composer mix,
small-business (Kleinunternehmer-like) wording versus VAT-charging wording, KSK
membership, income level, share of foreign income.

### 6.3 Parties and fictional identities

- **Party types:** musician, supplier (music shops, repair workshops, sheet
  music publishers, software vendors, travel, hotels, studios, rehearsal
  rooms), concert organizer, venue, booking agency, students/schools, royalty
  society (GEMA-like, fictional name), insurers, administrative offices
  (KSK-like, tax-office-like, fictional names), banks, subcontractors.
- **Shared supplier pool.** Suppliers exist across worlds, as real big shops
  do. Each supplier has a fixed **house style**: layout family plus style
  parameters (fonts, colours, logo, label wording, number format). This makes
  "same supplier → same template" realistic and is needed for template
  discovery (Phase 6) and for unseen-supplier tests.
- **Fictional identities:** company names are built from synthetic parts and
  checked against a deny-list of well-known real brands. E-mail addresses use
  RFC 2606/6761 domains (`.example`, `.test`). Phone numbers use the ranges
  the Bundesnetzagentur reserves for film and TV (to be verified, §11).
- **Identifiers** (IBAN, USt-IdNr., Steuernummer, invoice numbers) have valid
  checksums, because extraction validators need them. They cannot be proven
  not to collide with real ones offline. Agreed policy (D14): German bank codes come from a fictional list, verified against the Bundesbank BLZ file during setup if available, and every document carries the synthetic marker.
- **Synthetic marker:** every document carries the PDF metadata
  `Keywords: SYNTHETIC` and a small visible marker ("MUSTER · SYNTHETISCH")
  whose position, size and style come from the *same* distribution for every
  class, including unknown documents. Marker tokens are annotated
  `is_synthetic_marker = true` and must be excluded from features. A quality
  gate tests that marker placement is independent of class.

### 6.4 Transactions and payments

- `EconomicTransaction`: id, world, direction (income/expense/neutral),
  counterparty, business purpose, line items, VAT groups, discounts, currency,
  service period, document date, rounding policy, `printed_vat_treatment`.
- **VAT data is tax-year data** in `configs/tax/vat_DE_<year>.json`
  (rates 19 % / 7 % / 0 %, exemption reasons, reverse-charge wording), with a
  source note. The generator records what a document *states* about VAT
  (`printed_vat_treatment`, e.g. "§ 4 Nr. 21 UStG exempt", "small business, no
  VAT shown"). It never asserts that the treatment is legally correct.
  `tax_treatment` in ground truth is `unknown` unless a scenario explicitly
  defines it. Such values are flagged `scenario_assumption = true`.
- **Payment events:** on time, delayed, partial (instalments), combined
  transfer (one bank line pays several invoices), overpayment, refund,
  cancellation with a Storno or credit note, unpaid, written off. Each event
  has its own date. Document date, service date and payment date are
  independent fields.
- **Missing documents:** the document plan records `expected_documents` and
  `generated_documents` per transaction. A missing receipt is an explicit,
  labelled fact.
- **Private and mixed-use** transactions appear on bank statements (groceries,
  rent) and some have documents (a laptop used partly privately). These carry
  `review_required` reasons.
- **Purposes:** instruments, accessories, repairs, sheet music, studio
  rental, rehearsal rental, travel, accommodation, teaching income,
  performance fees, royalties, booking commission, software, advertising,
  subcontractors, insurance, social insurance contributions, tax office
  correspondence, private, mixed, unknown.

### 6.5 Document families

| Class | Examples | Notes |
|---|---|---|
| Invoice (incoming/outgoing), credit note (self-billed, or from a supplier), cancellation | shop invoice, repair invoice, rehearsal-room rent (§ 4 Nr. 12), fee invoice by the musician, Gutschrift, Storno, supplier Gutschrift/Rechnungskorrektur | net pricing, multiple VAT groups, discounts, multi-page |
| Receipt | till receipt (80 mm thermal), hotel bill, train ticket-like, taxi | gross pricing, returns lines with negative amounts |
| Bank statement | monthly account statement | many transactions, multi-page, carry-over balances, combined transfers, private lines |
| Performance / teaching contract | gig contract, teaching agreement | prose with clauses, fee, dates, parties; often no VAT |
| Royalty statement | GEMA-like distribution statement (fictional society) | landscape tables, many works, small amounts |
| Insurance | instrument insurance policy, premium notice | |
| Administrative | KSK-like contribution notice, tax-office-like letter | official-letter layouts |
| **Unknown / out of scope** (separate set) | concert flyer, setlist, recipe, newsletter, private letter | no transaction link, own layout families |

Language: mostly German, some English (foreign suppliers, streaming
platforms) and some mixed documents. Currencies: mostly EUR, plus CHF, GBP,
USD, and one zero-decimal currency in tests.

**Deliberate hard cases:** ambiguous dates (`03/04/2026` in an English
document → `Ambiguous`), two unclearly labelled totals, handwritten-style
corrections drawn as an overlay, a VAT summary that disagrees with the line
items (labelled as inconsistent, never "fixed"), and cross-page tables with a
carried subtotal ("Übertrag").

### 6.6 Surface realization

A `DocumentSpec` holds canonical values. Realization turns them into visible
strings under a per-document `LocaleStyle`: label vocabulary
(`Rechnungsnr.`, `Rechnungsnummer`, `Beleg-Nr.`, `Invoice No.`), date format
(`15.12.2026`, `2026-12-15`, `15. Dezember 2026`, `Dec 15, 2026`), decimal and
thousands separators, currency position (`273,70 €`, `EUR 273.70`, `€273.70`),
negative style (`-12,00`, `12,00-`, `(12.00)`). Each realized string keeps a
link to its canonical value, so the annotation stores both
`visible_text` and the normalized `value`.

### 6.7 Layout engine and families

- **Engine** (shared): blocks such as Paragraph, KeyValue grid, Table (column
  specs, wrapping, row splitting, repeated headers, carry-over rows), Address
  window (DIN 5008-like), Logo (procedural vector shapes and initials),
  Rule, Spacer and Footer. It measures text with the bundled font, wraps
  lines, paginates and emits **draw ops**. Every text op carries a semantic
  tag: `(entity_id?, role ∈ {label, value, header, static, logo, marker},
  field_path?)`.
- **Families** are independent C# classes (`ILayoutFamily`), not style
  variations of one template. Each family has its own composition logic:
  for example DIN-5008 business letter, modern sidebar invoice, two-column
  header invoice, wholesale table-heavy invoice, minimal freelancer invoice,
  English-style invoice, 80 mm thermal receipt, hotel folio, bank statement
  list, prose contract with clauses, landscape royalty table, insurance
  letter, official notice, and several unknown-document families. Target for
  the first full corpus: **≥ 3 families per class**, so one family per class
  can be held out (§6.10).
- **Variation within a family:** page size (A4, A5, Letter, landscape A4,
  variable-length 80 mm), fonts, sizes, margins, column order, label order,
  optional fields, line wrapping, whitespace, document length.
- **Fonts:** bundled from `assets/fonts/` with license files: DejaVu
  (Bitstream Vera), Liberation (OFL), Noto Sans/Serif/Mono (OFL), IBM Plex
  (OFL), Source Sans/Serif (OFL), Courier Prime (OFL). The font files are
  stored in Git LFS (about 5 MB). System fonts are never used, so
  measurements are identical on every platform.

### 6.8 Rendering and token capture

- Draw ops go to a Skia canvas: an `SKDocument` PDF canvas (native text PDF)
  or an `SKSurface` raster canvas at a chosen DPI (clean page images).
- Skia's simple text path is used (no kerning and no ligatures; HarfBuzz may
  come later). Glyph advances from the font give **exact** token boxes. A
  token is a maximal non-whitespace run inside one text op. Token IDs are
  `<doc>:p<page>:t<index>`.
- **Verification** (quality gate): PdfPig extracts words from every native
  PDF. Each annotated token must match an extracted word: same text,
  IoU ≥ 0.9. On rasters, every token box must contain ink, and ink outside all
  boxes and graphics must stay below a threshold.
- **Raster-only PDFs:** page images (clean or degraded) are embedded as the
  only page content, with no text layer. **Mixed PDFs:** some pages native,
  some raster.

### 6.9 E-invoice fixtures (XRechnung / ZUGFeRD)

- From the same `DocumentSpec`, emit UN/CEFACT CII XML following the EN 16931
  data model (XRechnung CII syntax). Expected values are stored next to each
  XML file.
- ZUGFeRD-like hybrids: the XML is embedded into the PDF with PDFsharp.
- **Blocker, documented:** conformance is *not* claimed until the official
  XSD and Schematron (EN 16931, XRechnung/KoSIT) are downloaded during setup
  and validation passes. Until then, the fixtures are marked
  `conformance: unverified`. PDF/A-3 conformance is not claimed.

### 6.10 Scan degradation

- Input: clean raster pages. Operations (each with recorded parameters):
  rotation, skew, perspective warp, crop, blur (Gaussian and motion), JPEG
  compression, low resolution (down- and upsampling), Gaussian/salt-pepper
  noise, shadows and illumination gradients, faded text (contrast
  reduction), paper texture.
- **Severity tiers** (`none`, `light`, `medium`, `severe`) are sampled per
  variant. All parameters go into `degradation` with the clean parent ID.
- **Geometry:** all geometric operations compose into one 3×3 homography.
  Annotations are transformed with it (quads plus axis-aligned boxes).
- **Visibility** per token and entity: `visible`, `partially_clipped`,
  `clipped`, `degraded`. It is computed from the clipped area fraction and
  from local contrast and blur measured inside the transformed box.
  `clipped` or `degraded` entities become `Illegible` in the variant's document
  truth. Readable text is never invented.

### 6.11 Dataset storage

```text
artifacts/datasets/<name>/
  dataset.json            # generator version, schema version, seed, config + SHA-256, git commit, timing
  parties.jsonl  transactions.jsonl  payments.jsonl
  documents.jsonl         # one row per document instance: id, class, family, supplier_id, world_id,
                          # transaction_ids, clean_parent_id, degradation, kind (native|raster|mixed|xml), sha256
  annotations/<doc_id>.json   # pages, tokens, entities, relations, field states
  pdf/<doc_id>.pdf   xml/<doc_id>.xml   pages/<doc_id>/p001.png (optional)
  splits.jsonl            # doc_id → split, plus the world → split table
  reports/quality.json  reports/quality.md  reports/contact_sheet_*.png  reports/pages/*.png
```

Generated datasets stay outside Git. A small fixture set (about 30 documents,
covering every class, at least one raster, mixed, degraded and XML example; a
few MB) is checked in under `tests/fixtures/synthetic/` together with the
command that regenerates it. Its PDFs and PNGs are in Git LFS, and its JSON
and XML are plain Git. A test regenerates the fixture and compares it: JSON
byte for byte on every platform, and binaries byte for byte on the platform
that produced the checked-in copy (Linux), except simulated scans, whose
pixels may differ slightly between CPUs.

### 6.12 Splits

Split assignment happens **at the world level, before generation**:

1. Pools are partitioned up front: suppliers into *seen* / *held-out*, layout
   families into *seen* / *held-out* (at least one per class where the class
   has ≥ 3 families).
2. Worlds are assigned to `train`, `validation`, `calibration`, `test_iid`,
   `test_unseen_supplier`, `test_unseen_template`, `test_unseen_joint`.
   Held-out pools are used **only** by worlds in the matching test split.
   This guarantees no leakage and avoids generating documents that would be
   thrown away.
3. Unknown/out-of-scope documents form `test_unknown`, plus a small share in
   training for the reject class (configurable; default 0 for strict OOD). Since
   generator 2.3 the calibration split may hold unknown-only worlds in five other
   kinds (programme, rehearsal plan, technical rider, menu, instrument list) that
   `test_unknown` never uses, for choosing the out-of-scope rule (D41).
4. Scan severity: every test split reports results per severity tier. The
   `severe` tier can optionally be held out of training.
5. A leakage check (quality gate) verifies: no transaction, world, clean
   parent, supplier (for unseen tests), family (for unseen tests) or
   duplicate (equal content hash or near-duplicate perceptual hash) crosses
   split boundaries.

### 6.13 Scale

Following the latest instruction, scale starts small:

| Dataset | Size | Purpose |
|---|---:|---|
| `fixture` | ~30 docs | checked in, used by automated tests |
| `smoke` | ~250 docs | fast end-to-end check of every gate (minutes) |
| `corpus-v1` | **3,000 training + 1,000 test** | first real dataset |

`corpus-v1` breakdown (agreed): the 3,000 "training" documents are the
training pool. Grouped by world, about 2,400 of them go to `train`, 300 to
`validation` and 300 to `calibration`. The 1,000 test documents are split into
about 400 `test_iid`, 200 `test_unseen_supplier`, 150 `test_unseen_template`,
100 `test_unseen_joint` and 150 `test_unknown`. Class proportions follow the
brief's ratios (invoices 37.5 %, receipts 25 %, bank statements 12.5 %,
contracts, royalties, insurance and administrative 6.25 % each), with a
minimum per class so that every class has enough test examples. The counts
include scan variants: by default about 25 % of documents are degraded
variants, 10 % raster-only and 5 % mixed. The 80,000-document target is
postponed until the models show they need more data.

### 6.14 Quality gates (`mtax synth validate`)

Hard failures (the gate fails):

- Arithmetic: line totals, VAT groups, discounts, net/VAT/gross and statement
  balances all recompute under the stored rounding policy. The exceptions are
  documents deliberately labelled inconsistent, and those must be flagged.
- Currency consistency: one currency per amount group; FX lines are explicit.
- Annotation bounds: boxes lie within `[0,1]`; tokens lie on their page.
- Source spans: every `Present` field has evidence whose token text, joined,
  equals `visible_text`.
- Links: every transaction ID referenced exists; every payment matches;
  missing documents are declared.
- Token/PDF agreement (§6.8) and raster ink checks.
- Split leakage (§6.12).
- Determinism: generating the fixture twice gives identical hashes, and the
  JSON hashes equal the checked-in ones on every platform.
- Renderability: every PDF opens with PdfPig and renders with PDFium within
  limits.
- Coverage: every class, family, language, page kind and severity tier has
  valid examples.
- Synthetic marker independence from class.

Reports (inspected by a human): class, family, language and split
distributions; layout diversity (families per class, distinct suppliers);
entity coverage per field and state; degradation statistics; generation
throughput (documents/s, pages/s); a stratified contact sheet
(class × family × severity); and representative full pages with box overlays.

### 6.15 CLI

```text
mtax synth generate  --config configs/synthesis/smoke.json --seed 20261226 --out artifacts/datasets/smoke
mtax synth validate  artifacts/datasets/smoke              # exit code ≠ 0 if a hard gate fails
mtax synth report    artifacts/datasets/smoke              # stats, contact sheets, overlay pages
mtax synth fixtures  --out tests/fixtures/synthetic        # regenerate the checked-in fixture set
```

Generation is parallel across worlds. Peak memory is bounded by streaming
documents to disk.

### 6.16 Phase 1 milestones (each leaves the repository green)

1. Solution skeleton, build/lint/test tooling, `Schema` (field states, Money,
   IDs, coordinates, JSON, schema export) with tests.
2. PRNG streams, world and party generation, transactions, payments, ledger
   validators, property tests on arithmetic.
3. Document plans, `DocumentSpec`, surface realization.
4. Layout engine, Skia PDF/raster rendering, token capture, PdfPig
   verification, first 3 families (invoice, receipt, bank statement).
5. Remaining families until every class, including unknown, has ≥ 3.
6. Degradation and visibility; raster-only and mixed PDFs; XML fixtures.
7. Dataset writer, splits, leakage checks.
8. Quality gates, report, contact sheets; fixture set; `smoke` passes.
9. `corpus-v1` generated and validated; `DATASET.md`, `EVALUATION.md` and the
   progress report written.

## 7. Later phases (outline, to be detailed when each phase starts)

### 7.1 Training in Python, release in C#

Python is used in `dev/training/` only. Training follows the hajde-ano pattern
(`dev/train_ner.py`): train, export to ONNX, quantize if useful, and
**evaluate the exported file with ONNX Runtime from C#**. The reported quality
and speed are therefore those of what ships.

To avoid differences between training and runtime:

1. **Features are computed once, in C#.** `mtax features export` writes
   feature tensors from the dataset into `artifacts/`: token and block
   features, spatial grids, graph nodes and edges, text n-gram IDs, page
   thumbnails. Python reads them (NumPy `.npy` + JSON metadata) and trains
   only the model.
2. **Models are exported** to ONNX (`torch.onnx`, `skl2onnx`, `onnxmltools`
   for LightGBM). Very simple models, such as linear models over a
   C#-computed vocabulary, may be exported as versioned JSON weights instead.
3. **Equivalence test:** for a sample of inputs, the Python model's outputs
   and the C# ONNX Runtime outputs must agree within a tolerance. This test
   runs in the training script before a model is accepted.
4. **Model cards:** every shipped model has a card in `models/<name>/`
   with the dataset version, split, training command, git commit, metrics
   measured in C#, license of any pretrained weights, and SHA-256.
5. Every operator used must be supported by ONNX Runtime's CPU provider on
   all three systems. For the GNN, message passing is written with plain
   `index_add`/`scatter` ops in PyTorch (exported as `ScatterElements`, opset
   ≥ 16) if PyTorch Geometric's layers do not export cleanly.

Heavy training dependencies (torch, PyG, LightGBM, skl2onnx) are installed
separately, as documented in `CONTRIBUTING.md`, not in `dev/requirements.txt`.

### 7.2 Phases

- **Phase 2 – Ingestion:** detailed in §7.3.
- **Phase 3 – Classification:** detailed in §7.4.
- **Phase 4 – Extraction:** detailed in §7.5.
- **Phase 5 – Constraints:** detailed in §7.6.
- **Phase 6 – Templates:** detailed in §7.7.
- **Phase 7 – Reconciliation:** detailed in §7.8.
- **Phase 8 – Uncertainty:** detailed in §7.9.
- **Phase 9 – Application:** detailed in §7.10 (core library, CLI and a first Avalonia
  desktop application, D34; self-contained packages for every RID are still open).
- **Phase 10 – Tax drafts:** detailed in §7.11.

### 7.3 Phase 2 — Ingestion (detailed)

Date: 2026-12-26. Ingestion turns one input file into an `IngestedDocument`: pages,
words with boxes, lines and blocks in reading order, structured e-invoice data if any,
and a record of where every piece came from. Later phases read only this record, never
the file.

#### 7.3.1 Pipeline

```text
file bytes ──► sniff + limits ──► SHA-256 (cache key with pipeline version)
   ├─ XML (CII) ───────────────────────────────► e-invoice record (source: xml)
   └─ PDF ──► open with PdfPig (lenient, limits)
               ├─ embedded factur-x.xml / xrechnung.xml ─► e-invoice record (source: embedded_xml)
               └─ per page:
                    text layer covers the page? ──yes─► words from glyphs (source: pdf_text)
                                                 └no──► PDFium raster ─► OCR (source: ocr)
                                                                          ─► words with confidence
               ─► lines, blocks, reading order (per page, one algorithm for both sources)
               ─► discrepancies: e-invoice values not found in the visible text
```

Order of preference: structured XML, then the native text layer, then OCR. A page whose
text layer holds fewer than `min_text_chars` letters (default 8) but carries images is
treated as raster, so scans with a stray header in text still go through OCR. A page
with both a full text layer and images (a scan with an OCR layer from another tool) keeps
the text layer; whether to trust a foreign OCR layer is decided by benchmark later.

#### 7.3.2 Output record (`MusicianTax.Schema`, `ingestion.schema.json`)

```text
IngestedDocument
  schema_version, pipeline_version, source_sha256, source_kind (pdf | xml), file_size
  pages[]: index, width_pt, height_pt, rotation, source (pdf_text | ocr | none),
           has_images, raster {dpi, width_px, height_px}?
  words[]: id (p<page>:w<i>), page, text, box (normalized, top-left origin, as annotations),
           quad?, source, confidence (1.0 for pdf_text), font {name, size_pt, bold}?, line
  lines[]: id, page, word ids, box, angle; blocks[]: id, page, line ids, box
  reading order: words, lines and blocks are stored in reading order
  einvoice?: source (xml | embedded_xml), syntax (cii | ubl), profile id, parsed fields
             (document number, dates, parties, VAT IDs, IBAN, currency, totals, VAT
             breakdown, line items) as FieldValues with their XML path as evidence
  discrepancies[]: kind, field, detail (no document text beyond the value in question)
  problems[]: recoverable problems (page unreadable, OCR skipped by a limit, …)
```

Boxes use the coordinate system of the annotations (§5.4), so ingestion output and
ground truth compare directly. The record has no timing and no absolute paths; for a
fixed pipeline version and fixed models it is byte-identical across runs on one
platform. OCR output may differ in the last float digits between platforms, so it is not
compared across platforms.

#### 7.3.3 Native text

Words come from PdfPig letters, grouped by hajde-ano's `PdfText` algorithm (adapted):
orientation clusters, rows by baseline, words split at gaps > 0.18 em, columns at gaps
> 2.5 em, recursive XY-cut for reading order. Boxes are the union of loose glyph boxes,
mapped from PdfPig's display space to the normalized displayed page (crop box and
`/Rotate` handled). Font name, size and a bold flag (from the font name) are kept per word.

#### 7.3.4 E-invoices

Hardened readers for both EN 16931 syntaxes: CII (the syntax we generate and the one
ZUGFeRD/Factur-X use) and UBL 2.1 invoices and credit notes (the other XRechnung
syntax), mapped to the same fields: `DtdProcessing.Prohibit`, `XmlResolver = null`, 5 MB
maximum, no schema download. Other XML is reported in `problems`, not guessed. This is
plain parsing: e-invoices need no machine learning; only the documents that are not
e-invoices go through text extraction and OCR.
Embedded files are found through the catalog's `/Names /EmbeddedFiles` tree and `/AF`;
only names that look like an e-invoice are parsed. Every amount is converted to `Money`
with the currency's exponent; a value that does not parse becomes `illegible`, a missing
element `absent`. XSD/Schematron validation stays out until the official artifacts are
available (§11); the record says `conformance: unverified`.

Discrepancy check (hybrids): the gross total, document number and date of the XML are
looked up in the PDF text in the usual German and English formats; a value the PDF does
not show is recorded as a discrepancy. Which source wins is decided later (Phase 5), not
here.

#### 7.3.5 Rasterization

PDFium (`bblanchon.PDFium.*`, as in hajde-ano; source-generated P/Invoke; one global
lock, since PDFium is not thread-safe) renders raster pages for OCR at `ocr_dpi`
(default 200; capped so that a page stays below `max_page_pixels`). The same renderer
closes the Phase 1 gap: `mtax synth validate` checks that every PDF renders with PDFium
(renderability gate, §6.14).

#### 7.3.6 OCR

Engine: PaddleOCR PP-OCRv5 through ONNX Runtime (CPU), run entirely in C#:

- **Detection** (`PP-OCRv5_mobile_det`, 4.8 MB): resize so the long side is at most
  `det_max_side` (default 4000, i.e. full resolution at 200 dpi: shrinking an A4 page to
  1600 px loses small print) and both sides are multiples of 32; normalize with the
  ImageNet mean and standard deviation; DB post-processing in C#: threshold 0.3,
  connected components, minimum-area rectangle (convex hull + rotating calipers),
  box score ≥ 0.6, unclip by `area × 1.5 / perimeter`.
- **Recognition** (`latin_PP-OCRv5_mobile_rec`, 7.9 MB, covers German, ä ö ü ß and €):
  each detected rectangle is sampled into a strip 48 px high (bilinear, rotated
  rectangles straightened), batched by width; greedy CTC decoding with the model's
  dictionary. Characters keep their time step, which gives their horizontal position
  in the strip; a line is split into words at spaces, and every word gets a quad on
  the page from the positions of its first and last character.
- **Confidence**: per word, the mean of the maximum softmax probability of its
  characters (raw, uncalibrated; calibration is Phase 8).

Models come from the RapidOCR project's ONNX conversions of the official PaddleOCR
weights (Apache-2.0). `dev/fetch_models.py` downloads them with pinned SHA-256 hashes
into `models/ppocr-v5-latin/` (Git LFS) together with a model card (source URLs,
licenses, hashes, the benchmark result). Inference uses one intra-op thread per session and
parallelism across pages, so results do not depend on the thread count.

**Reference**: Tesseract 5 (`deu` + `eng`, LSTM) runs only from `dev/` (it needs a
subprocess, which `src/` may not start): `dev/ocr_benchmark/run_tesseract.py` reads the
page images that `mtax ingest pages` exported and writes word predictions in the same
JSON format, which `mtax ingest eval` scores like any engine.

**Own recognizer** (trained on synthetic crops in `dev/training/`) is deferred until the
benchmark shows where the pretrained recognizer fails; the crops can be cut directly
from the annotated raster pages.

#### 7.3.7 Limits and isolation

Defaults (configurable in `IngestionLimits`): 50 MB per file, 200 pages, 40 MP per
rendered page, 5 MB per XML, 120 s per page (OCR of one page takes 15–20 s on one core;
checked between stages, a stage that runs over is not killed). Evaluations switch the
time limit off, because whether a page runs over depends on the machine's load and would
make scores irreproducible. Messages never quote document content.
Isolation in a worker process is postponed to Phase 9, where the application has a
process model; until then ingestion runs in-process and only on the user's own files.

#### 7.3.8 Evaluation (`mtax ingest eval`)

Ingestion is scored against the synthetic annotations (EVALUATION.md):

- **Matching**: per page, predicted words and ground-truth tokens are joined into
  connected groups wherever their boxes overlap (IoU > 0 and the overlap covers at
  least half of the smaller box), so splits and merges are not double-penalized. In
  each group, texts are concatenated in reading order and compared by edit distance.
- **CER/WER** over tokens with visibility `visible`; `partially_clipped` reported
  separately; `degraded` and `clipped` tokens are excluded from CER but counted, and
  predictions that match them are not counted as insertions. Decorative rules (`-----`,
  `=====`) are layout, not text: OCR engines do not report them, so they are left out on
  both sides and only counted.
- **Box recall**: share of visible tokens with a one-to-one predicted word of IoU ≥ 0.5.
- **E-invoice fields**: exact match of every parsed field against the annotation's
  field states.
- **Strata**: kind (native, raster, mixed, xml), severity tier, class and split, each
  with document and token counts. Output: `reports/ingestion-<engine>.{json,md}` in the
  dataset directory.

Native pages are expected at CER ≈ 0 and box recall ≈ 1; any other result is a bug in
text reconstruction. For OCR, the benchmark on the test splits of `corpus-v1` decides
which engine and settings ship, and also checks the visibility model of §6.10: CER on
`degraded` tokens should be clearly worse than on `visible` ones.

#### 7.3.9 Projects and CLI

```text
MusicianTax.Ingestion    sniffing, limits, PdfPig text reconstruction, embedded files,
                         CII and UBL readers, PDFium renderer, OCR (ONNX Runtime), layout
                         (lines, blocks, reading order), discrepancy check
MusicianTax.Evaluation   matching, CER/WER, box recall, field accuracy, strata, reports
```

Dependencies: Schema ← Ingestion ← Evaluation ← Cli; Dataset (validation) uses
Ingestion's renderer for the renderability gate.

```text
mtax ingest file  <file> [--out <file.json>] [--no-ocr]
mtax ingest pages <dataset> --split <s> --out <dir> [--dpi <n>]   # page images for external engines
mtax ingest eval  <dataset> [--split <s>…] [--kind <k>…] [--engine <label> | --predictions <dir>]
                  [--save-predictions <dir>] [--threads <n>] [--dpi <n>]
```

#### 7.3.10 Phase 2 milestones

1. `Ingestion` project, schema of `IngestedDocument`, limits, sniffing; native text
   words, lines, blocks, reading order; `mtax ingest file`.
2. CII and UBL readers, embedded-file extraction, discrepancy check.
3. PDFium renderer; renderability gate in `mtax synth validate`.
4. `Evaluation` project and `mtax ingest eval` for native and XML documents
   (expected: CER 0, all fields exact).
5. OCR with PP-OCRv5 through ONNX Runtime; model fetch script, model card.
6. Tesseract reference via `mtax ingest pages` and `dev/ocr_benchmark/`; benchmark on
   the test splits of `corpus-v1`; results in the model card and the progress report.

### 7.4 Phase 3 — Classification (detailed)

Date: 2026-12-27. Classification reads an `IngestedDocument` (§7.3.2) and, optionally,
the user's profile, and says what the document is: its class and subtype, the economic
direction, the business purpose, the VAT treatment it prints, and whether it is out of
scope. Every answer carries raw scores and its evidence; calibration is Phase 8.

#### 7.4.1 Heads

| Head | Values (corpus-v1) | Labels from | Method |
|---|---|---|---|
| `class` | 7 in-scope classes | `documents.jsonl` | learned |
| `subtype` | 16 (e.g. `invoice_incoming`, `credit_note`, `hotel_folio`) | `documents.jsonl` | learned; restricted to the subtypes of the predicted class |
| `direction` | income, expense, neutral | the transaction | fixed table from the subtype (D19) |
| `purpose` | 17 of the 21 `Purpose` values occur | the transaction (documents with a transaction; not statements) | learned |
| `printed_vat_treatment` | the printed statement (`small_business_no_vat`, `exempt_teaching`, `reverse_charge`, …) or `none` | annotation field `printed_vat_treatment` | rules with evidence |
| `unknown` | in scope / out of scope | `class = unknown` | similarity to the training documents (§7.4.5) |

**Payment status is not a head** (D20). Whether something was paid, partly paid or
written off is shown by the bank statement, not by the invoice: it is decided by
reconciliation (Phase 7). What a document itself says about payment ("Betrag dankend
erhalten", a till receipt) follows from its subtype. **Tax treatment** stays rule-driven:
the head reports only what the document prints, never a legal judgment, and any
non-standard treatment is marked for review.

**Direction** depends on who the user is: an invoice is income if the user issued it.
The classifier therefore receives a `UserProfile` (names, IBANs, VAT IDs, tax numbers;
in the dataset taken from the world's musician). Mentions of the profile are replaced
by a placeholder token before text features are computed (so names do not become
vocabulary), and their position becomes a feature (§7.4.3). Without a profile, the
direction of invoices is reported as unknown.

#### 7.4.2 Input text

Training uses the same input as run time: `mtax ingest batch` ingests every document
of the dataset once (OCR included, no time limit) into `artifacts/ingested/<dataset>/`,
and features are computed from those records, never from the annotations. Training on
annotation tokens would teach the model text that OCR never delivers.

Normalization (C#, `MusicianTax.Features`): words in reading order; NFKC, lower case;
every digit becomes `0` (amounts, dates and numbers do not become vocabulary, their
shape does); the synthetic marker ("MUSTER · SYNTHETISCH") and other words only the
generator prints ("(fiktiv)", "synthetisches Muster ohne Rechtswirkung") are removed,
since real documents do not have them and some are specific to a class (D21); profile mentions become `⟨self⟩`. XML-only e-invoices have no
words: their text is built from the parsed fields (party names, line descriptions,
printed notes) so the same text models can score their purpose.

#### 7.4.3 Features (computed in C#, exported for training)

- **Text**: word unigrams and bigrams, and character 3–5-grams inside words (robust to
  OCR errors). Vocabularies are built on `train` only (document frequency ≥ 3, at most
  65,536 entries per block); weights are sublinear TF (1 + log tf) × smoothed IDF,
  L2-normalized per block, blocks concatenated with equal weight.
- **Layout and structure** (dense, about 40 values): page count, landscape share, words
  per page, share of OCR pages and mean OCR confidence, share of numeric, amount-shaped
  and date-shaped tokens, number of lines with two or more amounts (tables), checksum-
  valid IBANs and VAT IDs, share of bold words, share of text in the top fifth of page 1,
  e-invoice present and its type code.
- **Profile**: whether the user is mentioned, the vertical position and the region of
  the first mention on page 1 (letterhead, address window, footer), whether the user's
  IBAN or tax identifiers appear (an outgoing invoice asks to be paid to the user's IBAN).

`mtax features export <dataset> --ingested <dir> --out <dir>` writes, per split, the
sparse TF-IDF matrix (CSR: `data`, `indices`, `indptr` as `.npy`), the dense matrix, the
labels and a `meta.json` (document IDs, worlds, strata, feature names, vocabulary hash).
The vocabulary and IDF are written once (`vocabulary.json`) and ship with the model, so
training and run time compute identical inputs.

#### 7.4.4 Models

1. **Rules for e-invoices**: an XML e-invoice (standalone or embedded) is class
   `invoice`; the type code gives the subtype (380 invoice, 381 credit note, 384
   cancellation, 389 self-billed credit note), and the seller compared with the profile
   gives incoming or outgoing (a 381 sold by the user is a cancellation, one sold by a
   supplier a `credit_note_incoming`).
   Purpose still comes from the text model.
2. **Baseline (M1)**: one linear SVM per learned head (one-vs-rest, `LinearSVC`, `C`
   chosen on `validation` from a fixed grid), trained in `dev/training/` on the exported
   TF-IDF and profile features, exported as JSON metadata + `.npy` weights and scored in C#
   (§7.1, "very simple models … as versioned JSON weights"). Linear weights also give the
   explanation: the n-grams that contributed most to the winning class.
3. **Fusion (M2)**: LightGBM per head over out-of-fold SVM scores (5 folds grouped by
   world on `train`), the layout and the profile features; exported to ONNX with
   `onnxmltools` and run with ONNX Runtime. M2 ships only if it beats M1 on `validation`
   (EVALUATION.md, "Baselines"); otherwise M1 ships and M2's numbers are reported.
4. **Deferred, by evidence**: FastText embeddings (the license of the German vectors is
   unresolved, §11, and they are gigabytes) and page-thumbnail CNNs (layout signals risk
   learning our 32 hand-written families; pretrained weights need a license review). They
   are added only if the validation errors of M1/M2 show a need that text cannot cover.

`subtype` is predicted among the subtypes of the predicted class, so the two heads never
disagree; `direction` follows from the subtype (and, for invoice subtypes, from the
profile features the subtype model already uses).

#### 7.4.5 Out-of-scope documents

corpus-v1 has no out-of-scope documents outside `test_unknown` (strict OOD, §6.12), so
the detector is not trained on them, and no split before the test splits can choose
between detectors. The method is therefore fixed here, before any result: the **score
is the mean cosine similarity of the document's TF-IDF vector to its 5 nearest
`train` documents**; the **threshold** is the 5th percentile of that score on the
in-scope `calibration` documents (so about 95 % of in-scope documents are accepted).
The reference vectors ship with the model. Reported: AUROC (`test_unknown` against the
in-scope test splits), recall of unknowns at the threshold, and recall of unknowns when
95 % of in-scope documents are kept (EVALUATION.md). The maximum SVM margin is reported next to it as a diagnostic
only; it does not replace the pre-registered score after the fact.

Changed later, each on non-test data: the threshold keeps 95 % of the in-scope `train`
documents scored only against the other layout families (D36), because the calibration
rule rejected a third to a half of an unseen layout. And a document that prints fewer
amounts than `min_amounts` (1 so far: at most 0.5 % of the in-scope train documents print
fewer) is out of scope whatever its similarity (D41): every in-scope class is about money,
and a set list or a rehearsal plan shares the work titles of royalty statements. The rule
was chosen on the out-of-scope kinds of `calibration` (§6.12). The pooled 95 % kept fewer of
the classes whose documents are least alike across layouts: a bank statement's words are
half party names, the rest dates and amounts, so even a statement of a known layout from
another world scores about 0.37. A class therefore gets its own threshold, the quantile
that keeps 95 % of its own documents scored against the other families, but never above
the pooled one (`class_thresholds` in `model.json`, D47; bank statements and receipts so
far); the class is the one predicted. `OutOfScopeResult` carries the similarity, the
threshold applied, the amount count and the minimum.

#### 7.4.6 Printed VAT treatment (rules)

The annotations mark `printed_vat_treatment` as present only where the document prints a
statement about its VAT treatment; ordinary VAT lines are amounts, extracted in Phase 4.
The head therefore says which statement is printed, or `none`. Ordered patterns over the
normalized text: reverse charge ("Steuerschuldnerschaft des Leistungsempfängers",
"reverse charge", § 13b), small business (§ 19 UStG, "Kleinunternehmer"), exempt teaching
(§ 4 Nr. 21), exempt cultural (§ 4 Nr. 20), exempt letting of rooms (§ 4 Nr. 12),
insurance tax ("Versicherungsteuer"),
otherwise `none`. The matched words are the evidence. Scored against the annotation:
`present` → its value, `absent` → `none`; `illegible` and `not_applicable` are not
scored.

**Mixed-use goods (D48).** A purchase (direction expense, or an incoming invoice) whose
words name goods that are commonly used privately too (`MixedUseGoods`: computers,
laptops, tablets, phones, screens and studio monitors, hard disks, printers, cameras, audio
interfaces, USB microphones, headsets …; parts of German compounds, endings such as
"…monitor" and "…drucker" but not "Monitorwege" or "Druckerpapier", whole words such as
"PC" and "Handy") gets the purpose `mixed`, whatever the head guessed, and every expense
with the purpose `mixed` gets the review reason `mixed_use`. The head learns purposes
largely from issuers and layouts, which do not carry over to unseen suppliers and layouts;
the names of the goods do. The explanation of the purpose is then `rule:<word>`. Only the
business share of such a purchase counts, and no document prints it (§7.11.2).

#### 7.4.7 Output record (`classification.schema.json`)

```text
DocumentClassification
  schema_version, model_version, source_sha256
  class      {value, scores{class: raw score}}       subtype {value, scores}
  direction  {value | unknown, basis (subtype | profile | none)}
  purpose    {value, scores} | null for statements (out of scope: best guess, flagged)
  printed_vat_treatment {value, evidence[word ids]}
  out_of_scope {score, threshold, is_out_of_scope}
  explanation[]: head, class, top n-grams and features with their contribution
  review[]: reasons (out of scope, low margin, non-standard VAT treatment, no profile)
```

Scores are raw (margins or LightGBM probabilities), never presented as calibrated
probabilities. The record quotes document text only in `explanation` (n-grams), which
stays on the user's machine like the document.

#### 7.4.8 Evaluation (`mtax classify eval`)

Per head: accuracy, macro-F1 with a 95 % bootstrap interval (1,000 resamples over
worlds), per-class precision and recall, confusion matrix; strata kind, severity tier,
class and split, as in EVALUATION.md. Out of scope: §7.4.5. Each head is scored on the
documents where it applies (purpose: documents with a transaction; VAT: where the field
is present). Output: `reports/classification-<model>.{json,md}`. Model selection uses
`validation` only; the test splits are run once for the shipped model, and the results
go into the model card (`models/doc-classifier/README.md`).

#### 7.4.9 Projects and CLI

```text
MusicianTax.Features        normalization, profile matching, vocabularies, TF-IDF, dense
                            features, labels, .npy writer, `features export`
MusicianTax.Classification  model loading (JSON, .npy, ONNX), linear scorer, fusion,
                            e-invoice and VAT rules, out-of-scope detector, classifier
```

Dependencies: Schema ← Features ← Classification ← Evaluation ← Cli.

```text
mtax ingest batch    <dataset> --out <dir> [--split <s>…] [--threads <n>]
mtax features export <dataset> --ingested <dir> --out <dir>
mtax classify file   <file.pdf|file.xml|ingested.json> [--profile <profile.json>] [--model <dir>]
mtax classify eval   <dataset> --ingested <dir> [--split <s>…] [--model <dir>]
mtax classify check  --model <dir> --features <dir> --expected <file.npy>   # equivalence test (§7.1)
```

Training: `dev/training/train_classifier.py` (dependencies pinned in
`dev/training/requirements.txt`, installed separately).

#### 7.4.10 Phase 3 milestones

1. `mtax ingest batch`; `Features` project: normalization, profile, labels, vocabularies,
   TF-IDF, dense features; `mtax features export`; classification schema.
2. Training environment and M1 (linear SVM per head) in `dev/training/`; `Classification`
   project: linear scorer, e-invoice and VAT rules, out-of-scope detector;
   `mtax classify file`.
3. `mtax classify eval`: metrics, bootstrap intervals, strata, out of scope; M1 on
   `validation`.
4. M2 (LightGBM fusion, ONNX) and the equivalence test; ship decision on `validation`.
5. Test splits once for the shipped model; model card, progress report, documentation.

### 7.5 Phase 4 — Extraction (detailed)

Date: 2026-12-27. Extraction reads an `IngestedDocument` and its classification and
fills `DocumentFields` (§5.1): every field gets one of the five states, every present
value its evidence (page, box, word IDs) and a raw score. Arithmetic checks across
fields are Phase 5; calibration is Phase 8.

#### 7.5.1 Fields

| Group | Fields | Type |
|---|---|---|
| header | document number, payment reference, issuer name, recipient name | text |
| header | document date, service period start and end, due date | date |
| header | issuer VAT ID, issuer tax number, issuer IBAN, account IBAN | identifier (checksum where one exists) |
| header | net, VAT and gross total, opening and closing balance | money |
| header | printed VAT treatment | the Phase 3 rule (§7.4.6), with its evidence |
| header | currency | from the currency of the amounts read; absent if none is printed |
| table | line items: description, quantity, unit price, VAT rate, line total | rows |
| table | VAT breakdown: rate, net, VAT, gross | rows |
| table | statement lines: booking date, counterparty, reference, amount | rows |

E-invoices are not extracted: their XML fields (Phase 2) are the result, and for hybrids
the PDF is searched for each XML value only to attach evidence.

#### 7.5.2 Labels

Each ingested word (never an annotation token, §7.4.2) gets the field of the annotation
value token it covers: a word and a token are linked if their overlap is at least half
of the smaller box (the Phase 2 rule, §7.3.8); with several, the largest overlap wins.
The tag is the field path without indices (`line_items[].line_total`), or `O`. Values
the generator marks as distractors (`#alt`, `#struck`) and `carry_over` are `O`. Two
more targets come from the annotation: whether two words belong to the same entity, and
whether two table words belong to the same row.

#### 7.5.3 Word graph and features (C#)

Nodes are the words of a document (the synthetic marker removed, §7.4.2). Lines are
visual rows rebuilt from the boxes after removing the page's skew (median baseline
angle), because the ingestion's lines stop at block borders (D22). Edges: the
left and right neighbour on the same row, the nearest word above and below whose
horizontal extent overlaps, and the 6 nearest words by box-centre distance, made
symmetric. Node features: box geometry, page, font size and bold where known, OCR
confidence, the value type (amount, date, IBAN and VAT ID with valid checksum, tax
number shape, percent, integer, currency sign), the keyword group of the word and of
the nearest label word to its left and above (a small German/English lexicon: "Rechnung
Nr.", "Datum", "fällig", "Summe", "MwSt", "IBAN", "Kontostand", …), whether the word is
part of the user's name, the predicted class, and the same type features of the four
neighbours. Words also carry an ID in a train-only vocabulary (folded, digits masked,
document frequency ≥ 3) and a shape ID. Edge features: dx, dy, distance, same line,
horizontal overlap. `mtax extract export` writes them as `.npy` per split.

#### 7.5.4 Models

1. **Rules (M0, C#)**: for each header field, candidates are the words of the right
   value type to the right of or below a label of that field (lexicon), scored by
   distance; the issuer is the first line of the letterhead block. Header fields only;
   M0 is the floor and is reported, not shipped.
2. **Node tagger (M1)**: LightGBM over the node features (own and neighbours'),
   exported to ONNX. It replaces the CRF baseline planned in §7.2 (D22): no CRF library in our
   stack exports to ONNX or plain weights, and a linear chain over reading order fits
   two-dimensional layouts poorly; neighbour features give the tagger the same context.
3. **Graph network (M2)**: word and shape embeddings plus the node features, three
   attention message-passing layers over the edges (written with `index_add`, §7.1),
   a node head (tag) and an edge head (same entity, same row). PyTorch, exported to ONNX
   (opset 17).

Ship rule, fixed now: the model with the higher micro-F1 of field values on
`validation` (header fields and table cells together, §7.5.6) ships; a tie keeps the
simpler model.

#### 7.5.5 Decoding (C#, shared by M1 and M2)

- **Entities**: words with the same tag that are adjacent in a line (gap below 1.5 word
  heights) form an entity; with M2, the edge head may join or split them (probability
  0.5). The entity score is the mean tag probability of its words.
- **Header fields**: each entity of the field's tag whose text parses as the field's
  type is a candidate. No candidate → `absent`; the best candidate → `present`; a second
  candidate with a different value scoring at least 0.8 of the best → `ambiguous` with
  both. Words of a field's tag that do not parse are `illegible` if no candidate parses.
  A field never seen on the predicted class in `train` is `not_applicable` (the table
  ships with the model).
- **Tables**: each entity of a table's anchor (line total, amount, VAT amount) starts a
  row; every other cell of that table joins the row whose anchor is closest vertically
  on the same page (multi-line descriptions are joined). Rows are ordered by page and
  position.
- **Statement rules (D39)**: a booking-date cell that reads only as its space-separated
  parts ("03.01.2026 03.01.2026": booking and value date side by side) gives one date if
  the parts agree, else is ambiguous. When the amounts tagged on consecutive printed lines
  differ by an amount printed on the later line (on at least 60 % of the lines, at least
  two checks), the tagged column is a running balance: each line takes the difference of
  its balance and the previous one (the opening balance for the first line) as its amount,
  with the printed amount as evidence, two anchors on one line make one line, and the
  review lists `amount_from_balance:statement_lines`. A full stop OCR read after an amount
  ("466.48.") is dropped.
- **Party label rows (D40)**: when the tagger gives no entity for `issuer_name` (in
  contracts also for `recipient_name`), a visual row that starts, or starts a column,
  with a party label gives the name after it, up to the next column gap, a comma or eight
  words ("Veranstalter | Konzertbüro Nord GmbH", "Auftraggeber: Musikschule Am Markt,
  …"). Labels: the lexicon's `issuer` group in every class; in contracts also the
  organiser's or school's roles (Auftraggeber, Konzertveranstalter, Träger) for the
  issuer and the musician's (Auftragnehmer, Künstler/in, Musiker/in, Lehrkraft,
  Dozent/in, Honorarkraft, Mitwirkende/r) for the recipient. The name scores 0.5, so it is
  listed for review; a row whose value is itself a label (a signature line) or a quoted
  role gives nothing.
- **Parsing**: German and English amounts ("1.234,56", "1,234.56", "-17,18", "17,18-",
  "€"), dates ("23.09.2026", "23.09.26", "27. Mai 2026", "2026-09-23", "March 5, 2026"),
  rates, quantities; IBANs and VAT IDs are kept only with a valid checksum, compacted.

#### 7.5.6 Evaluation (`mtax extract eval`)

- **Header fields**, per field and micro-averaged: a predicted present value is correct
  if it equals the annotation's present value (text exactly, after joining whitespace);
  precision over predicted present values, recall over annotated present values, F1.
  The state is also scored (5×5 confusion), so `absent`, `illegible` and `ambiguous`
  are measured, not hidden.
- **Tables**, per column: multiset F1 of the cell values per document (order-free), and
  exact-row F1 (all annotated cells of a row equal).
- **Evidence**: share of correct values whose evidence box overlaps the annotation's
  (IoU ≥ 0.5).
- **Headline**: micro-F1 over header values and table cells, with a 95 % bootstrap
  interval over worlds; strata split, kind, severity and class. `test_unknown` is not
  scored; in-scope documents the classifier flags as out of scope are scored (extraction
  uses their best class), so classification errors count against extraction. Table rows
  that show no cell cannot be found and are not scored.

Model selection uses `validation`; the test splits are run once for the shipped model.

#### 7.5.7 Output record (`extraction.schema.json`)

```text
DocumentExtraction
  schema_version, model_version, source_sha256, class (from classification)
  fields: DocumentFields (§5.1), with evidence
  scores{field path: raw score}       source (einvoice | model | rules)
  review[]: ambiguous and illegible fields, not-applicable values found, low scores
```

#### 7.5.8 Projects and CLI

```text
MusicianTax.Extraction  value parsers, labels, word graph and features, rules (M0),
                        ONNX tagger, decoder, extractor
```

Dependencies: Schema ← Features ← Classification ← Extraction ← Evaluation ← Cli.

```text
mtax extract export <dataset> --ingested <dir> --classifier <dir> --out <dir>
mtax extract file   <file|ingested.json> [--profile <p>] [--model <dir>]
mtax extract eval   <dataset> --ingested <dir> [--split <s>…] [--model <dir>|--rules]
mtax extract check  --model <dir> --features <dir> --expected <file.npy>
```

Training: `dev/training/train_extractor.py` (adds PyTorch, CPU build, to
`dev/training/requirements.txt`).

#### 7.5.9 Phase 4 milestones

1. Extraction schema, value parsers, labels, word graph, `mtax extract export`.
2. M0 rules, decoder, `mtax extract eval` on `validation`.
3. M1 (LightGBM tagger) with the equivalence test.
4. M2 (graph network) with the equivalence test; ship decision on `validation`.
5. Test splits once for the shipped model; model card, progress report, documentation.

### 7.6 Phase 5 — Constraints (detailed)

Date: 2026-12-27. The checks read a `DocumentExtraction` (§7.5.7) and test whether its
amounts and dates agree with each other. Where exactly one combination of the readings
the extractor found satisfies every check, it is chosen; where none does, the conflict is
reported and nothing is changed. No value is ever invented: an amount that could be
computed but is not printed stays `absent` (it is listed as derivable).

#### 7.6.1 Checks (integer minor units)

| Check | Rule | Tolerance |
|---|---|---|
| `net_vat_gross` | net + VAT = gross | 0 |
| `lines_sum` | Σ line totals = net (net pricing) or gross (gross pricing); either is accepted when the pricing mode is unknown. A total below the sum (by at most half) is accepted: a document discount is printed outside the table and is not a field | 1 minor unit per two lines |
| `line_product` | quantity × unit price = line total, per line; a smaller total of the same sign is accepted (line discount, not a field) | 1 minor unit |
| `vat_rate` | euro amounts: VAT = 7 % or 19 % of the net, or the VAT included in the gross at one of these rates; with several VAT groups, at most 19 % (a group may be zero-rated) | 1 minor unit + ½ per line |
| `vat_groups_sum` | Σ group VAT = VAT total; Σ group net = net total | 1 minor unit per group |
| `group_rate` | group net × rate = group VAT | 1 minor unit |
| `statement_balance` | opening + Σ amounts = closing | 0 |
| `period_order` | service period start ≤ end; document date ≤ due date | — |

A check is `satisfied`, `violated`, or `not_checkable` (a value it needs is not present).
The rounding policy of a real document is unknown; the tolerances admit any of the
policies the dataset models (§5.2) and no more.

#### 7.6.2 Choosing readings

The candidates of a header amount or date are the readings in `alternatives` (every
entity of that field's tag that parsed, with its score). The search enumerates the
combinations of the top three readings of each field involved (and "keep as extracted"),
discards those that violate a checkable check, and keeps the combination with the highest
sum of log scores. A reading replaces the extracted value only if (a) every check that was
checkable stays satisfied, (b) at least one check goes from violated to satisfied, and (c)
the combination is unique among those with all checks satisfied. An `ambiguous` field is
resolved if exactly one of its candidates satisfies the checks. Every change is recorded
(field, old value, new value, the checks that decided it). The problem is tiny (a few
fields, three readings each), so an exact enumeration is used instead of a CP-SAT solver
(D23).

#### 7.6.3 Output (`constraints.schema.json`)

```text
ConstraintReport
  schema_version, source_sha256
  checks[]: name, status, fields[], detail (amounts in minor units)
  decisions[]: field, from, to, checks[]
  derivable[]: field, value, formula        (never written into the fields)
  fields: DocumentFields after the decisions
  review[]: violated checks (conflict:<check>)
```

#### 7.6.4 Evaluation (`mtax check eval`)

On `validation` and then once on the test splits, with the shipped extractor:
- field values before and after the checks (precision, recall and F1 of header values,
  §7.5.6): decisions must not lower precision;
- conflicts: documents with a violated check against the annotation's
  `deliberately_inconsistent` documents (precision and recall), and the share of
  consistent documents with a false conflict, split into extraction errors and checks
  that are wrong on correct values (the latter must be zero on annotation fields);
- the checks run on the annotation's own fields: every consistent document must pass.

#### 7.6.5 Projects and CLI

```text
MusicianTax.Constraints   checks, candidate search, derivations, ConstraintChecker
mtax check file <ingested.json|file> [--profile <p>]
mtax check eval <dataset> --ingested <dir> [--split <s>…]
```

#### 7.6.6 Phase 5 milestones

1. Checks and their unit tests; checks on the annotation fields of corpus-v1 (must pass).
2. Candidate search and decisions; `mtax check file`.
3. `mtax check eval` on `validation`; test splits once; progress report and docs.

### 7.7 Phase 6 — Templates (detailed)

Date: 2026-12-27. A template is the house style of one issuer for one layout family
(§6.3). Once the user has corrected one document of a template, later documents of the
same template can be read by position relative to the same labels. Templates never
contain values of the documents they were learned from: only label words and boxes.

#### 7.7.1 Fingerprints and clusters (D24)

- Fingerprint: the hashed distinct words of page 1 with letters and no digits, and a
  64-bit difference hash of an 8 × 9 grid of word area on page 1.
- Similarity: 0.8 × Jaccard of the word sets weighted by log(N/df) (words in one document
  only weigh 0), plus 0.2 × agreement of the layout bits. Document frequencies come from
  the documents being clustered (the user's store).
- Clusters: single-linkage components at threshold 0.55. The weights, the 0.8 and the
  threshold were chosen on `validation` by B-cubed F1 against issuer × family.

#### 7.7.2 Learning a template

For each present header field of the reviewed document, a `FieldRule`:
- `left`: up to three letter words directly before the value in its visual row (§7.5.3),
  at most half a page width away;
- else `above`: a label in one of the four rows above that overlaps the value
  horizontally, with the value's offset from it;
- else `position`: the value's box.

A later review of the same template replaces the rules of the fields it covers and adds
one to the version; the id derives from the first reviewed document.

#### 7.7.3 Applying a template

`Locate` finds each rule's label (exact folded words; the occurrence nearest the learned
position) and takes the words after it (`left`) or at the learned offset (`above`), or the
words in the learned box. `Adjust` gives these words their field's tag before the shared
decoder runs (§7.5.5), so values are parsed exactly as for the model. Policy:
- `resolve` (default): the template's value is used only for a field the model read as
  `ambiguous` or `illegible`;
- `override`: every located value replaces the model's.

The policy was chosen on `validation`: `override` lowered header F1 from 97.75 to 95.04
(repeated labels such as VAT in lines and totals, statement balances that move with the
list length); filling fields the model found absent also added errors.

#### 7.7.4 Evaluation (`mtax template eval`)

Per split, clusters are formed over the split's in-scope documents with words. Reported:
B-cubed precision, recall and F1 against issuer × family for a sweep of thresholds; then,
in every cluster with at least two documents, the first document (by id) plays the
reviewed one (its annotation is the correction) and the others are read with and without
its template: header micro-F1 (§7.5.6), and fields fixed and broken. The threshold and
the policy are frozen from `validation`; the test splits run once.

#### 7.7.5 Projects and CLI

```text
MusicianTax.Templates   Fingerprints, WordWeights, TemplateLearner (Learn, Locate, Adjust, Extract)
mtax template fingerprint <ingested.json>
mtax template eval <dataset> --ingested <dir> [--split <s>…] [--threshold <t>]
```

Storage of templates and their versions belongs to the application store (Phase 9).

### 7.8 Phase 7 — Reconciliation (detailed)

Date: 2026-12-27. Within one archive (one user; one world in the dataset),
reconciliation answers three questions. Which invoices and receipts evidence the same
transaction (a scan of a printed invoice, an invoice and its receipt)? Which statement
lines show the same payment (overlapping or re-scanned statements)? Which payment pays
which transaction? A transaction is booked once, however many documents evidence it
(the evidence-vs-transaction distinction).

#### 7.8.1 Inputs

`Evidence` (document number, date, gross, issuer and recipient name) of every document
classified as invoice or receipt (the gross is net + VAT when only those were read, D38), and `StatementEntry` (booking date, amount,
counterparty, reference) of every line of every bank statement, all taken from the
extracted fields (or from the annotations, to measure reconciliation alone).

#### 7.8.2 Pair models (Fellegi–Sunter)

| Pairs | Blocking | Comparisons (levels) |
|---|---|---|
| evidence ↔ evidence | equal absolute gross, equal number, or equal date | number (equal/differ/na), amount (equal/near ≤ 1 %/differ/currency/na), date (same/≤ 31 days/far/na), issuer name (token Jaccard ≥ 0.5 high/> 0 some/none/na) |
| line ↔ line | different statements, equal absolute amount and booking date (the sign is left out: OCR drops degraded minus signs, D39) | amount, date, counterparty, reference |
| evidence ↔ line | booked 30 days before to 180 days after the document date, and amount within 1 % or the number in the reference or counterparty | amount, days (before/week before/same/≤ 14/≤ 45/≤ 120/later), name (issuer or recipient against counterparty, words with digits left out), reference (contains the number in counterparty + reference; `no` only if the reference holds a digit or a word that is not in the names, D39) |

Weights are log(m/u) with add-one smoothing, counted on the blocked candidate pairs of
`train` with the annotation's fields (`mtax reconcile train`, no Python). On those fields a
copy never differs from its original, so a field misread on a degraded copy would veto the
pair. An evidence field that differs only as OCR misreads differ is therefore set to `na`
(D45): a number or a gross one character off (dropped, added, or a confusable character such
as 0/8, 5/S, 1/I; digits only for amounts) when the other of the two is equal (grosses of one
sign) and the date is the same or the issuer agrees, nothing disagreeing; an issuer name
read differently when number, gross and date are all equal. Consecutive numbers ("786",
"787") and a cancellation under the next number are not excused. A pair is a match
if its summed weight reaches the threshold of its model. Thresholds were chosen on
`validation` (best F1; among ties the one nearest 0): evidence 0, lines −1, payment 0.

#### 7.8.3 Grouping and assignment (D25)

Matched evidence pairs and matched line pairs form connected components: transaction
groups and payment groups. A group pair scores the best evidence ↔ line score among its
members. Group pairs at or above the threshold are assigned one-to-one, best score first
(ties by index). Partial payments (several lines for one transaction) and combined
payments (one line for two transactions) are then matched by unique subset sums among the
parts left over (D28); candidates linked strongly (the name matches, or the reference
holds the number) are tried before weakly linked ones, then by distance in time (D38).
The invoices of a combined transfer may be up to a year older than it (a customer pays an
old open invoice with a new one), against 180 days for every other link; a group's dated
copy speaks for it, an undated one only if no copy is dated, and an undated part has no
window. Combined transfers are searched before instalments, which on a statement without
references could otherwise take one part of a combined transfer (D46).
Last, evidence whose amount cannot be compared with any transfer (no amount read, or a
foreign currency against a euro statement) takes the one unmatched transfer strongly
linked to it inside the window and scored at or above the threshold; with several, or a
transfer two such groups could take, nothing is matched (D39). Statements without a
reference column and without exchange rates leave no other link for such evidence.

#### 7.8.4 Evaluation (`mtax reconcile eval`)

Pairwise precision, recall and F1 for each task, counted over all pairs in each archive
(blocking misses count as missed; an extracted line is aligned with the printed line of
equal amount and date, then equal amount without its sign and equal date, then equal
amount, D39): evidence of one transaction, lines of one payment,
and line pays evidence (truth: the payment's allocations share a transaction with the
document). Also double counting: transactions whose evidence falls into more than one
group, and their gross. Two modes: the annotation's fields (reconciliation alone), and
the shipped classifier and extractor (end to end). Threshold sweeps on candidate pairs
are reported for each model.

#### 7.8.5 Projects and CLI

```text
MusicianTax.Reconciliation   PairModel (Fellegi–Sunter), Reconciler (comparisons, blocking, grouping, assignment)
mtax reconcile train <dataset> --out <dir> [--thresholds e,l,p]
mtax reconcile eval <dataset> [--ingested <dir>] [--split <s>…] [--model <dir>] [--details <jsonl>]
models/reconciler/model.json  the three pair models and thresholds
dev/training/payment_misses.py  missed payment pairs by cause, from two --details files (D39)
```

### 7.9 Phase 8 — Uncertainty (detailed)

Date: 2026-12-27. Everything is fitted once on the `calibration` split for one pair of
classifier and extractor versions, and computed in C# from their outputs.
`models/calibration/model.json` names both versions; evaluation refuses a mismatch.

#### 7.9.1 Conformal prediction sets

For the class, subtype and purpose heads, nonconformity is the best score minus the
true label's score. The set holds every label within the ⌈(n + 1)(1 − α)⌉-th smallest
calibration nonconformity of the best score, for α = 0.1 and α = 0.05. Coverage holds when
calibration and use are exchangeable; unseen layouts break that (§7.9.4).

#### 7.9.2 Field confidence

Isotonic regression (pool-adjacent-violators) maps the raw score of a present header
value to the probability that it is correct. Present values with a calibrated
probability ≥ `accept_threshold` may skip review. The threshold is the lowest value whose
accepted calibration values reach 99 % precision.

#### 7.9.3 Review priority

Risk of a document = 1 − Π calibrated probabilities of its present header values, raised
to 1 by a constraint conflict, an ambiguous or illegible field, an out-of-scope flag or a
class set of more than one label. Documents are reviewed in order of risk. Active
learning uses the same order: the documents reviewed first are also the most informative
corrections for the next training round and for templates (§7.7).

#### 7.9.4 Evaluation (`mtax calibrate eval`)

Coverage and mean set size per head and α. ECE (10 bins) and Brier score of field
confidence, raw and calibrated. The share and precision of auto-accepted values. AUROC
of the risk against "the document has a wrong, missed or spurious header value
(currency excepted)", and the share of such documents caught when reviewing the riskiest
5–50 %. Validation selected the risk signals; test ran once.

#### 7.9.5 Projects and CLI

```text
MusicianTax.Uncertainty   Isotonic, ConformalHead, CalibrationModel, ReviewPriority
mtax calibrate fit <dataset> --ingested <dir> [--out <dir>]
mtax calibrate eval <dataset> --ingested <dir> [--split <s>…]
```

Versioned models with rollback belong to the application (Phase 9): the store records
which model versions produced every value, and a release keeps the previous versions'
files.

### 7.10 Phase 9 — Application (detailed)

Date: 2026-12-27. The application core is a library (`MusicianTax.Archive`) with a CLI
front end. Since 2026-12-28 the desktop application (`MusicianTax.Desktop`, Avalonia) calls
the same `ArchiveService` (D34, §7.10.8).

#### 7.10.1 Flow of one file (`ArchiveService.Add`)

SHA-256 (an equal file is not added twice; the attempt is audited) → copy into
`originals/` → ingest → classify → fingerprint and match a stored template (§7.7, policy
`resolve`) → extract → check (§7.6) → risk (§7.9, with `models/calibration` when its
versions match) → named copy in `named/` → one database row and one audit entry, in one
transaction.

#### 7.10.2 Store

```text
<archive>/archive.db    SQLite: foreign keys on, WAL, PRAGMA user_version = schema version
<archive>/originals/    files as added, named <sha256><ext>; never changed
<archive>/named/        derived copies with readable names (§7.10.3)
<archive>/profile.json  optional user profile (names, IBANs, VAT IDs, tax numbers) for direction
```

Tables: `documents` (one per original; JSON of every stage's versioned record, current
fields, model versions, template id, risk, reviewed), `templates` (id, version, JSON;
every version is kept), `audit_log` (time, document, action, JSON detail). Migrations are
numbered SQL files embedded in the assembly, applied in one transaction each. A
database newer than the program is refused. Every value records the model versions that
produced it, so a model release never silently changes old documents. Rolling back means
pointing the CLI at the previous model directory.

#### 7.10.3 Names of derived copies

`<date>_<kind>_<party>_<gross>-<currency>_<number>.<ext>`, for example
`2026-12-15_Ausgabe_Notenhaus-Lindenberg_273.70-EUR_RE-0042.pdf`. Kind comes from the
direction (Einnahme, Ausgabe) or else the class (Rechnung, Beleg, Kontoauszug, …). Party
is the recipient for income and the issuer otherwise. Missing parts are left out. The
name is sanitized for all three filesystems: Latin letters composed to NFC (macOS hands
out NFD; `string.Normalize` does nothing under invariant globalization, so a table is
used); `< > : " / \ | ? *`, control characters and whitespace become `-`; no trailing dot
or space; reserved device names (CON, PRN, AUX, NUL, COM1–9, LPT1–9) get a `_` prefix; at
most 120 characters. Collisions get `_2`, `_3`, … (case-insensitive). A correction
renames the copy; the original never moves.

#### 7.10.4 Export

CSV (UTF-8 with BOM, RFC 4180 quoting) and XLSX (D26), one row per document: id, date,
kind, class, party, number, net, VAT, gross, currency, file, reviewed, risk. Text cells
beginning with `= + - @`, tab or CR get a leading apostrophe; amounts are numbers.

#### 7.10.5 Corrections

`mtax archive correct <dir> <id> --set field=value …` parses the typed value like a printed
one, searches the page for words that show it (up to six words in a visual row), and
stores the value with that evidence (none if not found). The document becomes reviewed;
its template is learned or updated (§7.7.2, new version). The named copy is renamed.
Every change (before, after, evidence found) goes to the audit log.

Line items (D43): `mtax archive lines <dir> <id> [--edit <n>:<column>=<value>]… [--add
<column>=<value>[;…]]… [--delete <n>]…` and the review page edit, add and delete lines. The
whole new table is saved like a header correction: untouched values keep their evidence,
typed ones are parsed (German amounts, a rate with or without `%`) and searched on the
page; the extraction stays as read; one audit entry lists every added, edited (before and
after) and deleted line. Errors block saving (unparsable values; a VAT rate other than 0,
7 or 19 % on a euro document; an added or edited line without a total). Warnings do not:
quantity × unit price ≠ line total, the lines' sum matches neither net nor gross total, the
VAT the lines carry at their rates ≠ the document's VAT. An optional purpose per line is
stored in `documents.line_purposes_json` (migration 0002; NULL until lines are saved,
reset when a new class reads the lines again).

The business share (D48): `mtax archive correct <dir> <id> --business-share <percent>`
and a field below the header fields of the review page (expense documents of the draft
classes) set the share of business use of an expense used privately too, a whole
percentage from 0 to 100 (empty clears it), stored in `documents.business_share` (migration
0003; NULL: never entered, all counts). It is saved with the other corrections and audited
in the same `corrected` entry (`business_share` before and after); a share on a document
that is not an expense is refused.

The user profile (D44): `mtax archive profile <dir> [--name <n>]… [--iban <i>]… [--vat-id
<v>]… [--tax-number <t>]…` and the desktop *Profile* tab call `ArchiveService.SaveProfile`.
Errors block saving (a name without a letter, an IBAN with wrong check digits, a VAT ID
that is not a country code and 2–12 letters or digits — a German one `DE` and 9 digits
with a valid check digit —, a tax number with anything but digits, spaces, `/` and `-`);
warnings do not (empty profile, no name, an entry twice, a tax number without 10–13
digits). Entries are normalized (NFC, single spaces, IBANs in groups of four, VAT IDs
compact). `profile.json` is replaced by renaming a temporary file; `profile_saved` is
audited with before and after. Every unreviewed, in-scope document is then classified again
with the new profile; where the class stays and subtype, direction or review reasons
change, the classification, direction, risk and named copy are updated and audited
(`profile_applied`); fields and reviewed documents are not touched.

#### 7.10.6 Backup and restore

`backup` writes a zip with a consistent copy of the database (SQLite online backup), the
profile (`profile.json`) and all files. `restore` (D42) first verifies the backup without
changing anything: only `archive.db`, `profile.json`, `originals/*` and `named/*` (else it
is not a backup), a database that passes `PRAGMA integrity_check` and has the archive's
tables, a schema version this program knows (a newer one is refused; an older one is
migrated after unpacking), and every original's SHA-256 against the database. The target
is a new or empty folder, or with `--replace` (desktop: after a confirmation) an archive;
a folder with other files is never used. The backup is unpacked into a hidden staging
folder next to the target, opened, checked again on disk and the restore is written to
its audit log (`restored`, with the backup's file name, the document count, the schema and
the safety copy); then it takes the target's place by renaming. A replaced archive is first
renamed, unchanged, to `<name>.before-restore-<yyyyMMdd-HHmmss>` and renamed back if the
last step fails. The target thus holds the old archive or the complete restored one,
never a part; on any failure the staging folder is deleted. Refusals are a
`BackupException` with a `BackupProblem` the desktop shows in the interface language.

#### 7.10.7 CLI

`mtax archive init | add | list [--by-risk] | show | correct | lines | set-class | export | backup | restore | profile | audit`.

#### 7.10.8 Desktop application

Date: 2026-12-28 (D34). Avalonia with CommunityToolkit.Mvvm; views and view models only,
on `ArchiveService`. Open or create an archive (a folder), import files, a review queue by
risk with the page and its marked values next to the editable fields, the class decision
for documents flagged out of scope, the line items (edit, add, delete, a purpose per
line, warnings when they do not add up; D43), the user profile (D44), payments from reconciliation, the tax draft (reviewed
documents, dated by payments, marked as a draft), the audit log, export, backup and
restore from a backup (§7.10.6; the open archive is closed before it is replaced and
opened again if the restore fails). `mtax-desktop [--models <dir>] [--mapping <file>] [--no-ocr] [<archive>]`.

### 7.11 Phase 10 — Tax drafts (detailed)

Date: 2026-12-27. Drafts only. Nothing here files, signs or submits; ELSTER stays out of
scope. No tax threshold is encoded anywhere.

#### 7.11.1 Mapping

`mappings/de/euer-2026.json` (schema `tax-mapping.schema.json`) maps (direction, purpose)
to neutral positions with German labels, such as `expense.rent` for rehearsal and studio
rental. It is versioned and carries `status` and `reviewed_by`. Shipped status:
**unreviewed**. Positions are not official form lines: the official Anlage EÜR and its
line numbers change by year and cannot be verified offline. A qualified reviewer must
check the mapping and set `status: reviewed`; until then every draft carries a warning
that its totals must not be used.

#### 7.11.2 Draft (`TaxDraftBuilder`, pure)

Per transaction group (§7.8), one document counts (reviewed first, then the first whose
amounts agree with each other: a plausible VAT, and net + VAT = gross when all three were
read; then the first with amounts, then with a date, then by id, so a degraded copy does
not hide or replace a readable original, D38, D45); the others are listed as "same
transaction". Exclusions, each listed with
its reason: neither income nor expense, not reviewed (unless `--include-unreviewed`), no
date, dated outside the tax year, no amount, a foreign currency (no exchange rates
offline), a mixed or unknown purpose (to be split by hand), a business share of 0 % (private,
D48), a purpose without a position,
an invoice with no payment on statements that cover its date through 31 December (D29; a
payment matched on a line whose booking date was not read counts as found, D38). The
date is the payment date where reconciliation found one, else the document date; the
latter documents are listed. Net and VAT are completed from gross where two of three are known; a gross alone
counts with VAT unknown (warning). A VAT that no rate allows (negative, or above 30 % of
the net: the highest EU rate is 27 %) is never counted: the gross (else the net) counts
with VAT unknown, which the same warning flags for review (D45). VAT is summed by side (output, input) and inferred
rate (19 %, 7 %, 0 %, mixed). Amounts are taken as absolute values, so credit notes and
cancellations are not yet subtracted (open).
A document whose line items the user corrected (D43) is split over its lines' purposes
(a line without one takes the document's) and VAT rates: the counted net and VAT are shared
in proportion to the lines (net by the lines' net amounts, VAT by the VAT each line carries
when every line has a rate, whose rates then label the VAT rows), rounded so that the shares
add up to the document's totals. A share without a position (private) is left out with a
warning; lines that match neither total split in proportion with a warning. Extracted lines
that nobody corrected are not used.
An expense with a business share entered by the user (D48) counts only that share of its
net and its VAT (each rounded half away from zero to the cent), before any split by lines,
with the note `business_share:<id>:<percent>`. Below 10 % the purchase cannot be assigned to
the business for VAT (§ 15 Abs. 1 Satz 2 UStG): no input VAT counts and the share of the
gross counts as net (the VAT that cannot be deducted is part of the cost, § 9b Abs. 1 EStG),
rate 0 %. A share of 0 % leaves the document out as private. A share does not give a
`mixed` document a position: its lines still need purposes; without a share a `mixed`
document stays out as before, so a purchase of mixed-use goods is never counted in full or
silently left out, it waits in review for the share.

#### 7.11.3 Evaluation (`mtax tax eval`)

Per archive (world) of a split: a draft from the pipeline (classifier, extractor, checks,
reconciliation of every draft class for grouping and payment dates) against a draft from
the annotations (labels, annotated fields, the generator's transactions and payment
dates), with all documents counted as reviewed. Reported: the relative absolute error of
gross per position, the share of exact position totals, and the relative error of output
and input VAT.

#### 7.11.4 CLI

```text
mtax tax draft <archive> [--mapping <file>] [--include-unreviewed] [--out <draft.json>]
mtax tax eval <dataset> --ingested <dir> [--split <s>…]
```

## 8. Security and privacy

- No logging of document contents or extracted values (as in hajde-ano:
  no logging framework in `src/`, enforced by the offline guard). Errors
  shown to the user name the error type, not document content.
- Resource limits are configurable, with conservative defaults (e.g. 50 MB
  per file, 200 pages, 40 MP per rendered page, 120 s per page).
- Path handling: every output path is resolved and checked to lie under its
  root; filenames are sanitized (Windows reserved names, length, control
  characters, Unicode normalization).
- Real documents are never committed, uploaded or sent to Claude or any other
  service. `.gitignore` excludes the application's data folders.

## 9. Testing strategy

- **Unit:** Money/rounding, checksums (IBAN mod-97, USt-IdNr. ISO 7064),
  PRNG stream independence, homography transforms of boxes, field-state
  serialization, text measurement against Skia.
- **Property (FsCheck):** for any generated transaction the arithmetic
  invariants hold; for any homography, transformed boxes stay consistent
  with transformed quads.
- **Snapshot:** JSON Schemas and fixture annotations, compared with the
  checked-in files.
- **Integration:** generate `fixture` into a temp directory → validate →
  everything passes; generate twice → identical hashes; JSON identical to the
  checked-in fixture.
- **LFS:** test helpers detect pointer files; `check_lfs.py` runs in
  pre-commit and CI (§4.2).
- **Platforms:** every test runs on Linux, Windows and macOS in CI (§4.1).
- **Models (from Phase 3):** Python/ONNX equivalence tests; C# evaluation of
  every shipped model on the held-out splits.

## 10. Decision log (initial entries; later kept in `docs/decisions/`)

| # | Decision | Reason | Reversible? |
|---|---|---|---|
| D1 | C# / .NET 10 for everything that ships | user instruction | — |
| D2 | Windows, Linux and macOS supported equally from the start; native deps must exist for all three | user instruction | — |
| D3 | Python only in `dev/` for training; models released as ONNX (or JSON weights) and evaluated in C# | user instruction; same pattern as hajde-ano | yes |
| D4 | Features computed in C# and exported for training | no difference between training and runtime inputs | yes |
| D5 | SkiaSharp for PDF and raster rendering | one drawing path gives exact boxes for both outputs; MIT; natives on all three systems | yes: draw ops are backend-independent |
| D6 | Own PRNG with hierarchical streams; geometry from font metrics only | reproducible, identical JSON on all platforms; parallel generation | yes |
| D7 | World (musician-year) = generation and split group | closed under statement and combined-payment links | yes |
| D8 | Hold-out pools fixed before generation | leak-free unseen-supplier/template tests with no wasted documents | yes |
| D9 | Field states with five cases; transaction truth ≠ document truth | requirement for absent/illegible/ambiguous/N.A.; honest labels | schema-versioned |
| D10 | PdfPig for verification and extraction; PDFium (bblanchon) for rasterization; no MuPDF | licensing (AGPL avoided); proven in hajde-ano on all three systems | yes |
| D11 | Shipped OCR through ONNX Runtime; Tesseract only as a benchmark | Tesseract cannot be bundled easily on every system and would need a subprocess | revisit after the Phase 2 benchmark |
| D12 | Git LFS for all binaries, with a check script, pointer detection in tests and CI caching | reliable checkouts; the free plan has 1 GB/month of bandwidth | yes |
| D13 | Repository conventions and tooling from hajde-ano | proven setup, consistent across the user's projects | yes |
| D14 | Checksum-valid identifiers, German bank codes from a fictional list, synthetic marker on every document | agreed with the user | yes |
| D15 | Initial corpus 3K training pool (2.4K train / 300 validation / 300 calibration) + 1K test; 80K postponed | user instruction and agreement | yes |

## 11. Open questions and known blockers

- **Q1 — CLAUDE.md.** It still prescribes Python, pyproject, pytest, Ruff and
  mypy, and a "portable Python core". It should be updated to point to this
  design (C# product, three platforms, Python only in `dev/`) so future
  sessions do not follow the old toolchain.
- **Blockers to verify:**
  - reserved German phone number ranges for fiction;
  - the official XRechnung/EN 16931 XSD and Schematron, needed before any
    conformance claim;
  - the FastText German vector license for redistribution;
  - OR-Tools natives on `osx-x64` and `osx-arm64`;
  - whether PaddleOCR models export and run cleanly with ONNX Runtime on all
    three systems;
  - a final license check of every pinned package version.
- **Found while building Phases 4–10 and resolved on 2026-12-27** (TODO.md,
  docs/progress/followups-2026-12-27.md): Unicode normalization (`UnicodeNormalizer`), credit
  notes and cancellations, VAT breakdown labels, the "no VAT" conflict, the template policy
  (`adaptive`, D30), partial payments (D28), foreign currency (D27).
- **Resolved on 2026-12-28** (docs/progress/followups-2026-12-28.md): incoming supplier
  credit notes and the § 4 Nr. 12 exemption for rehearsal-room rent are generated (D32);
  block features raise issuer-name recall on test from 64.6 % to 91.4 % (D33).
- **Resolved on 2026-12-28, S16** (docs/progress/followups-2026-12-28-unseen-layouts.md):
  unseen layouts no longer break the chain. Variety worlds of generator 2.2 and an
  out-of-scope threshold from left-out layout families (D36) raise class accuracy on
  corpus-v4 test to 99.10 % (corpus-v3: 93.93 %), cut compact statements rejected as out of
  scope from 66 % to 6 % and raise payment recall with pipeline fields from 75.4 % to
  84.3 %. The output VAT error falls from 25.5 % to 2.0 %.
- **Resolved on 2026-12-29, S21** (docs/progress/followups-2026-12-29-input-vat.md): the
  input VAT error came mostly from paid invoices left out as unpaid: wrapped statement
  dates, instalments hidden behind a namesake in the subset search, a gross not read, and
  a degraded copy counted instead of its original (D38). Input VAT error on
  `validation_unseen_template` 4.87 → 1.36 %; on corpus-v4 test, re-evaluated, 19.3 → 2.3 %.
- **Resolved on 2026-12-29, S22** (docs/progress/followups-2026-12-29-payments-unseen.md):
  statement lines of unseen layouts are read with repeated booking dates and running
  balances, split name and purpose columns no longer count against a pair, and evidence
  without a comparable amount takes its one linked transfer (D39). Payment pairs found on
  held-out train statement families 83.9 → 90.4 %; on corpus-v4 `test_unseen_template`,
  re-evaluated, reported recall 74.2 → 79.0 % (true pairs 83.1 → 89.0 %).
- **Resolved on 2026-12-29, S23** (docs/progress/followups-2026-12-29-contract-issuer.md):
  the issuer of the held-out contract form was never found because no train layout labels
  its parties; a decoder rule reads the name next to a party label (D40). corpus-v4 test,
  re-evaluated: 0 → 35 of 36 contract forms, issuer name recall 90.63 → 92.73 %.
- **Resolved on 2026-12-29, S24** (docs/progress/followups-2026-12-29-unknown-and-v5.md):
  all lost unknown documents were set lists, which share the work titles of royalty
  statements. A document without any amount is now out of scope (D41), chosen on five
  out-of-scope kinds that generator 2.3 puts into the calibration split: 86.9 → 99.7 % of
  them rejected, in-scope acceptance unchanged. A fresh corpus-v5 (same held-out families,
  all models retrained) tested S21–S24 once: class accuracy 99.32 %, unknowns rejected
  100 % (82.1 % by the similarity alone), extraction F1 97.40, payment F1 with pipeline
  fields 95.76, output / input VAT error 8.7 / 8.4 % on small bases.
- **Open after corpus-v5:**
  - The tax mapping (`mappings/de/euer-2026.json`) needs a qualified reviewer. ECB reference
    rates stand in for the monthly BMF rates that VAT in foreign currency requires (D27).
  - Issuer names in layouts unlike any training layout (a dark sidebar, a signed receipt)
    are still missed (D33); more layout variety in the generator is the remedy. Templates
    recover them after one reviewed document. Names next to a party label are read by a
    decoder rule since S23 (D40); a labelled contract layout for training needs role
    keyword features too (pilot in D40).
  - An out-of-scope document that prints amounts and resembles a business document is
    accepted (D41); the synthetic unknown kinds of test print none. Payment recall on
    unseen layouts with pipeline fields is 83.7 % (`test_unseen_template`, corpus-v5)
    against 95.8 % on known ones. Combined payments there were mostly missed (corpus-v5):
    the older invoice lay outside the window, and on a statement without a reference
    column the newer one was lost with it. Since S34 (D46) all are found with annotation
    fields, but only 45.7 % with pipeline fields (re-evaluated), a gap that no non-test
    split or proxy shows.
  - A draft row whose VAT exceeds its gross (a misread degraded copy) is counted (corpus-v5
    `validation`).
  - Partial and combined payments need a readable name or number on every part (D28).
    A second transfer for evidence already matched (a refund, the refund of an
    overpayment) is not matched.
  - Self-contained packages per RID (§7.10); the desktop application itself is built (D34).
