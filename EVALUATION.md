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
| Classification (3) | per head: accuracy and macro-F1 (bootstrap interval over worlds), per-class precision/recall, confusion matrix; unknown: AUROC, recall of unknowns at the threshold fixed on `train` against left-out layout families (D36; on `calibration` before corpus-v4; per predicted class where lower, D47) together with the amount rule (D41; the recall of the similarity alone next to it), and recall of unknowns when 95 % of in-scope documents are kept (TNR at 95 % TPR, from the test scores themselves) (DESIGN.md §7.4.5, §7.4.8) |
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
  documents. Since generator 2.3 the calibration split holds out-of-scope documents of five
  kinds that `test_unknown` never uses (D41); the script scores them per kind, with the
  similarity alone and with the amount rule. Every decision is also given with the class
  thresholds (D47), chosen by a class head fitted without the held-out documents.
- `dev/training/lofo_payments.py` (D39): each of the four train statement families held
  out in turn; the extractor (`train_extractor.py --exclude-family`) and the reconciler
  (`mtax reconcile train --exclude-family`) are trained without it, and
  `mtax reconcile eval --split train --worlds-with-family <f> --details` scores the
  payment pairs on its statements; `dev/training/payment_misses.py --statement-family <f>`
  counts the true pairs found and gives each miss its first cause. The classifier is the
  shipped one (trained with the family), so statements read as another class are rarer
  than on a truly new layout.
- `mtax reconcile eval --without-references` (D46): every statement line is read and
  annotated without its reference, as the held-out compact statement prints it (no train
  statement family lacks a reference column). Combined with `--ingested` it gives the
  pipeline fields of the other splits without the reference; the models are the shipped
  ones.

All are relative checks: they are harsher than the shipped model's situation (fewer
families remain), and their vocabulary is that of the full train split.

`mtax reconcile eval` counts pairs between the documents the pipeline took as evidence and
the lines it aligned with a printed line, so a statement read as an invoice adds false
"pairs" between its transactions and every line of the other statements. The count of
true pairs found that `payment_misses.py` prints (all pairs of the annotations) is the
fairer comparison between versions; both are reported.

## Re-evaluating a used test split

The corpus-v2, v3, v4 and v5 test splits have each been run once. A change made after that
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

S24 (2026-12-29, D41), unknown documents. Decided on the out-of-scope documents of five
tuning kinds in `calibration` (generator 2.3; added to corpus-v4 for the decision without
changing its other documents) and the leave-families-out check: rejected 86.86 → 99.68 % of
the tuning documents; in-scope acceptance on `validation`, `validation_unseen_template`
and calibration unchanged (98.99 / 100 / 98.30 %); held-out train families rejected
4.71 → 4.76 %. corpus-v4 test, re-evaluated (test already used): unknowns rejected 81.41 →
100 % (first reported 81.41 %), in-scope accepted 97.26 → 97.20 %, payments and tax draft
unchanged. Details in
[docs/progress/followups-2026-12-29-unknown-and-v5.md](docs/progress/followups-2026-12-29-unknown-and-v5.md).

S33 (2026-12-29, D45), copies counted instead of their original. Decided on corpus-v5
`validation`, `validation_unseen_template`, `calibration` and `train` with pipeline fields;
no model retrained. Tax draft, before → after: input VAT error `validation` 95.34 →
0.22 %, `validation_unseen_template` 0.30 → 0.30 %, calibration 0.26 → 0.12 %, train
0.40 → 0.12 %; output VAT `validation` 3.79 → 0.00 %; gross error `validation` 2.09 →
1.75 %, train 1.00 → 0.62 %. Evidence grouping recall (invoices and receipts, pipeline
fields) `validation` 92.68 → 97.56 % (transactions counted twice 6 → 2), calibration
94.08 → 97.04 %, precision unchanged; over all draft classes, pairs of one transaction left
in two groups on train 88 → 63, no false pair. corpus-v5 test, re-evaluated (test already used): input VAT 8.38 →
4.97 % (copies counted instead of their original 529 → 56 EUR, a misread VAT split
670 → 15 EUR), output VAT 8.73 → 7.58 %, gross 6.09 → 6.09 %; grouping unchanged. The VAT
check changes the truth draft too (generator hard cases that print an impossible VAT now
count with VAT unknown on both sides): input VAT base of the test 32,977 → 32,894 EUR.

