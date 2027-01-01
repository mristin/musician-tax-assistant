# Contributing

## Setup

1. Install the .NET 10 SDK (see `global.json`) and Git LFS.
2. Clone, then fetch the binaries (fonts, fixture PDFs, OCR models) from LFS:

   ```sh
   git lfs install
   git lfs pull
   ```

   Tests that load fonts or fixture PDFs fail with "run `git lfs install && git lfs pull`"
   if a file is still an LFS pointer.
3. Restore the tools: `dotnet tool restore` (CSharpier).

Python is needed only for the convenience scripts in `dev/`
(`python3 -m pip install -r dev/requirements.txt`). `dotnet build` and `dotnet test`
work without it.

## Build, test, run

```sh
dotnet build MusicianTax.slnx -warnaserror
dotnet test MusicianTax.slnx
dotnet run --project src/MusicianTax.Cli -- synth generate --config configs/synthesis/smoke.json --out artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth validate artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth report artifacts/datasets/smoke
```

or `python3 dev/build.py build|test|cli|desktop -- …`, which turns telemetry off (the .NET
SDK's and Avalonia's build statistics).

Before a commit, run all checks (CSharpier, analyzers, black, ruff, mypy, the offline
guard, the LFS check and the tests):

```sh
python3 dev/continuous_integration/precommit.py           # check
python3 dev/continuous_integration/precommit.py --overwrite  # also reformat
```

## Rules

- No network, telemetry, logging or process APIs in `src/`, and no non-deterministic
  APIs (`System.Random`, `DateTime.Now`, `Guid.NewGuid`) outside the allow-list:
  `dev/continuous_integration/check_offline.py` enforces this.
- Real documents are never committed, uploaded or sent anywhere. Only synthetic data
  goes into the repository.
- Binaries go into Git LFS (`.gitattributes`); `check_lfs.py` enforces this.
  Generated datasets stay in `artifacts/` (ignored).

## Desktop application and screenshots

```sh
dotnet run --project src/MusicianTax.Desktop -c Release -- [--models <dir>] [--mapping <file>] [--no-ocr] [<archive>]
dotnet test tests/MusicianTax.Desktop.Tests                  # view models and window, headless
dotnet run --project dev/screenshots -- --out docs/images     # README screenshots
dotnet run --project dev/screenshots -- --language de --shots review,tax-draft   # German ones (*-de.png)
```

`MusicianTax.Desktop` holds views and view models only; logic both front ends need belongs
in the libraries (D34). The tests and the screenshot tool render the real window with
Avalonia.Headless and Skia. The screenshots import fixture documents of one fictional
musician into a fresh archive under the system temp folder (only its name, `Archiv-2026`,
shows in the window); regenerate them after a visible change of the UI or of the models.
The screenshot tool uses its own settings file in the temp folder (`--settings <file>` does
the same for the application), never the user's `settings.json`; it renders the first-start
language chooser as `language.png`.
PNGs go to Git LFS (`.gitattributes`). The diagrams in `docs/images/*.svg` are edited by hand.

## Packages and releases

```sh
python3 dev/publish.py --self-test                            # this machine, e.g. linux-x64
python3 dev/publish.py --rid win-x64 osx-arm64 --version 0.2.0  # cross-publish, no self-test
dotnet run --project dev/icon -- <dir> [--package]            # icons (SVG, PNG, ICO; ICNS and hicolor PNGs with --package)
```

`dev/publish.py` publishes `mtax-desktop` and `mtax` self-contained into one folder per
runtime identifier and packages it with `models/`, `mappings/`, the fonts and the notices
(D37): `artifacts/MusicianTaxAssistant-<version>-<rid>.zip` for Windows and macOS (an
`.app` bundle, models in `Contents/Resources`), `.tar.gz` with `install-desktop-entry.sh`
(`dev/packaging/linux/`) for Linux. The icons are rendered by `dev/icon --package` at
packaging time. Git LFS must be pulled: the script refuses LFS pointers. With
`--self-test`, the package for this machine is started headless from a folder outside the
checkout before it is archived (`mtax-desktop --self-test`, `mtax --version`,
`mtax classify file` on a fixture PDF); both executables must use the package's own
models. A macOS bundle built on Linux is unsigned; on macOS it is signed ad hoc (or with
`MACOS_SIGN_IDENTITY`).

