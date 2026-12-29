# Dataset

The synthetic document dataset of Phase 1: format, generation, splits, labels and the
first corpus. Design rationale: DESIGN.md §6.

## Generating

```sh
dotnet run --project src/MusicianTax.Cli -c Release -- synth generate --config configs/synthesis/corpus-v1.json --out artifacts/datasets/corpus-v1
dotnet run --project src/MusicianTax.Cli -c Release -- synth validate artifacts/datasets/corpus-v1
dotnet run --project src/MusicianTax.Cli -c Release -- synth report artifacts/datasets/corpus-v1
```

| Config | Documents | Use |
|---|---:|---|
| `configs/synthesis/fixture.json` | 29 | checked in under `tests/fixtures/synthetic/`, compared byte for byte by the integration tests |
| `configs/synthesis/smoke.json` | ~290 | fast end-to-end check of every gate (about a minute) |
| `configs/synthesis/corpus-v1.json` | ~4,000 | first real corpus (see below) |

The output depends only on the configuration (including the seed) and the generator
version: generating twice gives identical bytes, independent of the number of threads.
Only `reports/run.json` (timing, git commit) differs between runs.

## Corpora in Git

corpus-v2, corpus-v3, corpus-v4 and corpus-v5 are checked in under `datasets/` (about
5.4 GB), every file in Git LFS. They are kept because the generator changed between them
(2.0, 2.1, 2.2, 2.3),
so an older corpus can otherwise only be regenerated from an older commit, and because the
test results in EVALUATION.md and the model cards are measured on them. corpus-v4 holds
none of the older documents: it has its own seed. corpus-v1 and the intermediate corpus of
the S16 rounds are not kept.

`.lfsconfig` excludes `datasets/**` from LFS downloads, so a clone and CI get only pointer
files there. Fetch a corpus when you need it:

```sh
git lfs pull --include="datasets/corpus-v5/**" --exclude=""
```

The commands in this repository write to `artifacts/datasets/<name>`; pass
`datasets/<name>` instead to use a checked-in corpus.

## Layout

```text
<dataset>/
  dataset.json         name, generator and schema version, seed, config and its SHA-256,
                       counts per split and class, held-out suppliers and families
  worlds.json          world → split, musician
  parties.jsonl        every party (musician, customers, suppliers, banks, offices)
  transactions.jsonl   economic truth: lines, VAT groups, totals, rounding, purpose, direction
  payments.jsonl       payment events with allocations to transactions
  documents.jsonl      one row per document instance (see below)
  splits.jsonl         {"kind": "world"|"document", "id", "split"}
  annotations/<doc_id>.json   pages, tokens, entities, relations, fields (document truth)
  pdf/<doc_id>.pdf     native, raster or mixed PDF (hybrids carry factur-x.xml)
  xml/<doc_id>.xml     CII XML for XML-only and hybrid e-invoices
  reports/             generation.json, run.json, quality.{json,md}, report.md,
                       contact_sheet_<class>.png, pages/<doc_id>_p001.png
```

JSON Schemas for every record are in `schemas/` (snapshot-tested). All JSON uses
snake_case, LF line endings and enums as snake_case strings. Money is an integer number
of minor units plus a currency (`{"minor": 39650, "currency": "EUR"}`).

### documents.jsonl

`id`, `class` (invoice, receipt, bank_statement, contract, royalty_statement, insurance,
administrative, unknown), `subtype`, `family` (layout family; `xrechnung_cii` for
XML-only), `supplier_id` (shared supplier pool, or null), `issuer_id`, `world_id`,
`transaction_ids`, `clean_parent_id` (set for variants), `degradation` (severity tier,
operations with parameters, one homography per page), `kind` (native, raster, mixed,
xml), `language`, `page_count`, `file`, `sha256`, `xml_file`, `conformance`
(`unverified` for all XML), `split`.

### Annotations

- **pages**: size in points; for raster pages size in pixels, DPI and
  `transform_from_parent`, the homography from clean to degraded normalized coordinates.
- **tokens**: whitespace-separated words with a normalized box (origin top-left, `[0,1]`),
  a `quad` for warped pages, `role` (label, value, header, static, logo, marker),
  `field_path`, `entity_id`, `is_synthetic_marker` and `visibility` (visible,
  partially_clipped, clipped, degraded).
- **entities**: consecutive tokens of one field on one page, with `visible_text`.
  **relations**: `label_of` from a label entity to its value.
