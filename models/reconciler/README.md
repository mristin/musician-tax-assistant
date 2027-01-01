# Model card: reconciler

Three Fellegi–Sunter pair models used by `Reconciler` (DESIGN.md §7.8). `mtax reconcile
train` counts them in C# on the annotation fields of `train`; no Python is involved. After
the one-to-one assignment, partial and combined payments are matched by unique subset sums
(D28), strong links first (D38); evidence without an amount comparable with a transfer then
takes its one strongly linked transfer (D39). Missing values weigh 0 (D31). The previous
versions (`r1-124f6ac16538`, corpus-v4 after S22; `r1-566e64585cbe`, S21;
`r1-ca989f855256`, corpus-v4 before S21; `r1-89bba99d818b`, corpus-v3) are in Git history.

- **Model version**: `r1-7ff4761d4abb`. **Data**: synthetic `corpus-v5` (generator 2.3.0),
  `train` split (annotation fields). No real document was used. **Date**: 2026-12-29.
- **File**: `model.json` (SHA-256
  `469b8b318f9240d77210a1eafabff2c6ff6bd820dc9a3b207bbd990226818579`). It holds the
  comparisons, the weight of every level and the thresholds.
- **Training pairs** (blocked candidates, match/non-match): evidence 1,181/146, lines
  13,481/6, payment 4,865/649. Comparisons and rules are those of S22 (D38, D39); only the
  counts come from the new train split.
- **Thresholds** (unchanged, chosen on corpus-v1 validation): evidence 0, lines −1,
  payment 0.
- **Truth for correcting documents** (since 2026-12-28): a cancellation or a supplier's
  credit note lists the transaction it corrects next to its own. Training and evaluation
  used to count it as a second copy of the original (same transaction, paid by the
  original's payment). They now use only its own transaction (`OwnTransactions`), so the
  credit note is matched with its refund and not grouped with the invoice.

## Validation

| Split | Fields | Line pays evidence P / R / F1 |
|---|---|---|
| `validation` | annotations | 100.00 / 95.64 / 97.77 |
| `validation` | pipeline | 100.00 / 93.10 / 96.43 |
| `validation_unseen_template` | annotations | 100.00 / 97.94 / 98.96 |
| `validation_unseen_template` | pipeline | 100.00 / 93.99 / 96.90 |
| `calibration` | annotations | 100.00 / 96.36 / 98.14 |
| `calibration` | pipeline | 99.85 / 92.77 / 96.18 |

**Leave-family-out check (S22, D39, corpus-v4).** Each train statement family held out from the
extractor and the reconciler in turn; share of the true pairs on its statements found with
pipeline fields (annotation fields unchanged): `statement_export` 33.7 → 81.1 %,
`statement_blocks` 64.9 → 91.1 %, `statement_list` 89.9 → 90.5 %, `statement_boxed`
90.9 → 91.6 %; all 83.9 → 90.4 % of 5,066 pairs.

## Benchmark (test splits, run once, 2026-12-29)

42 archives (worlds) of `test_iid`, `test_unseen_template`, `test_unseen_supplier` and
`test_unseen_joint` of corpus-v5.

| Task (pairwise) | Annotation fields P / R / F1 | Pipeline fields P / R / F1 |
|---|---|---|
| evidence of one transaction | 100.00 / 96.74 / 98.34 | 100.00 / 93.88 / 96.84 |
| lines of one payment | 100.00 / 99.83 / 99.91 | 100.00 / 98.42 / 99.21 |
| line pays evidence | 100.00 / 94.86 / **97.36** | 99.68 / 92.14 / **95.76** |
| … single payments (recall) | 96.73 | 94.40 |
| … partial payments (recall) | 93.33 | 91.60 |
| … combined payments (recall) | 66.67 | 55.56 |
| transactions counted twice | 10 of 712 | 16 of 714 (11,004.76 EUR) |

Line pays evidence recall per split (pipeline / annotations): test_iid 95.76 / 97.64,
test_unseen_supplier 89.34 / 95.62, test_unseen_template 83.70 / 86.80 (precision 98.85 /
100), test_unseen_joint 96.96 / 98.20.

corpus-v4 (same held-out families, other worlds), pipeline fields: line pays evidence F1
91.29 as first run (`r1-ca989f855256`; recall 84.29 %, on test_unseen_template 72.94 %), 93.27
re-evaluated after S21 and S22 (`r1-124f6ac16538`, test already used; test_unseen_template
78.97 %); with annotation fields 95.42 → 97.45. Combined payments then: 94.6 / 90.8 %
recall (annotations / pipeline). corpus-v3 (`r1-89bba99d818b`), pipeline: 75.44 overall.

## Limits

- On `test_unseen_template` 83.7 % of the payment pairs are found with pipeline fields
  on corpus-v5 (corpus-v4: 72.9 % as first run, 79.0 % re-evaluated) and 86.8 % with
  annotation fields. Not analysed yet on corpus-v5; on corpus-v4 what was left were
  compact statements read as invoices, folio dates swallowed by the number, lines OCR read
  wrongly, illegible lines, and refunds (below).
- Combined payments: 66.7 % recall with annotation fields on corpus-v5 test (31 of 93
  pairs missed), against 94.6 % on corpus-v4; not analysed yet.
- A second transfer for evidence already matched (a refund, or the refund of an
  overpayment) is never matched: the assignment is one-to-one. It is the largest cause
  left with annotation fields (99 of the 5,066 train pairs).
- Evidence without a comparable amount (foreign currency against a euro statement, no
  amount read) is matched only when exactly one strongly linked transfer is in the window
  (D39); a supplier with several transfers in that time stays unmatched.
- A part of a partial or combined payment must be linked by a readable name or by the
  document number in the reference.
- The synthetic line pairs contain no hard non-matches. Real statements with two equal
  payments on the same day would be merged.
- Cash payments have no statement line, so the receipt stays unmatched by design.
- Double counting with pipeline fields comes from extraction errors in one of the copies.