To release:

1. Set the version in `Directory.Build.props` and make sure CI is green on `main` (CI runs
   the publish self-test on Linux, Windows and macOS).
2. Publish a GitHub release with a tag such as `v0.2.0`. `.github/workflows/release.yml`
   then packages linux-x64 (ubuntu-latest), win-x64 and win-arm64 (windows-latest),
   osx-arm64 and osx-x64 (macos-15-intel; only osx-x64 is self-tested there), runs the
   tests and attaches the packages to the release.
3. The job `notarize` signs the macOS apps with the Developer ID, notarizes and staples
   them and replaces the macOS zips of the release. It needs the repository secrets
   `MACOS_CERTIFICATE_P12_BASE64`, `MACOS_CERTIFICATE_PASSWORD`, `APPLE_API_KEY_P8_BASE64`,
   `APPLE_API_KEY_ID` and `APPLE_API_ISSUER_ID`; without them it is skipped with a warning
   and the macOS zips stay unsigned.

The workflow can also be started by hand: without a tag it only tries out the packaging
and uploads the packages as workflow artifacts; with the tag of an existing release it
attaches them to that release.

## Interface languages and translations

The desktop application's texts live in one JSON file per language,
`src/MusicianTax.Desktop/Localization/Languages/<code>.json` (D35). English (`en.json`) is
the source and the fallback; German (`de.json`) is complete. `dotnet test
tests/MusicianTax.Desktop.Tests` checks every file: all keys present and no unknown ones,
the same placeholders as English, every plural form the language needs, and that every
key is used in the code.

**Add a string.** Add a property to `Localization/Texts.cs` (a `string`, or a
`PluralText` for a text that contains a count), with the English text as its summary; add
the key to every language file (English and German at least, the tests name the others
that lack it); use it as `T.Key` in a view model (`F(T.Key, args)` for placeholders,
`P(T.Key, count, args)` for plural texts) or as `{l:Tr Key}` in AXAML.

**Add a language.** Copy `en.json` to `<code>.json` (ISO 639-1 code; `hbs` for
Bosnian/Croatian/Serbian, `zh` for Simplified Chinese), fill in the `language` block and
translate the `texts`. The file is embedded and offered automatically; add the code to
`UiLanguages.Order` for its place in the lists and, if its plural rule is not English's,
to `PluralRules` (French, Hindi, Chinese, Japanese, Korean, Russian, Polish,
Bosnian/Croatian/Serbian and Arabic are there already). If Windows reports the language with a
primary language ID not yet in `SystemLanguage`, add it there. A right-to-left language
sets `"direction": "rtl"` in its `language` block (see below); nothing else in the code
changes.

### Translator guide

File format (UTF-8, two-space indentation, keys in the order of `en.json`):

```json
{
  "language": {
    "code": "fr",
    "name": "Français",
    "decimal_separator": ",",
    "group_separator": " ",
    "date": "dd/MM/yyyy",
    "months": ["janv.", "févr.", "mars", "avr.", "mai", "juin", "juil.", "août", "sept.", "oct.", "nov.", "déc."],
    "money_eur": "{0} €",
    "money_other": "{0} {1}",
    "percent": "{0} %"
  },
  "texts": {
    "OfflineBadge": "hors ligne · local",
    "DocumentCount": { "one": "{0} justificatif", "other": "{0} justificatifs" }
  }
}
```

- `language.name` is the language's own name as it appears in the language list
  (Deutsch, English, Français, Italiano, Español, Русский, Polski, 中文, 日本語, 한국어,
  हिन्दी, Türkçe, Bosanski/Hrvatski/Srpski, العربية).
- `direction` is optional: `ltr` (the default) or `rtl` (Arabic). A right-to-left language
  mirrors the window and the first-start chooser, switching live with the language. The
  German document values stay left to right (the review fields, the German tax-draft
  table, the audit details, the logo), numbers, amounts, percentages and dates are
  left-to-right isolates (U+2066 … U+2069), and every value inserted into a `{0}` is a
  first-strong isolate (U+2068 … U+2069), so a Latin name, a path or a minus sign cannot
  reorder the sentence. Write Latin parts that start or end with a neutral character
  (`#{0}`, `--models <dir>`) inside `\u2066 … \u2069` in the file. Use Western digits
  0–9 (`Display` writes no other digits) and the language's own punctuation (Arabic
  `،` `؛`).
