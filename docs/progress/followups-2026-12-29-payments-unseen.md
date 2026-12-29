# Progress report: payment matching on unseen layouts (TODO.md S22)

Date: 2026-12-29. State: S22 is done. Three decoder rules for statement lines, a sign-free
line grouping, a reconciler comparison robust to split name and purpose columns, and a
last matching pass for evidence without a comparable amount (D39). The reconciler was
retrained; the extractor, the classifier and the generator are unchanged; no corpus was
generated.

## The problem

On corpus-v4 `test_unseen_template` (S16) 72.9 % of the payment pairs were found with
pipeline fields and 89.2 % with annotation fields; after S21, re-evaluated, 74.19 % and
90.04 %. The held-out compact bank statement (`statement_compact`) prints no reference
column. `validation` and `validation_unseen_template` hold out no statement layout (both
use the boxed and the list statement), so they could not show the problem.

## Method

- `mtax reconcile eval --details <file.jsonl>` (new) writes one row per true payment pair
  of the annotations (the invoice or receipt, the printed line, what the pipeline read for
  both, whether the pair was found and what took the match instead) and one row per false
  match. `dev/training/payment_misses.py` (new) joins a pipeline and an annotation file
  and gives every missed pair its first cause.
- Leave-family-out check (EVALUATION.md, `dev/training/lofo_payments.py`): each of the four
  train statement families (`statement_boxed`, `statement_list`, and the variety families
  `statement_blocks`, `statement_export`) held out in turn from the extractor
  (`train_extractor.py --exclude-family`, new) and from the reconciler
  (`mtax reconcile train --exclude-family`, new); the pairs on its statements are scored
  on train. This, `validation`, `validation_unseen_template`, calibration and train were
  the decision basis. The corpus-v4 test was read for diagnosis only; its numbers below are
  re-evaluations of a used test.
- The reported pipeline recall counts pairs between what the pipeline took as evidence
  and the lines it aligned with a printed line. On `test_unseen_template` two compact
  statements read as invoices add 83 false "pairs" (their transactions against every line
  of the other statements). The share of the true pairs found is reported next to it.

## Causes before the fix

**Leave-family-out check** (S21 code and models, all four folds, 5,066 true pairs; 83.89 %
found with pipeline fields, 95.1 % with annotation fields). Missed pairs by first cause:

| Cause | Pairs | Where |
|---|---:|---|
| Statement line: amount not read or wrong (no extracted line with the printed amount) | 194 | `statement_export` 92 (balance column taken for the amount), others OCR |
| Statement line: booking date not read | 176 | `statement_export` 140 (booking and value date in one entity) |
| Statement line: number read into the counterparty, name fragments into the reference | 124 | `statement_blocks` |
| Second transfer for matched evidence (refund, refund of an overpayment), annotation fields too | 99 | all |
| Printed line illegible (annotation) | 45 | boxed, list |
| Evidence or line matched to another (annotation fields too) | 44 | all |
| Evidence without an amount, nothing else links it (annotation fields too) | 32 | all |
| Reconciler (both sides read as annotated) | 26 | |
| Evidence date / number / gross not read | 24 / 20 / 18 | |
| Outside the date window (annotation) | 10 | |
| Statement read as another class | 4 | |

**corpus-v4 `test_unseen_template`** (diagnosis, test already used; 498 true pairs; 83.13 %
found with pipeline fields, 88.96 % with annotation fields):

| Cause | Pairs |
|---|---:|
| Foreign-currency invoice paid in euros, no reference column (annotation fields too) | 25 |
| Statement read as an invoice (two severely degraded compact statements) | 9 |
| Hotel folio (held out): document date swallowed by the number, copies not grouped | 8 |
| Statement line amount misread on a degraded copy (lost minus sign, "466.48.") | 8 |
| Evidence gross not read | 7 |
| Printed line illegible (annotation) | 6 |
| Refund of a purchase already matched (annotation fields too) | 6 |
| Statement line date misread | 5 |
| Evidence without an amount (annotation fields too) | 4 |
| Reconciler: a sign-flipped copy of the line took the match, the other copies were missed | 4 |
| Evidence matched to an equal line on the same day (annotation fields too) | 2 |

On `validation_unseen_template` the 28 misses are 24 with annotation fields too (12 a
receipt matched to an identical line, 6 refunds of overpayments, 4 combined payments
outside the window, 2 evidence without an amount), 2 lines and 2 dates not read. On `validation` 9 pairs are missed (4 gross not read,
3 dates, 1 line, 1 reconciler).

## Fixes (D39)

1. **Repeated booking dates** (`Decoder.Repeated`): a date cell that reads only as its
   space-separated parts gives one date when they agree, else is ambiguous.
2. **Running balance** (`Decoder.RunningBalance`): when the tagged amounts of consecutive
   lines differ by an amount printed on the later line (≥ 60 % of the lines), they are
   the balance column; each line takes the difference of its balance and the previous one
   (the opening balance for the first), with the printed amount as evidence. Two anchors
   on one line give one line. The rule never fires on `validation`,
   `validation_unseen_template` or any test statement with the shipped extractor.
3. **OCR specks and signs**: a trailing full stop after an amount is dropped in the
   decoder; line pairs are blocked and compared on absolute amounts (copies with a lost
   minus sign now group); the evaluation aligns an extracted line with its printed line on
   equal amount without sign and equal date before equal amount alone.