- **fields**: what the document shows, per field, as one of five states:
  `present` (value, visible text, evidence = token IDs and boxes), `absent`,
  `illegible` (evidence and reason), `ambiguous` (candidates, e.g. 03/04/2026 or two
  totals) and `not_applicable`. Fields: document number and date, service period, due
  date, issuer name, VAT ID, tax number and IBAN, recipient, currency, net, VAT and gross
  total, printed VAT treatment, payment reference, line items, VAT breakdown, and for
  statements account IBAN, opening and closing balance and lines.
- `deliberately_inconsistent` and `hard_cases` (ambiguous_date, vat_mismatch,
  two_totals, correction_overlay, carry_over) mark documents whose printed values
  deliberately disagree with the transaction or are hard to read.

**Transaction truth ≠ document truth.** `transactions.jsonl` says what happened;
`fields` says what this document shows. Train extraction on `fields`.

## Worlds and splits

A world is one fictitious musician over the tax year 2026: their customers, suppliers,
bank, social-insurance and tax offices, transactions, payments and documents (including
yearly bank statements whose balances chain). A world is the unit of generation and of
splitting, so no transaction, payment or clean parent crosses splits.

Before generation, a quarter of the shared supplier pool and one layout family per class
are held out. Held-out suppliers appear only in `test_unseen_supplier` and
`test_unseen_joint`, held-out families only in `test_unseen_template` and
`test_unseen_joint`. `test_unknown` worlds contain only out-of-scope documents (flyers,
set lists, recipes, newsletters, private letters). The `split_leakage` gate checks all
of this, plus duplicate content hashes.

## Variants

About 40 % of the documents are variants of a clean document in the same world:
degraded scans (light, medium, severe), clean rasterizations and mixed PDFs (native and
raster pages). Degradation composes rotation, perspective, crop and scale into one
homography, then applies resampling, blur, motion blur, fading, illumination gradient,
shadow, paper texture, Gaussian and salt-and-pepper noise and JPEG compression. Token
visibility is computed from the parameters (docs/decisions/0018).

## Fictional data

Every page carries "MUSTER · SYNTHETISCH" in a random corner (independent of the class;
checked by a gate). Names and companies come from built-in pools with a deny-list of
real brands; e-mail domains are `.example`/`.test`; bank codes are eight fictional
values 90010010–90080080 (first digit 9, which is not a German clearing area as far as we
know; *unverified* against the Bundesbank BLZ file); IBANs and VAT IDs
are checksum-valid. XML is labelled `conformance: unverified` until validated against the
official XRechnung XSD and Schematron.

## corpus-v1

Generated with `configs/synthesis/corpus-v1.json` (seed 20261226, generator 1.0.0) on
Linux in 270 s with 12 threads (15 documents/s). It lives in
`artifacts/datasets/corpus-v1` (not in Git; 812 MB: 475 MB PDFs, 306 MB annotations) and
is regenerated byte for byte from the config. **All hard gates pass.**

110 worlds, 4,097 documents, 4,167 pages.

| Split | Documents | Target |
|---|---:|---:|
| train | 2,414 | 2,400 |
| validation | 302 | 300 |
| calibration | 304 | 300 |
| test_iid | 420 | 400 |
| test_unseen_supplier | 222 | 200 |
| test_unseen_template | 151 | 150 |
| test_unseen_joint | 128 | 100 |
| test_unknown | 156 | 150 |

Splits overshoot their targets by up to one world, because worlds are never split.

| Class | Documents | Share (without unknown) |
|---|---:|---:|
| invoice | 1,551 | 39.4 % |
| receipt | 1,074 | 27.3 % |
| bank_statement | 637 | 16.2 % |
| royalty_statement | 204 | 5.2 % |
| contract | 163 | 4.1 % |
| administrative | 160 | 4.1 % |
| insurance | 152 | 3.9 % |
| unknown | 156 | |

| Kind | none | light | medium | severe |
|---|---:|---:|---:|---:|
| native | 2,454 | | | |
| raster | 405 | 601 | 356 | 173 |
| mixed | | 45 | | |
| xml (29 XML-only, 34 hybrid) | 63 | | | |

Hard cases: carry_over 77, ambiguous_date 55, correction_overlay 48, two_totals 46,
vat_mismatch 33. In severe scans 20 % of tokens are labelled illegible (`degraded`) and
2 % clipped; in medium scans 0.5 % are clipped and none illegible.