- `date` uses `yyyy`, `MMM` (from `months`, twelve entries), `MM`, `M`, `dd`, `d`; every
  other character is printed as is (`yyyy年M月d日` works). `money_eur` gets the number as
  `{0}`; `money_other` the number as `{0}` and the currency code as `{1}`; `percent` the
  number as `{0}`. A minus sign is put in front of the whole amount.
- **Placeholders** `{0}`, `{1}`, … must stay, each exactly once per text, in any order the
  sentence needs. Do not add new ones. Keep `#{0}` (a document number) and `--models
  <dir>` as they are (`<dir>` may be translated).
- **Plurals.** A text that is an object has one form per plural category of the language:
  `one`/`other` (German, English, Italian, Spanish, Turkish; French and Hindi use `one` for
  0 and 1), only `other` (Chinese, Japanese, Korean), `one`/`few`/`many` (Russian, Polish)
  or `one`/`few`/`other` (Bosnian/Croatian/Serbian), or all six `zero`/`one`/`two`/`few`/
  `many`/`other` (Arabic: 0; 1; 2; 3–10, 103–110 …; 11–99, 111–199 …; 100–102, 1000 …).
  `{0}` is the count; a form may leave
  it out (“one document”) but `other` must keep every placeholder of the English text. For
  a plain text with a number, prefer a wording that needs no plural (“Fehlgeschlagen: 3”).
  The counts in `Imported`, `DraftCountsReviewed` and `DraftCountsUnreviewed` are such bare
  numbers: write them as “Label: {0}”, never with a noun or participle that must agree.
- **Field names in reasons.** In `Reason…` texts `{0}` is a field name (“Gross total”,
  “Document date”) of unknown grammatical gender, in rare cases an untranslated internal
  key; `ExcludedNoPosition` gets a purpose name (`Purpose…`, “performance fees (Gagen)”).
  Use the “Label: {0}” form (“Unsicher: {0}”, “{0}: unleserlich”) and no adjective,
  participle or pronoun that agrees with `{0}`.
- Keep texts about as short as the English; buttons and tabs have little room. Use the
  formal address where the language has one (German *Sie*, French *vous*, Russian *вы*).
  Keep the ellipsis `…` on buttons that open a dialog and the typographic characters
  (`–`, `·`, `≠`, `×`).
- Texts are plain text: no Markdown, no HTML.

Glossary (terms of German tax law stay German and may get a short explanation in
parentheses the first time in a text; do not translate them as if a foreign concept were
the same):

| Term | Rule |
|---|---|
| EÜR (Einnahmenüberschussrechnung) | stays German; e.g. “EÜR (cash-basis profit statement)” |
| USt (Umsatzsteuer), Vorsteuer | translate as VAT / input VAT where the English says VAT; keep the German abbreviation in the tax-draft table, which is not translated |
| Kleinunternehmer, § 19 UStG | keep the legal reference; “small business (§ 19 UStG)” |
| § 4 Nr. 12/20/21 UStG | keep the references as they are |
| USt-IdNr., Steuernummer, IBAN | translate “VAT ID”, “tax number”; IBAN stays |
| ENTWURF – nicht zur Abgabe | stays German in the draft; the interface's own *not for filing* text (`DraftNotForFiling`) is translated |
| Finanzamt | “tax office” in the language, may add (Finanzamt) |
| XRechnung, ZUGFeRD, e-invoice | names stay; “e-invoice” is translated |
| Musician Tax Assistant | the product name is never translated |
| archive | the folder of the user's documents, not a ZIP |
| review, reviewed | checked and confirmed by the user |
| out of scope | “no tax document” |
| Gutschrift (`SubtypeCreditNote`) | the self-billing statement of § 14 Abs. 2 UStG: the customer (agency, platform) bills the user's service, the user receives money. Say “statement/invoice drawn up by the customer” or the EU term for self-billing, may add (Gutschrift); avoid verbs that read as the customer billing the user (ru *выставленный*) and words for “recipient” that the file uses for the invoice addressee (tr *alıcı*). Never the language's word for a corrective credit note (credit note, avoir, nota di credito, nota de crédito, кредит-нота, alacak dekontu …) |
| supplier credit note (`SubtypeCreditNoteIncoming`) | a supplier's correction that reduces an expense: here the usual word for a corrective credit note is right |
| tax mapping ≠ match | *mapping* (`DraftMapping`, `DraftNoMapping`, `WarningMappingUnreviewed`) is the table from purposes to EÜR lines; *match* (`PaymentsMatch`, `MatchAgain`, `PaymentsSummary` …) is a document linked to a payment on a bank statement. Use two clearly different words (de EÜR-Schema / Zuordnung, fr correspondance / rapprochement, ru схема соответствия / сопоставление, tr EÜR satır tablosu / eşleştirme) |
| EÜR line (`ExcludedNoPosition`) | a line (Zeile) of the EÜR form, not a line item of an invoice |
| OCR, PDF, XML, CSV, XLSX, ZIP | stay as they are |
| AI | stays, or the language's usual abbreviation (KI, IA, ИИ, 人工智能 …); one form per file |

