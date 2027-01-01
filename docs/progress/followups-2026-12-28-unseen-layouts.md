# Progress report: unseen layouts (TODO.md S16, corpus-v4)

Date: 2026-12-28. State: S16 is done. Generator 2.2.0 adds train-only layout variety
(D36), the out-of-scope threshold is set against left-out layout families (D36), every
model was retrained on `corpus-v4` and evaluated once on its new test splits.

## The problem (corpus-v3 test, from S15)

- Closed-set class accuracy 93.93 % (corpus-v2: 99.51 %); 96 of 211 hotel folios in the
  held-out layout (`receipt_folio`) were read as invoices.
- 89 of 134 compact bank statements (`statement_compact`, held out) were rejected as out of
  scope.
- Payment recall with pipeline fields 61–65 % on the splits with unseen layouts, 88 % on
  known ones.
- Output VAT error 25.5 % on a base of about 3,370 EUR; three documents caused most of it.

`validation_unseen_template` holds out one invoice family and scored 99.70 %, so it could
not show any of this, and the corpus-v3 test had been used. Decisions were therefore made
on a new leave-families-out check of the classifier on the train split
(`dev/training/lofo_classifier.py`, EVALUATION.md) and on the two validation splits.

## Rounds

Each round adds variety train documents, re-ingests only the new and changed documents,
retrains classifier, extractor and reconciler and evaluates on non-test data. The target
was a closed-set accuracy above 95 % on held-out layouts (the leave-families-out check over
the 16 corpus-v3 train families, with C = 0.3).

| Round | Train documents | LOFO class accuracy (macro over families) | LOFO rejected: calibration rule / leave-family-out rule | Held-out classes rejected: calibration / leave-family-out rule | `validation` class / open set | `validation_unseen_template` class / open set | Extraction F1 (val / vut) | Payments recall, pipeline (val / vut) | Output VAT error (val / vut) |
|---|---:|---|---|---|---|---|---|---|---|
| 0 (corpus-v3 models) | 3,115 | 79.33 % (88.67 %) | 27.92 % / 1.59 % | 95.28 % / 83.57 % | 99.33 % / 93.00 % | 99.70 % / 96.96 % | 96.92 / 95.09 | 87.19 / 81.49 | 2.39 % / 0.00 % |
| 1 (+1,042 variety) | 4,157 | **97.16 %** (97.44 %) | 20.41 % / 4.72 % | 95.57 % / 90.86 % | 99.67 % / 93.00 % | 99.70 % / 94.83 % | 97.01 / 95.89 | 83.97 / 81.73 | 2.10 % / 0.00 % |
| corpus-v4 (fresh, +1,000 variety) | 4,128 | 99.06 % (99.19 %) | 18.76 % / 4.71 % | 96.15 % / 93.79 % | 100 % / 99.00 % | 100 % / 100 % | 97.48 / 97.51 | 97.10 / 93.92 | 0.00 % / 0.00 % |

- Round 1 reached the target, so no +500 round followed. The round-1 models still used the
  calibration-rule threshold (the open-set columns); the leave-family-out threshold was
  adopted on the LOFO numbers of round 1 and first shipped with corpus-v4.
- Round 1 is corpus-v3 plus variety worlds: 6,141 of the 6,143 corpus-v3 documents are
  byte-identical, two royalty summaries changed with a layout fix (below).
- The `validation` payment recall of round 1 is lower because the truth changed with the
  regenerated royalty documents (true positives rose from 286 to 288, the number of true
  pairs rose more); it is not a regression.
- corpus-v4 has new worlds in every split, so its validation numbers are not paired with
  the rounds.
- The check uses C = 0.3 for every round. With the shipped class C of corpus-v4 (0.03), its
  LOFO accuracy is 97.72 % instead of 99.06 %.
- Largest LOFO gains (round 0 → 1): `receipt_thermal` 4.3 → 98.3 %, `receipt_quittung`
  37.4 → 82.7 %. `royalty_summary` stayed at 87–88 % (read as an invoice when held out).

## Root causes and fixes

**Compact statements rejected as out of scope.** The threshold kept 95 % of the in-scope
*calibration* documents, whose layouts are mostly trained on. A document in a new layout
has no near neighbour of its own family, so a third to a half of a held-out family fell
below it in the check (statement_list 44 %, statement_boxed 25–46 %). Fix (D36): the
threshold keeps 95 % of the train documents scored only against documents of *other*
families. A per-class threshold was tried and rejected (D36).

