# Evaluation

How models trained on the synthetic data will be evaluated. No model exists yet
(Phase 1); this file fixes the protocol before the first result, so the numbers cannot
be shaped after the fact.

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
   | `calibration` | probability calibration and conformal thresholds only |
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
| Classification (3) | macro-F1 over classes, per-class precision/recall, confusion matrix; unknown: AUROC and recall at 95 % in-scope precision |
| Field extraction (4) | per field: exact-match accuracy of the normalized value (Money in minor units, dates as ISO), precision/recall of `present` vs. `absent`; correct handling of `illegible`/`ambiguous` (abstain or return candidates) counts as correct |
| Line items (4) | line-level F1 with Hungarian matching on (description, amount) |
| Constraints (5) | share of documents whose extracted totals satisfy arithmetic; abstention rate |
| Reconciliation (7) | pair precision/recall of document ↔ payment links; combined transfers and partial payments reported separately |
| Uncertainty (8) | expected calibration error, coverage and set size of conformal sets at the target level on each test split |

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