**German terms in brackets.** The user's documents and the Finanzamt use German terms, so
every non-German file (English included) puts the German term in brackets after the
translated one, in exactly this spelling: “Tax number (Steuernummer)”. Once per text, at
the first occurrence; not where a text already contains the term; no brackets on buttons
and tabs (the German term goes into the tooltip if needed). Chinese and Japanese use
full-width brackets（…）; the German inside stays unchanged. Arabic keeps the German term in
Latin script inside ordinary brackets (the bidirectional algorithm mirrors them).

**Fonts.** No font is bundled for the interface scripts beyond Inter (Latin, Cyrillic):
Avalonia takes missing characters from a system font. Windows and macOS have them; on
Linux install Noto CJK (Chinese, Japanese, Korean), Noto Sans Devanagari (Hindi) and Noto
Sans Arabic or Noto Naskh Arabic (Arabic; DejaVu Sans also covers it), e.g. `fonts-noto-cjk
fonts-noto-core` on Debian and Ubuntu.

**Length and layout.** Translations may be much longer than English, and the window is laid
out for it: the toolbar actions and the review buttons wrap to a second row, the class
drop-down takes the pane's width and wraps a long class name, labels, hints and warnings
wrap, and texts that must stay on one line in a fixed column (names, file names, the queue
rows, the tax-draft lines, the archive name, the status line) end in an ellipsis and show in
full in a tooltip. Keep button and tab texts to a word or two, but do not shorten a text or
drop its German term in brackets only to make it fit: `ClippedTextTests` (in `dotnet test
tests/MusicianTax.Desktop.Tests`) lays out every page, every fixture document, the
first-start chooser and the opened drop-downs in every language at the default (1440×900)
and the smallest (1000×640) window size and fails if a text is cut off without an ellipsis
and a tooltip; then the layout needs a change. `MTAX_CLIP_REPORT=<file>` lists every
finding, the shortened texts included, and `MTAX_CLIP_SHOTS=<folder>` (with
`MTAX_CLIP_SHOT_LANGUAGES=it,ar`) saves the pages and the opened drop-downs as images.

| Key | German term in brackets |
|---|---|
| `FieldIssuerVatId` | USt‑IdNr. (with U+2011 NON-BREAKING HYPHEN, so that narrow labels do not wrap after “USt”; Inter has the glyph) |
| `FieldIssuerTaxNumber` | Steuernummer |
| `FieldVatTotal` | USt |
| `FieldPaymentReference` | Verwendungszweck |
| `ClassInvoice`, `ClassReceipt`, `ClassBankStatement` | Rechnung, Quittung, Kontoauszug |
| `ClassRoyaltyStatement`, `ClassAdministrative` | Tantiemenabrechnung, Behördenschreiben |
| `SubtypeInvoiceIncoming`, `SubtypeInvoiceOutgoing` | Eingangsrechnung, Ausgangsrechnung |
| `SubtypeCreditNote` | Gutschrift (the self-billing statement) |
| `SubtypeCreditNoteIncoming` | Rechnungskorrektur |
| `SubtypeCancellation` | Stornorechnung |
| `SubtypeTillReceipt`, `SubtypeAccountStatement` | Kassenbon, Kontoauszug |
| `SubtypeContributionNotice`, `SubtypePremiumNotice` | Beitragsbescheid, Beitragsrechnung |
| `SubtypeDistributionStatement`, `SubtypePolicySchedule` | Ausschüttungsabrechnung, Versicherungsschein |
| `DirectionIncome`, `DirectionExpense` | Einnahme, Ausgabe |
| `PurposeTravel`, `PurposeAccommodation` | Fahrtkosten, Übernachtungskosten |
| `PurposeTeachingIncome`, `PurposePerformanceFee` | Unterrichtshonorare, Gagen |
| `PurposeRoyalties` | Lizenz- und Urheberrechtsvergütungen (as in the EÜR mapping) |
| `PurposeBookingCommission`, `PurposeSubcontractor` | Vermittlungsprovision, Fremdleistungen |
| `PurposeSocialInsurance`, `PurposeTaxOffice` | Sozialversicherung, Finanzamt |
| `VatSmallBusinessNoVat` | (Kleinunternehmer, § 19 UStG) |
| `VatReverseCharge` | (§ 13b UStG), inside an existing bracket if there is one |
| `VatInsuranceTax` | Versicherungsteuer |
| `DraftNotForFiling` | Finanzamt |
| `DraftMapping` | Steuerberater/in |
| EÜR, § … UStG | are German already |