**Payment matching on unseen layouts.** With annotation fields, payment recall on corpus-v3
was 97.8 % on `test_iid` and 83.6 % on `test_unseen_joint`: the compact statement prints no
reference column, so about 7 points are missing data, not a model error. The rest was
extraction: in held-out hotel folios the gross total was right in only a third of the
documents. With variety receipts in train, folio gross totals are right in 95.3 % of
documents on corpus-v4 (document date 88.7 %, number 90.0 %).

**The three output-VAT documents (corpus-v3 test, diagnosis only).**
1. A self-billed credit note in the held-out two-column invoice layout was rejected as out
   of scope (similarity 0.3575 against a threshold of 0.3629): 378.67 EUR VAT lost. Fixed by
   the new threshold.
2. An English invoice from an unseen supplier was read as outgoing and booked as income
   (156.84 EUR). Not fixed directly; on corpus-v4 test direction is 99.40 % right.
3. A credit note and its degraded copy were not grouped and counted twice (118.86 EUR):
   the copy's fields differed after OCR. Not fixed directly.

On corpus-v4 test the output VAT error is 2.0 % of 2,960 EUR; the largest item is an
invoice with no payment found (38 EUR).

**Layout fixes found while checking the renders.** The total label of `royalty_summary`
could overlap a long amount, and in `invoice_sidebar` a long recipient line could overlap the
metadata; both are moved now.

## corpus-v4 test, run once, against corpus-v3

Same held-out families (admin_contribution, contract_form, insurance_schedule,
invoice_two_column, receipt_folio, royalty_landscape, statement_compact), new worlds and
suppliers. 95 % intervals are bootstrap intervals over worlds.

| Measure | corpus-v3 test | corpus-v4 test |
|---|---:|---:|
| Class accuracy, closed set | 93.93 % | **99.10 %** [98.60, 99.55] |
| … test_unseen_template / test_unseen_joint | 87.99 % / 87.22 % | 99.54 % / 97.65 % |
| … hotel folios in the held-out layout | 54.5 % | 95.9 % |
| Compact statements rejected as out of scope | 66.4 % | 6.4 % |
| Class accuracy, open set | 82.94 % | 95.45 % |
| In-scope documents accepted | 86.88 % | 97.26 % |
| Unknown documents rejected | 83.97 % | 81.41 % |
| Out-of-scope AUROC | 94.92 % | 95.28 % |
| Subtype accuracy | 92.59 % | 98.50 % |
| Extraction F1, all values | 94.93 | 96.33 [95.47, 97.10] |
| Issuer name recall | 91.40 % | 90.63 % |
| Payments with pipeline fields, recall (F1) | 75.44 % (85.84) | 84.29 % (91.29) |
| … test_unseen_template / test_unseen_joint | 64.86 % / 61.27 % | 72.94 % / 87.62 % |
| … test_iid | 87.65 % | 91.87 % |
| Payments with annotation fields, recall | 91.96 % | 91.39 % |
| Evidence grouping recall, pipeline | 74.18 % | 86.07 % |
| Transactions counted twice, pipeline | 74 of 714 | 34 of 734 |
| Output VAT, relative error | 25.47 % | 2.01 % |
| Input VAT, relative error | 30.09 % | 19.38 % |
| Gross, relative error (exact positions) | 21.41 % (69.70 %) | 13.34 % (81.33 %) |
| Calibrated auto-accept: share / precision | 88.39 % / 98.51 % | 83.96 % / 99.15 % |
| Review risk AUROC | 78.88 | 84.41 |

Remaining weak points:
- Unknown documents are rejected slightly less often (81.4 %), the price of the lower
  threshold.
- Payment recall on `test_unseen_template` is 72.9 % with pipeline fields against 89.2 %
  with annotation fields; statement lines are 91.2 % exact.
- Input VAT error 19.4 %: mostly instruments and repairs booked to the wrong expense
  position or not found.
- The issuer of the held-out contract form is still never found (0 of 36).
- Purpose on unseen suppliers: 87.8 %.

## Checks

- The S13 refactor of `TaxEvaluator` gives the corpus-v3 test numbers of S15 exactly
  (gross 21.41 %, output VAT 25.47 %, input VAT 30.09 %).
- The fixture classification test holds the 90 % bar over all families again (15 of 15
  right with the corpus-v4 classifier).
- C# reproduces the Python classifier scores (largest difference 2.2·10⁻⁶) and the
  extractor outputs (1.6·10⁻⁶).
