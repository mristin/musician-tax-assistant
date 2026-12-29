# musician-tax-assistant

Help musicians in Germany fill out tax reports.

Musician Tax Assistant is an offline document-intelligence system for German freelance
musicians. It reads invoices, receipts, bank statements, contracts, royalty statements,
insurance and official letters, extracts what the tax return needs, matches documents
with payments, says how sure it is, and prepares a draft of the EÜR. It runs on Windows,
Linux and macOS (C#, .NET 10, Avalonia), never sends documents anywhere, and uses no LLM.

![The review queue: a synthetic invoice next to its extracted fields; the selected value is marked on the page](docs/images/review.png)

*All screenshots show the real application on synthetic documents (every one carries the
marker "MUSTER · SYNTHETISCH"; people, companies and bank details are fictional). They
are rendered by `dev/screenshots` (see [Screenshots](#screenshots)).*

## What it does

- **Import** PDFs, scans and XRechnung / ZUGFeRD e-invoices into a local archive. Text
  comes from the PDF's text layer, from offline OCR (PaddleOCR through ONNX Runtime) for
  scans, or from the e-invoice's XML.
- **Classify** each document (class, subtype, purpose, income or expense) and flag
  documents that look like no tax document at all.
- **Extract** header fields (numbers, dates, parties, tax IDs, IBANs, totals), line items,
  VAT rows and bank statement lines. Every value has a state (present, absent, ambiguous,
  illegible) and points to the words it came from.
- **Check** amounts against each other (net + VAT = gross, line and VAT sums, a VAT
  amount on a document that says no VAT is charged).
- **Review** the riskiest documents first, ordered by calibrated confidence. A correction
  teaches the layout template of that sender, so the next document from it is read right.
- **Reconcile** documents with the lines of your bank statements, including partial and
  combined payments.
- **Draft** the EÜR positions and output / input VAT from reviewed documents, dated by the
  payments found. Drafts are marked *ENTWURF – nicht zur Abgabe* and are never for filing.
- **Keep** originals unchanged (content-addressed), add copies with readable names, log
  every change, export CSV / XLSX and back up to a verified ZIP.
- **Speak your language**: the interface is in German, English, French, Italian, Spanish,
  Russian, Polish, Chinese, Japanese, Korean, Hindi, Turkish, Bosnian/Croatian/Serbian or
  Arabic (right to left), chosen at the first start and switchable at any time with the
  globe in the toolbar; the tax draft itself stays German, because it follows the German
  forms. Chinese, Japanese, Korean, Hindi and Arabic use the system's fonts: on Linux
  install Noto CJK, Noto Sans Devanagari and Noto Sans Arabic (or DejaVu Sans).

## Status

**First versions of Phases 1–10 and of the desktop application (2026-12-28).**
Self-contained packages for Windows, macOS and Linux are built by the release workflow
([Installation](#installation)); the application also runs from a checkout of the
repository ([Quick start](#quick-start)).

Real tax documents cannot be shared, so the models are trained and evaluated on synthetic
documents only: corpus-v4, 7,180 documents in 186 fictional musician-years. The numbers
below are on that data and are an upper bound for real documents
([docs/progress/followups-2026-12-28-unseen-layouts.md](docs/progress/followups-2026-12-28-unseen-layouts.md),
[EVALUATION.md](EVALUATION.md)). The test splits include layouts the models never saw.
Test numbers marked "re-evaluated" were measured after a later fix on a test split that had
already been used ([docs/progress/followups-2026-12-29-input-vat.md](docs/progress/followups-2026-12-29-input-vat.md),
[docs/progress/followups-2026-12-29-payments-unseen.md](docs/progress/followups-2026-12-29-payments-unseen.md),
[docs/progress/followups-2026-12-29-contract-issuer.md](docs/progress/followups-2026-12-29-contract-issuer.md)).

| Measure (corpus-v4) | Validation | Test |
|---|---:|---:|
| Extraction, all values, F1 | 97.48 (unseen template: 97.63) | 96.33 [95.47, 97.10] (re-evaluated: 96.44) |
| Issuer name recall | 99.08 % (unseen template) | 90.63 % (re-evaluated: 92.73 %) |
| Classification, class accuracy (closed set) | 100 % (unseen template: 100 %) | 99.10 % |
| Out of scope: unknown documents rejected | — | 81.4 % |
| Payments matched, F1 (fields from the pipeline) | 96.40 (unseen template: 97.29) | 91.29 (re-evaluated: 93.27) |
| Tax draft: output VAT, relative error | 0.0 % (unseen template: 0.0 %) | 2.0 % (re-evaluated: 0.7 %) |
| Tax draft: input VAT, relative error | 1.1 % (unseen template: 1.4 %) | 19.4 % (re-evaluated: 2.3 %) |

Known weak points, all on test: payment recall falls to 79 % on layouts the extractor has
not seen (93 % on known ones; re-evaluated); on an unseen contract form the service date
is not found (the issuer now is, by a rule for labelled names); about one in five unknown
documents (flyers, letters) is not rejected as out of scope and goes to review as a
business document. The tax mapping is unreviewed: no draft total may be used
until a qualified person has reviewed it.

## Screenshots

| | |
|---|---|
| ![Riskiest document first: an ambiguous date and the reasons for review](docs/images/review-risky.png) | ![Documents matched with bank statement lines](docs/images/payments.png) |
| **Review.** The riskiest document: its dates have two readings each; the reasons for review are listed above the fields. | **Payments.** Documents matched with statement lines; documents without a payment and transfers without a document. |
| ![The tax draft, marked as a draft not for filing](docs/images/tax-draft.png) | ![The audit log](docs/images/audit-log.png) |
| **Tax draft.** EÜR positions and VAT from reviewed documents, with what was left out and why. | **Audit log.** Every import, class decision and correction. |

The same in German (*Deutsch*), and the language chooser of the first start:

| | |
|---|---|
| ![The review queue in German](docs/images/review-de.png) | ![The tax draft with the German interface](docs/images/tax-draft-de.png) |
| ![Choosing the language at the first start](docs/images/language.png) | |

`dotnet run --project dev/screenshots -- --out docs/images` renders them again: it imports
fixture documents of one fictional musician into a fresh archive, takes the class
decisions a user would take, confirms most documents, and captures the window headless
(Avalonia.Headless and Skia). OCR of the one scanned document takes about half a minute.
`--language de --shots review,tax-draft` renders the German ones (`*-de.png`).

## How it works

![Pipeline: files, ingest, classify, extract, check, reconcile, review, tax draft](docs/images/pipeline.svg)

The libraries hold all the logic; the desktop application and the CLI `mtax` are thin
front ends on the same `ArchiveService`. Training and evaluation run through the CLI and
the Python scripts in `dev/`; nothing of that is needed to use the application.

![Projects and their dependencies](docs/images/architecture.svg)

Everything stays on your computer. A static check (`dev/continuous_integration/check_offline.py`)
fails the build if the shipped code uses network, telemetry, logging or process APIs, and
Avalonia's build telemetry is switched off. The one network access is the opt-in
`mtax fx fetch`, which downloads ECB exchange rates and sends nothing.

![Data flow: documents, the application and the archive stay on your computer](docs/images/data-flow.svg)

The diagrams are SVG files in `docs/images/`; edit them directly.

## Installation

1. Download the package for your system from the
   [releases](https://github.com/mristin/musician-tax-assistant/releases):
   * Windows: `MusicianTaxAssistant-<version>-win-x64.zip` (or `win-arm64`).
     Unzip and run `MusicianTaxAssistant\mtax-desktop.exe`.
   * macOS: `MusicianTaxAssistant-<version>-osx-arm64.zip` (Apple Silicon) or `osx-x64`
     (Intel). Unzip and move `Musician Tax Assistant.app` to *Applications*. macOS 12 or
     newer is required.
   * Linux: `MusicianTaxAssistant-<version>-linux-x64.tar.gz`. Extract and run
     `MusicianTaxAssistant/mtax-desktop`. To get the application with its icon in the
     menu, run `MusicianTaxAssistant/install-desktop-entry.sh` once (it writes only to
     your home directory; `--uninstall` removes the entry again).
2. The command line `mtax` is in the same folder (on macOS in
   `Musician Tax Assistant.app/Contents/MacOS/mtax`); `mtax --version` shows the version
   and the models it uses.

The packages are self-contained and include the models, the tax mapping and the fonts:
you do **not** need .NET, Python or any download, and nothing is sent anywhere. Only the
macOS packages attached by the release workflow are signed and notarized; the Windows
executables are not signed, so SmartScreen may ask once before starting them.

## Quick start

You need the .NET 10 SDK and Git LFS (models, fonts and fixture PDFs are in LFS):

```sh
git lfs install && git lfs pull
dotnet test MusicianTax.slnx
```

### Desktop application

```sh
dotnet run --project src/MusicianTax.Desktop -c Release
```

Choose *Open or create archive…* and pick an empty folder (a new archive) or an existing
archive, then *Import documents…*. To tell income from expenses, put a `profile.json` with
your names, IBANs and tax IDs into the archive folder (schema
`schemas/profile.schema.json`). The application finds `models/` and
`mappings/de/euer-2026.json` next to itself (a package; in a macOS bundle under
`Contents/Resources`) or above its own folder or the working directory. Options:

```text
mtax-desktop [--models <dir>] [--mapping <file>] [--no-ocr] [<archive folder>]
mtax-desktop --self-test    check models, catalogues and native libraries, no window
```

Try it on the synthetic fixture: import the PDFs and the XML in
`tests/fixtures/synthetic/pdf` and `tests/fixtures/synthetic/xml`. Scanned pages go
through OCR, about 15–20 s per A4 page on one core.

### Command line

```sh
alias mtax='dotnet run --project src/MusicianTax.Cli -c Release --'
mtax archive init ~/Steuer/Archiv-2026
mtax archive add ~/Steuer/Archiv-2026 tests/fixtures/synthetic/pdf/*.pdf
mtax archive list ~/Steuer/Archiv-2026 --by-risk
mtax archive correct ~/Steuer/Archiv-2026 3 --set gross_total="105,00 €"
mtax archive set-class ~/Steuer/Archiv-2026 7 bank_statement
mtax archive export ~/Steuer/Archiv-2026 documents.xlsx
mtax archive backup ~/Steuer/Archiv-2026 backup.zip
mtax tax draft ~/Steuer/Archiv-2026 --reconcile
```

The synthetic data generator:

```sh
mtax synth generate --config configs/synthesis/smoke.json --out artifacts/datasets/smoke
mtax synth validate artifacts/datasets/smoke
mtax synth report artifacts/datasets/smoke
```

`mtax` without arguments lists every command (ingestion, training, evaluation).

## Documentation

- [DESIGN.md](DESIGN.md): the plan and its decisions; later decisions in
  [docs/decisions/](docs/decisions/README.md)
- [ARCHITECTURE.md](ARCHITECTURE.md): the code as built
- [DATASET.md](DATASET.md): the dataset format and the synthetic corpora
- [EVALUATION.md](EVALUATION.md): how models are evaluated
- [TAX-REPORT.md](TAX-REPORT.md): research notes on taxes for musicians in Germany (not
  tax advice; items are marked verified, secondary or unverified)
- [docs/research/german-musician-paperwork.md](docs/research/german-musician-paperwork.md):
  what real paperwork looks like, as the generator follows it
- [CONTRIBUTING.md](CONTRIBUTING.md): setup, checks, training
- [TODO.md](TODO.md) and [docs/progress/](docs/progress/): progress reports, phase by phase

## License

MIT (see [LICENSE](LICENSE)); bundled fonts, models and dependencies: see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