## Ingestion and OCR

```sh
dotnet run --project src/MusicianTax.Cli -c Release -- ingest file some.pdf --out some.json
dotnet run --project src/MusicianTax.Cli -c Release -- ingest eval artifacts/datasets/corpus-v1 --split validation
```

The OCR models in `models/ppocr-v5-latin/` come from Git LFS. `python3 dev/fetch_models.py`
downloads them again from their source with pinned SHA-256 hashes (and `ppocr-v6-small`,
`tessdata-best` for benchmarks). Evaluate settings on `validation`; the test splits are
for the final numbers of a model version only (EVALUATION.md).

The Tesseract reference (needs a system `tesseract` 5):

```sh
python3 dev/fetch_models.py tessdata-best
mtax ingest pages artifacts/datasets/corpus-v1 --split test_iid --out artifacts/pages/test_iid
python3 dev/ocr_benchmark/run_tesseract.py artifacts/pages/test_iid artifacts/pred/tesseract
mtax ingest eval artifacts/datasets/corpus-v1 --split test_iid --kind raster,mixed \
  --predictions artifacts/pred/tesseract --engine tesseract
```

## Changing the generator

Generation is deterministic: the same configuration gives the same bytes. After an
intended change to the output, refresh the checked-in fixture and the schemas:

```sh
dotnet run --project src/MusicianTax.Cli -- synth fixtures --out tests/fixtures/synthetic
MTAX_UPDATE_SNAPSHOTS=1 dotnet test tests/MusicianTax.UnitTests --filter SchemaSnapshotTests
```

and bump `SynthesisConfig.GeneratorVersion` if datasets made before are no longer
reproducible. To add a character the generator draws, extend `UNICODES` in
`dev/subset_fonts.py` and regenerate the font subsets (see `assets/fonts/README.md`).

Whole-corpus configurations live in `configs/synthesis/`. `corpus-v5.json` (generator 2.3)
is the current one. Its distributions follow `docs/research/german-musician-paperwork.md`
(corpus-v2), with the split `validation_unseen_template` (D30), plus supplier credit notes
and VAT-exempt rehearsal-room rent, both oversampled on purpose (D32), extra training
"variety worlds" in five train-only layout families (D36), and out-of-scope documents of
five kinds that `test_unknown` never uses in the calibration split, for choosing the
out-of-scope rule (D41). The test splits of corpus-v2 to corpus-v5 have been used; a model
change measured on test needs a new corpus, or its results must be reported as
re-evaluated. corpus-v2 to corpus-v5 are checked in under `datasets/` (Git LFS, not
fetched by default; see DATASET.md, "Corpora in Git"). A new corpus goes there too, once its
results are reported.

## Unicode tables

The product runs with `InvariantGlobalization`, so `string.Normalize` does nothing. Text is
normalized by `UnicodeNormalizer`. Its data is generated from Python's `unicodedata`:

```sh
python3 dev/generate_unicode_tables.py          # rewrite src/MusicianTax.Schema/UnicodeData.g.cs
python3 dev/generate_unicode_tables.py --check  # fail if it is out of date
```