Held-out families (only in `test_unseen_template` and `test_unseen_joint`):
admin_contribution, contract_prose, insurance_letter, invoice_table_heavy,
receipt_thermal, royalty_portrait, statement_boxed; 27 of 80 shared suppliers are held
out.

**Known weaknesses of corpus-v1** (to address in a v2 if training shows the need):

- Contracts, royalties, insurance and administrative letters are below the brief's
  6.25 % each (4–5 %), and there is no per-class minimum yet: some test cells are tiny
  (e.g. 3 contracts and 3 insurance documents in `test_unseen_joint`). Per-class test
  numbers there will have wide confidence intervals.
- Only 96 documents (195 pages) are multi-page; mixed documents are all light.
- Statements, contracts, insurance and administrative letters are German only; English
  occurs in invoices, receipts and royalties.
- The full statistics are in `reports/report.md`, contact sheets in `reports/`.

## Variety worlds and corpus-v4 (generator 2.2)

`variety_train_documents` adds train documents in *variety worlds* (D36). They are planned
after every other split, so all other worlds keep their index and bytes, and they use five
layout families that no other world uses and that are never held out: `receipt_a4_paid`,
`receipt_ticket`, `receipt_online`, `statement_blocks` and `statement_export`. A variety
world prints 70 % of its receipts and bank statements in them, and its issuers mix layouts.
`held_out_families_seed` keeps the held-out families of another seed.

`configs/synthesis/corpus-v4.json`: seed 20261229, held-out families of corpus-v3 (seed
20261228), the corpus-v3 split targets plus 1,000 variety documents. 7,180 documents in
186 worlds, 7,343 pages, generated in 620 s with 12 threads (1.4 GB, in `datasets/corpus-v4`, LFS). **All
hard gates pass.** Train 4,128 (corpus-v3: 3,115), of which 280 are in the variety
families (receipt_ticket 67, statement_blocks 61, statement_export 54, receipt_online 50,
receipt_a4_paid 48); validation 300, validation_unseen_template 327, calibration 600,
test_iid 612, test_unseen_supplier 240, test_unseen_template 434, test_unseen_joint 383,
test_unknown 156. Held-out test families: admin_contribution, contract_form,
insurance_schedule, invoice_two_column, receipt_folio, royalty_landscape,
statement_compact; validation family: invoice_din5008.

## Out-of-scope kinds for tuning and corpus-v5 (generator 2.3)

`calibration_unknown_documents` adds unknown-only worlds to the calibration split (D41),
planned after the variety worlds, so every other world keeps its bytes. Their documents use
five kinds that `test_unknown` never uses: `unknown_program` (concert programme, half with
ticket prices), `unknown_rehearsal_plan`, `unknown_tech_rider`, `unknown_menu` (prices) and
`unknown_gear_list` (half with values). They are for choosing the out-of-scope rule only;
training and `calibrate fit` skip unknown documents.

`configs/synthesis/corpus-v5.json`: seed 20261230, held-out families of corpus-v3 and v4
(seed 20261228), the corpus-v4 targets plus 300 tuning unknowns. 7,465 documents in 213
worlds, 7,676 pages, generated in 812 s with 12 threads (1.5 GB, in
`artifacts/datasets/corpus-v5`). **All hard gates pass.** Train 4,122, of which 301 are in
the variety families (receipt_ticket 66, receipt_a4_paid 64, statement_blocks 62,
receipt_online 55, statement_export 54); validation 319, validation_unseen_template 319,
calibration 937 (625 in scope and 312 tuning unknowns: menu 72, gear list 67, programme 59,
technical rider 58, rehearsal plan 56), test_iid 635, test_unseen_supplier 215,
test_unseen_template 400, test_unseen_joint 362, test_unknown 156. Held-out test families
as in corpus-v4; validation family: invoice_din5008.

Generator 2.3 also fixes a crash with the new seed: the "swapped digits" VAT mismatch of a
credit note with a two-digit VAT. Every corpus of generator 2.2 is reproduced byte for byte
(corpus-v4 with 312 tuning documents added was checked: its 7,180 documents are identical).

## Known limitations

- Layout families are hand-written (32 families, 3–6 per class, plus 5 variety families
  since generator 2.2); real documents are far more varied.
- Only German and English; only Latin script (the font subsets).
- Visibility of degraded tokens is a model, not measured OCR difficulty.
- PDFs are not rasterized with PDFium yet; renderability is checked with PdfPig only.
- No handwriting, stamps, staples, folded pages or photos of screens.
