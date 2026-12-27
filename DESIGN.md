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
configs/synthesis/           # fixture.json, smoke.json, corpus-v1.json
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
  PDF and PNG bytes are identical on the same platform with the same pinned
  Skia build. Across platforms, small anti-aliasing differences in rasters
  are allowed. Raster-derived values, such as visibility after degradation,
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
| Invoice (incoming/outgoing), credit note, cancellation | shop invoice, repair invoice, fee invoice by the musician, Gutschrift, Storno | net pricing, multiple VAT groups, discounts, multi-page |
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
that produced the checked-in copy (Linux).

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
   training for the reject class (configurable; default 0 for strict OOD).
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
- **Phase 3 – Classification:** TF-IDF n-grams (vocabulary and features in
  C#) + linear SVM baseline first. Then FastText features, spatial and
  structural features, MobileNetV3/ResNet-18 thumbnails via ONNX Runtime, and
  LightGBM fusion, all trained in `dev/` and exported to ONNX. Document type,
  direction, purpose, payment status and tax treatment are separate heads.
  Tax treatment stays rule-driven and reviewed. Unknown detection.
- **Phase 4 – Extraction:** regex/checksum and spatial key-value baselines in
  C#, a CRF baseline, then a GAT/relational GNN on a sparse k-NN / row-column
  graph with node and edge heads (graph built in C#, trained in `dev/`,
  exported to ONNX). Candidates come with scores and evidence.
- **Phase 5 – Constraints:** CP-SAT over integer minor units (OR-Tools, once
  its macOS natives are verified; otherwise a small custom solver).
  Abstention and explicit conflicts; decisions are recorded.
- **Phase 6 – Templates:** layout fingerprints, MinHash, perceptual hashes,
  HDBSCAN, versioned templates learned from reviewed corrections.
- **Phase 7 – Reconciliation:** blocking, Fellegi–Sunter or supervised pair
  scores, assignment and min-cost flow, and an evidence-vs-transaction
  distinction against double counting.
- **Phase 8 – Uncertainty:** calibration and split conformal sets on the
  calibration split (computed in C# from ONNX outputs); review
  prioritization; active learning; versioned models with rollback.
- **Phase 9 – Application:** SQLite store with migrations and an audit log,
  CLI, then an Avalonia UI. Filenames like
  `2026-12-15_Ausgabe_<Supplier>_273.70-EUR_RE-0042.pdf`, sanitized for all
  three filesystems (Windows reserved names and characters, length limits,
  Unicode normalization on macOS), collision-safe, created as derived copies.
  CSV/XLSX export with formula-injection protection. Backup and restore.
  Self-contained packages for every RID, as in hajde-ano.
- **Phase 10 – Tax drafts:** a versioned, independently reviewed mapping to
  tax-year EÜR/VAT fields. No unverified thresholds. Drafts only; ELSTER is
  out of scope.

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