The Python version decides the Unicode version (the generated file names it). Regenerate
only on purpose: changed tables change features, so every model must be retrained.

## Exchange rates

`mtax fx fetch` is the only command that uses the network (D27). It is never run
implicitly:

```sh
mtax fx fetch --out ~/.mtax/rates.json --period 90d   # today | 90d | all; merges into the file
mtax fx show ~/.mtax/rates.json --currency USD --date 2026-12-24 --amount 99.00
mtax tax draft ... --rates ~/.mtax/rates.json
```

Synthetic datasets carry their own fictional rates (`exchange_rates.json`).

## Training (from Phase 3)

Training dependencies are pinned in `dev/training/requirements.txt` and installed
separately (they are large and not needed for building or testing):

```sh
python3 -m venv .venv
.venv/bin/pip install -r dev/requirements.txt -r dev/training/requirements.txt
```

The classifier is trained on features computed in C# from ingested documents:

```sh
mtax ingest batch artifacts/datasets/corpus-v5 --out artifacts/ingested/corpus-v5   # OCR: 2–4 h
mtax features export artifacts/datasets/corpus-v5 --ingested artifacts/ingested/corpus-v5 \
  --out artifacts/features/corpus-v5
.venv/bin/python dev/training/train_classifier.py --features artifacts/features/corpus-v5 \
  --out models/doc-classifier --fusion
mtax classify eval artifacts/datasets/corpus-v5 --ingested artifacts/ingested/corpus-v5 --split validation
```

The training script runs `mtax classify check` and rejects the model if C# does not
reproduce its scores. To judge an out-of-scope change, run the leave-families-out check
(`.venv/bin/python dev/training/lofo_classifier.py --features artifacts/features/corpus-v5`,
D36): it reports the held-out train families rejected and, per kind, the out-of-scope
documents of `calibration` rejected (D41); `mtax classify eval --split calibration` gives
the same decisions in C#. Choose settings on `validation` only; the test splits are run once
per shipped model (EVALUATION.md), and their results go into the model card.

`dev/training/requirements.txt` includes PyTorch (CPU build, from the PyTorch package index
it names) for the graph network; it is only needed for `--model graph`.

The field extractor (Phase 4) is trained on word graphs exported by C#:

```sh
mtax extract export artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 \
  --out artifacts/features/extraction-v3
.venv/bin/python dev/training/train_extractor.py --model lightgbm \
  --features artifacts/features/extraction-v3 --out artifacts/models/extractor-v3 \
  --mtax "dotnet src/MusicianTax.Cli/bin/Debug/net10.0/mtax.dll"
mtax extract eval artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 \
  --split validation --model artifacts/models/extractor-v3 --label val-v3
```

`--model graph` trains the graph network instead. Both scripts check the ONNX export
against Python and run `mtax extract check`.

To judge a feature change on new layouts without the test splits, run the
leave-families-out check on the train split (D33); `--drop` leaves features out:

```sh
.venv/bin/python dev/training/lofo_extractor.py --features artifacts/features/extraction-v3 \
  --dataset artifacts/datasets/corpus-v3 --field issuer_name --field recipient_name
```

To judge payment matching on a statement layout the models never saw, run the
leave-family-out check of payments (D39). For each train statement family it trains the
extractor (`train_extractor.py --exclude-family`) and the reconciler
(`mtax reconcile train --exclude-family`) without it, scores the pairs on its statements
(`mtax reconcile eval --worlds-with-family … --details`) and counts them with
`dev/training/payment_misses.py`:

```sh
.venv/bin/python dev/training/lofo_payments.py --dataset artifacts/datasets/corpus-v4 \
  --ingested artifacts/ingested/corpus-v4 --features artifacts/features/extraction-v4 \
  --out artifacts/lofo-payments --mtax src/MusicianTax.Cli/bin/Release/net10.0/mtax
```

The later models need no Python:

```sh
mtax reconcile train artifacts/datasets/corpus-v3 --out models/reconciler --thresholds 0,-1,0
mtax calibrate fit artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3   # calibration split
```

Evaluations of the later phases: `mtax check eval`, `mtax template eval`,
`mtax reconcile eval` (add `--ingested` for pipeline fields), `mtax calibrate eval` and
`mtax tax eval`, each with `--split`.
