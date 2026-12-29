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
- `dev/training/lofo_payments.py` (D39): each of the four train statement families held
  out in turn; the extractor (`train_extractor.py --exclude-family`) and the reconciler
  (`mtax reconcile train --exclude-family`) are trained without it, and
  `mtax reconcile eval --split train --worlds-with-family <f> --details` scores the
  payment pairs on its statements; `dev/training/payment_misses.py --statement-family <f>`
  counts the true pairs found and gives each miss its first cause. The classifier is the
  shipped one (trained with the family), so statements read as another class are rarer
  than on a truly new layout.

All are relative checks: they are harsher than the shipped model's situation (fewer
families remain), and their vocabulary is that of the full train split.

`mtax reconcile eval` counts pairs between the documents the pipeline took as evidence and
the lines it aligned with a printed line, so a statement read as an invoice adds false
"pairs" between its transactions and every line of the other statements. The count of
true pairs found that `payment_misses.py` prints (all pairs of the annotations) is the
fairer comparison between versions; both are reported.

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

S22 (2026-12-29, D39), payments on unseen statement layouts. True pairs found with pipeline
fields, before → after: leave-family-out check over the train statement families 83.9 →
90.4 % (`statement_export` 33.7 → 81.1 %, `statement_blocks` 64.9 → 91.1 %);
`validation` 96.75 → 96.75 %, `validation_unseen_template` 94.34 → 94.34 % (unchanged),
calibration 91.07 → 91.53 %, train 90.86 → 91.57 %. corpus-v4 `test_unseen_template`,
re-evaluated (test already used): 83.13 → 88.96 % of the true pairs, 88.96 → 95.98 % with
annotation fields; the reported pipeline recall 74.19 → 78.97 % (first reported 72.94 %).
All test splits, re-evaluated: payment F1 with pipeline fields 92.01 → 93.27 (first
91.29), gross error of the tax draft 4.78 → 4.45 %. Details in
[docs/progress/followups-2026-12-29-payments-unseen.md](docs/progress/followups-2026-12-29-payments-unseen.md).

S23 (2026-12-29, D40), issuer of the held-out contract form. No train layout labels its
parties, so no non-test split can show a gain; the rule was checked to change no field on
`validation`, `validation_unseen_template`, calibration, train and a leave-families-out run
without the train contract families. corpus-v4 test, re-evaluated (test already used):
`contract_form` issuers 0 → 35 of 36, issuer name recall 90.63 → 92.73 % (first reported
90.63 %), all values F1 96.40 → 96.44 (first 96.33); reconciliation and tax draft unchanged.
Details in
[docs/progress/followups-2026-12-29-contract-issuer.md](docs/progress/followups-2026-12-29-contract-issuer.md).