4. **Split name and purpose columns** (`Reconciler.ComparePayment`): the number counts as
   in the reference when it is in counterparty + reference; a reference made only of words
   of the names is treated as missing; words with digits are left out of name comparisons.
   A broader rule (any reference without a digit counts as missing) was rejected: on train
   with annotation fields it matched private purchases ("Drogerie") to receipts of the same
   amount (15 false pairs against 5).
5. **Evidence without a comparable amount** (`Reconciler.UnpricedMatches`): after the
   one-to-one and subset passes, a group with no amount, or only a foreign-currency amount
   against euro lines, takes the one unmatched transfer strongly linked to it (name match
   of the best-read copy, or the number) within the window and scored at or above the
   threshold. Several candidates, or one transfer two groups could take: nothing. A first
   version without the threshold matched a transfer 28 days before an invoice; the
   threshold removed it. The draft converts such a foreign-currency invoice by its booked
   euro amount (D27).

The reconciler was retrained (`r1-124f6ac16538`); only the weight of reference `no`
moved (−8.25 → −8.17).

## Results

True pairs found with pipeline fields (annotation fields in brackets), before → after:

| Check | Before | After |
|---|---:|---:|
| Leave-family-out, `statement_export` | 33.68 % (94.47) | **81.05 %** (94.47) |
| Leave-family-out, `statement_blocks` | 64.89 % (98.00) | **91.11 %** (98.00) |
| Leave-family-out, `statement_list` | 89.85 % (93.99) | 90.52 % (93.99) |
| Leave-family-out, `statement_boxed` | 90.89 % (95.53) | 91.58 % (95.53) |
| Leave-family-out, all 5,066 pairs | 83.89 % (95.08) | **90.35 %** (95.08) |
| `validation` (277) | 96.75 % (100) | 96.75 % (100) |
| `validation_unseen_template` (495) | 94.34 % (95.15) | 94.34 % (95.15) |
| calibration (661) | 91.07 % (93.34) | 91.53 % (93.34) |
| train (5,066) | 90.86 % (95.08) | 91.57 % (95.08) |
| `test_unseen_template`, re-evaluated (498) | 83.13 % (88.96) | **88.96 %** (95.98) |

False matched pairs in the leave-family-out check: 64 → 9 (52 → 2 on `statement_export`).

Reported metric (`mtax reconcile eval`, line pays evidence), before → after:

| Split | Pipeline P / R | Annotations P / R |
|---|---|---|
| `validation` | 95.71 / 97.10 → unchanged | 95.85 / 100.00 → unchanged |
| `validation_unseen_template` | 100.00 / 94.73 → unchanged | 100.00 / 95.15 → unchanged |
| calibration | 99.50 / 93.48 → 99.51 / 93.36 | 100.00 / 94.78 → unchanged |
| train | 99.67 / 89.55 → 99.72 / 89.75 | 99.90 / 95.94 → 99.88 / 95.94 |
| test, re-evaluated | 99.57 / 85.51 → 99.76 / 87.58 (F1 92.01 → 93.27) | 99.83 / 92.69 → 99.83 / 95.18 |
| … `test_iid` | 100.00 / 93.20 → 100.00 / 93.23 | 100.00 / 95.38 → unchanged |
| … `test_unseen_supplier` | 100.00 / 85.48 → unchanged | 100.00 / 93.36 → unchanged |
| … `test_unseen_template` | 99.04 / 74.19 → 99.33 / 78.97 | 99.55 / 90.04 → 99.58 / 97.15 |
| … `test_unseen_joint` | 99.21 / 89.52 → 99.74 / 92.42 | 99.76 / 91.52 → 99.76 / 93.97 |

Calibration recall falls by 0.12 points although three more pairs are found (602 → 605):
the sign-free alignment counts four more true pairs, one of them missed.

Tax draft (`mtax tax eval`): `validation_unseen_template`, calibration and train are
unchanged. On `validation` the gross error stays 0.50 % and the input VAT 1.08 %, but the
share of exact position totals falls from 94.67 to 93.33 %: a receipt copy whose amount
("6,50.") is now read is counted next to its original (+6.50 EUR, the copies are not
grouped). On the test splits, re-evaluated: gross error 4.78 → 4.45 %, exact totals
84.52 → 85.75 %, output VAT 0.73 % and input VAT 2.30 % unchanged.

Extraction (`mtax extract eval`, all values F1): `validation` 97.48 → 97.50,
`validation_unseen_template` 97.63 → 97.63, test re-evaluated 96.41 → 96.40.

## Remaining

- **Second transfers** for evidence already matched (refunds of purchases, refunds of
  overpayments) are the largest cause with annotation fields (99 train pairs, 6 on
  `test_unseen_template`, 6 on `validation_unseen_template`). Matching them needs a
  refund pass and a signed paid amount in `PaymentFacts`; not done here because it changes
  what the draft books.
- Statements read as invoices (9 pairs on `test_unseen_template`), and receipts and
  copies of the held-out hotel folio whose date the tagger takes into the number (11),
  are classifier and extractor errors on one layout.
- Lines OCR reads wrongly on degraded copies (amount or date), and illegible lines.
- In the leave-family-out check the held-out `statement_export` still loses 46 pairs to
  dates and amounts the tagger misses; more statement layout variety in the generator
  (value dates, balances, debit and credit columns) would teach this, for a later
  corpus-v5. The generator was not changed.
- A fresh test of these changes needs a new corpus (planned after S24).
