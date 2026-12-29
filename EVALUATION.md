# Evaluation

How models trained on the synthetic data are evaluated. This file fixed the protocol
before the first result (Phase 1), so the numbers cannot be shaped after the fact. Results
so far: OCR in [models/ppocr-v5-latin/README.md](models/ppocr-v5-latin/README.md),
classification in [models/doc-classifier/README.md](models/doc-classifier/README.md),
extraction in [models/field-extractor/README.md](models/field-extractor/README.md),
reconciliation in [models/reconciler/README.md](models/reconciler/README.md); constraints,
templates, uncertainty and tax drafts in [docs/progress/](docs/progress/) (phases 5–10).
The protocol for each later phase is in DESIGN.md §7.6–§7.11.

## Principles

1. **Measured in C# on what ships.** Every reported number comes from the exported
   ONNX model (or JSON weights) running under ONNX Runtime in C#, with features computed
   by the same C# code as at run time (DESIGN.md §7.1).
2. **Splits are fixed before training** and never reused for decisions they were not
   made for:

   | Split | Used for |
   |---|---|
   | `train` | fitting |
   | `validation` | model selection, early stopping, hyperparameters |
   | `validation_unseen_template` | choosing settings that matter on new layouts (template policy); its layout family is never in train or test (D30, generator ≥ 2.0) |
   | `calibration` | probability calibration and conformal thresholds only; includes the validation-held-out family, so the sets also cover unseen layouts |
   | `test_iid` | headline numbers on seen suppliers and layouts |
   | `test_unseen_supplier` | generalization to new issuers (held-out supplier pool) |
   | `test_unseen_template` | generalization to new layouts (one held-out family per class) |
   | `test_unseen_joint` | new issuers *and* new layouts |
   | `test_unknown` | rejection of out-of-scope documents |

   Test splits are evaluated once per model version; results go into the model card
   (`models/<name>/`), with the dataset name, generator version and config SHA-256 from
   `dataset.json`.
3. **Every test split is reported per stratum:** document class, kind (native, raster,
   mixed, XML) and severity tier (none, light, medium, severe), with the number of
   documents. A mean over everything hides the cases that matter.
4. **Synthetic numbers are an upper bound.** Results on synthetic data say nothing
   certain about real documents. Before any claim about real use, a small real set,
   kept on the user's machine only, must be evaluated locally, and the report must say
   which numbers come from which data.

## Metrics by task

| Task (phase) | Metrics |
|---|---|
| OCR (2) | CER and WER on tokens with visibility `visible`; box IoU ≥ 0.5 recall; reported separately for `partially_clipped`; `degraded` tokens are excluded from CER but counted; decorative rules (`-----`) are left out on both sides; e-invoice fields: exact match per field (`mtax ingest eval`, DESIGN.md §7.3.8) |
| Classification (3) | per head: accuracy and macro-F1 (bootstrap interval over worlds), per-class precision/recall, confusion matrix; unknown: AUROC, recall of unknowns at the threshold fixed on `train` against left-out layout families (D36; on `calibration` before corpus-v4), and recall of unknowns when 95 % of in-scope documents are kept (TNR at 95 % TPR, from the test scores themselves) (DESIGN.md §7.4.5, §7.4.8) |
| Field extraction (4) | per field: exact-match accuracy of the normalized value (Money in minor units, dates as ISO), precision/recall of `present` vs. `absent`; correct handling of `illegible`/`ambiguous` (abstain or return candidates) counts as correct |
| Line items (4) | line-level F1 with Hungarian matching on (description, amount) |
| Constraints (5) | share of documents whose extracted totals satisfy arithmetic; abstention rate |
| Reconciliation (7) | pair precision/recall of document ↔ payment links; combined transfers and partial payments reported separately |
| Uncertainty (8) | expected calibration error, coverage and set size of conformal sets at the target level on each test split |
| Tax drafts (10) | per split, Σ over archives of the absolute difference between the pipeline draft and the annotation draft, divided by the annotation draft's total: gross per EÜR position, output VAT, input VAT; share of exact position totals (DESIGN.md §7.11.3). Errors of two documents of one archive cancel. `dev/training/vat_errors.py` breaks a `--details` file down by document and cause (D38) |

Field values are compared with the annotation's field states
(`annotations/<doc_id>.json` → `fields`), never with the transaction truth, because a
document may legitimately omit or misprint a value (DESIGN.md D9). Documents marked
`deliberately_inconsistent` and the declared hard cases (`ambiguous_date`,
`vat_mismatch`, `two_totals`, `correction_overlay`, `carry_over`) are reported as their
own rows.

## Baselines

Each phase starts with a simple baseline (regular expressions and checksums, TF-IDF +
linear SVM, spatial key-value rules), and a model ships only if it beats the baseline on
`validation` and does not lose on any test split by more than the confidence interval
(bootstrap over worlds, 1,000 resamples; worlds, not documents, are the resampling unit
because documents of one world are correlated).

## Unseen layouts without the test split

The test splits are run once per corpus, and `validation_unseen_template` holds out a
single invoice family (D30). Decisions about new layouts are made on the train split
instead:

- `dev/training/lofo_extractor.py` (D33): the train families split in two halves, each
  tagged by a model trained on the other half; word recall per field.
- `dev/training/lofo_classifier.py` (D36): each corpus-v3 train family held out in turn;
  closed-set class accuracy and the share rejected as out of scope, with the threshold
  rebuilt without the family. Whole classes held out in turn stand in for out-of-scope
  documents, which exist only in `test_unknown`.

Both are relative checks: they are harsher than the shipped model's situation (fewer
families remain), and their vocabulary is that of the full train split.

## Re-evaluating a used test split

The corpus-v2, v3 and v4 test splits have each been run once. A change made after that
(S21, D38: input VAT) is decided on the validation splits, `calibration` and `train`; a
test number measured after it is reported as "re-evaluated (test already used)" next to
the first number, never in its place, and is no fresh estimate. A new corpus gives the
next unbiased test.

S21 (2026-12-29), input VAT error over archives, before → after (before with the corrected
truth of D38): `validation` 1.08 → 1.08 %, `validation_unseen_template` 4.87 → 1.36 %,
train 0.50 → 0.19 %; corpus-v4 test, re-evaluated, 19.31 → 2.30 % (first reported 19.38 %).
Details in [docs/progress/followups-2026-12-29-input-vat.md](docs/progress/followups-2026-12-29-input-vat.md).