S34 (2026-12-29, D46), combined payments on unseen layouts. Decided on corpus-v5
`validation`, `validation_unseen_template`, `calibration` and `train` (also read without
references, `--without-references`), the leave-family-out check of payments on corpus-v4
train (the S22 extractors, reconcilers retrained per fold) and a fresh proxy corpus of 1,230
documents whose validation worlds print the held-out compact statement (generator 2.3, seed
20261340, held-out families seed 20261341; `artifacts/s34/proxy`, never used for
training); no model retrained. Combined payments found, before → after, annotation /
pipeline fields: calibration 68.18 / 68.18 → 100 / 100 %, train 90.98 / 86.33 → 97.54 /
94.87 %, `validation` and `validation_unseen_template` 100 % unchanged; without references
calibration 54.55 / 54.55 → 100 / 100 %, train 83.61 / 79.49 → 97.54 / 96.58 %;
leave-family-out 91.63 / 88.79 → 98.68 / 95.52 %; compact proxy 85.71 / 85.71 → 100 /
100 % (false pairs 17 / 18 → 1 / 2). True pairs found with pipeline fields: calibration
90.15 → 91.09 %, train 87.80 → 88.27 %, leave-family-out 90.62 → 91.06 %, `validation` and
`validation_unseen_template` unchanged; no false pair added on any of them. Tax draft
(pipeline fields), gross / output VAT error: calibration 0.52 / 1.30 → 0.29 / 0.00 %, train
0.62 / 1.77 → 0.51 / 0.00 %, `validation` and `validation_unseen_template` unchanged. corpus-v5
test, re-evaluated (test already used): combined payments 66.67 → 98.93 % with annotation
fields and 55.56 → 61.11 % with pipeline fields (`test_unseen_template` 39.13 → 100 % and
39.13 → 45.65 %); payment recall 94.86 → 96.61 % (annotation) and 92.14 → 92.43 %
(pipeline; `test_unseen_template` 83.70 → 84.43 %); tax draft gross 6.09 → 5.79 %, output
VAT 7.58 → 1.16 %, input VAT 4.97 % unchanged. The gap left with pipeline fields on
`test_unseen_template` does not show on any non-test split nor on the compact proxy
(combined payments 21 of 21 there, five of them on the held-out invoice family); it was not
looked into on test.

S35 (2026-12-29, D47), compact statements rejected as out of scope. Decided on the S34
compact proxy (`artifacts/s34/proxy`, read by the shipped models), the leave-family-out
check on corpus-v5 train (`lofo_classifier.py`, statement and receipt families held out in
turn; whole classes held out) and the tuning unknowns of corpus-v5 `calibration`; the
classifier was retrained (`train_classifier.py --fusion`; weights byte-identical, new
out-of-scope rule, `m2-59af19d0b2fe` → `m2-684ba254e987`) and the calibration refitted.
Before → after: compact statements rejected on the proxy 8.79 → 5.49 % (8 → 5 of 91),
proxy in-scope accepted 96.68 → 97.68 %; held-out train families rejected 4.69 → 3.11 %
(`statement_boxed` 8.60 → 5.73 %, `statement_list` 4.73 → 3.64 %, `receipt_quittung`
15.04 → 5.01 %); whole classes held out rejected 92.97 % unchanged; tuning unknowns rejected
99.68 % unchanged (similarity alone 90.38 %, every kind unchanged); in-scope accepted on
`calibration` 98.37 → 98.86 %, `validation` 97.45 % and `validation_unseen_template`
97.76 % unchanged; tax drafts of the three splits unchanged. corpus-v5 test, re-evaluated
(test already used): compact statements rejected 18.27 → 7.69 % (19 → 8 of 104), in-scope
documents accepted 97.56 → 98.37 %, unknown documents rejected 100 → 100 % (similarity
alone 82.05 % unchanged), open-set class accuracy 97.29 → 98.02 %, closed-set heads
unchanged; tax draft gross 5.79 → 5.68 %, input VAT 4.97 → 4.94 %, output VAT 1.16 %
unchanged; payments unchanged (they use the closed-set class).

S36 (2026-12-29, D48), purchases used privately too. Decided on the S34 proxy
(`artifacts/s34/proxy`, read by the shipped models) and corpus-v5 `validation`,
`validation_unseen_template`, `calibration` and `train`; no model retrained. A rule on the
names of goods used privately too sets the purpose `mixed`; the business share comes from
the user and does not enter the evaluation (both drafts leave `mixed` documents out until a
share and line purposes are entered). Before → after: proxy `mixed` invoices and receipts
read as mixed 47 → 75 of 76, documents wrongly read as mixed 3 → 3 (all from the head),
input VAT error 46.67 → 34.45 % (mixed-use part 3,680 → 0 EUR; the rest is copies and
payments), gross 44.02 → 36.25 %; on the four corpus-v5 splits (5,697 documents) every
`mixed` document was already read as mixed and none is wrongly so, before and after; tax
drafts and purpose accuracy unchanged (input VAT 0.22 / 0.30 / 0.12 / 0.12 %, purpose
99.34 %). corpus-v5 test, re-evaluated (test already used): mixed-use part of the input VAT
error 1,664 → 2 EUR, input VAT error 4.94 → 0.27 %, gross 5.68 → 3.29 %, output VAT 1.16 %
unchanged; purpose accuracy 96.57 → 97.67 % (`mixed` recall 82 → 97 %, precision 98.8 →
99.0 %; `test_unseen_supplier` 91.62 → 94.97 %, `test_unseen_joint` 90.35 → 93.25 %).

## corpus-v5 test (run once, 2026-12-29)

corpus-v5 (generator 2.3, seed 20261230) keeps the held-out families of corpus-v3 and v4,
so its test splits measure the same unseen layouts with new worlds and suppliers. It was
generated after S21–S24 had changed decoding, reconciliation and the out-of-scope rule on
the used corpus-v4 test, to give those changes an unbiased test. As with corpus-v4 (S16),
every model was trained on the new train split (classifier, extractor, reconciler) and
the calibration refitted on the new calibration split; settings were not tuned again. The
test splits were evaluated once, after the validation numbers. The first column is the
corpus-v4 test as first run (2026-12-28), the second the same test re-evaluated with the
latest code and models (after S21–S24; test already used), the third the fresh corpus-v5
test.

| Measure | corpus-v4, first | corpus-v4, re-evaluated | corpus-v5 |
|---|---:|---:|---:|
| Class accuracy, closed set | 99.10 % | 99.10 % | **99.32 %** [98.67, 99.76] |
| … test_unseen_template / test_unseen_joint | 99.54 / 97.65 % | 99.54 / 97.65 % | 98.50 / 98.62 % |
| Class accuracy, open set | 95.45 % | 96.99 % | 97.29 % |
| In-scope documents accepted | 97.26 % | 97.20 % | 97.56 % |
| Unknown documents rejected | 81.41 % | 100 % | **100 %** (similarity alone 82.05 %) |
| Out-of-scope AUROC (similarity) | 95.28 % | 95.28 % | 95.92 % |
| Compact statements rejected | 6.4 % | 6.4 % | 18.3 % |
| Subtype / purpose accuracy | 98.50 / 96.65 % | 98.50 / 96.65 % | 97.89 / 96.57 % |
| Extraction F1, all values | 96.33 | 96.44 | **97.40** [96.82, 97.90] |
| Issuer name recall | 90.63 % | 92.73 % | 95.52 % |
| … `contract_form` issuers | 0 of 36 | 35 of 36 | 25 of 25 |
| Payments, pipeline fields: recall (F1) | 84.29 % (91.29) | 87.58 % (93.27) | **92.14 %** (95.76) |
| … test_iid | 91.87 % | 93.23 % | 95.76 % |
| … test_unseen_supplier | 85.48 % | 85.48 % | 89.34 % |
| … test_unseen_template | 72.94 % | 78.97 % | 83.70 % |
| … test_unseen_joint | 87.62 % | 92.42 % | 96.96 % |
| Payments, annotation fields: recall (F1) | 91.39 % (95.42) | 95.18 % (97.45) | 94.86 % (97.36) |
| … combined payments, annotation / pipeline | 94.6 / 90.8 % | 96.0 / 92.3 % | 66.7 / 55.6 % |
| Tax draft: gross error (exact position totals) | 13.34 % (81.33 %) | 4.45 % (85.75 %) | 6.09 % (86.03 %) |
| Tax draft: output VAT error | 2.01 % | 0.73 % | 8.73 % |
| Tax draft: input VAT error | 19.38 % | 2.30 % | 8.38 % |
| Class set coverage at 95 % | 99.04 % | 99.04 % | 99.26 % |
| Field confidence ECE, raw / calibrated | 0.019 / 0.014 | 0.020 / 0.017 | 0.010 / 0.010 |
| Auto-accept: share / precision | 83.96 / 99.15 % | 83.74 / 99.15 % | 94.61 / 99.16 % |
| Review risk AUROC | 84.41 | 84.61 | 85.82 |

The gross error of the first corpus-v4 run used the truth before D38. The corpus-v4
re-evaluation of classification uses `m1-4d89ebc9c969` (the corpus-v4 weights with the amount
rule); its other rows are the S23 state. The tax draft errors of corpus-v5 rest on small
bases: output VAT 1,740 EUR (error 152 EUR: nine performance and teaching invoices whose
payment was found by one side only), input VAT 32,977 EUR (2,763 EUR, of which 1,664 EUR are
mixed-use purchases that the truth leaves for a split by hand, 670 EUR a VAT split of one
receipt and 529 EUR copies counted instead of their original). On `validation` the input
VAT error is 95.3 % because of one severely degraded copy whose VAT was read as 7,846.00 EUR
on a gross of 9.33 EUR and which the pipeline counted instead of its clean parent. It was
seen on validation before the test run and is left for a follow-up (out of S24's scope).

