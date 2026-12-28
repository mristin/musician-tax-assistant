# Model card: reconciler

Three Fellegi–Sunter pair models used by `Reconciler` (DESIGN.md §7.8). `mtax reconcile
train` counts them in C# on the annotation fields of `train`; no Python is involved. After
the one-to-one assignment, partial and combined payments are matched by unique subset sums
(D28). Missing values weigh 0 (D31). The previous version (`r1-6e93b6b3668d`, corpus-v2)
is in Git history.

- **Model version**: `r1-89bba99d818b`. **Data**: synthetic `corpus-v3` (generator 2.1.0),
  `train` split (annotation fields). No real document was used. **Date**: 2026-12-28.
- **File**: `model.json` (SHA-256
  `5b7470581bd072b22285fe736569be8e127824a81f85f57401c96295d425be57`). It holds the
  comparisons, the weight of every level and the thresholds.
- **Training pairs** (blocked candidates, match/non-match): evidence 867/97, lines
  10,084/0, payment 3,722/689.
- **Thresholds** (unchanged, chosen on corpus-v1 validation): evidence 0, lines −1,
  payment 0.
- **Truth for correcting documents** (since 2026-12-28): a cancellation or a supplier's
  credit note lists the transaction it corrects next to its own. Training and evaluation
  used to count it as a second copy of the original (same transaction, paid by the
  original's payment). They now use only its own transaction (`OwnTransactions`), so the
  credit note is matched with its refund and not grouped with the invoice.

## Validation (validation + validation_unseen_template)

| Fields | Line pays evidence P / R / F1 |
|---|---|
| annotations | 100.00 / 94.72 / 97.29 (90.44 recall with the old truth) |
| pipeline | 99.68 / 84.01 / 91.17 |

## Benchmark (test splits, 2026-12-28, re-evaluated)

The first test run of this corpus (with the old truth for correcting documents and the
reconciler trained on it) showed evidence grouping recall 92.03 / 71.87 (annotations /
pipeline). That exposed the truth error above; after the fix the model was retrained on
train, checked on validation and run on test once more. The numbers below are from that
second run.

41 archives (worlds) of `test_iid`, `test_unseen_template`, `test_unseen_supplier` and
`test_unseen_joint`: 1,093 invoices and receipts, 5,816 statement lines.

| Task (pairwise) | Annotation fields P / R / F1 | Pipeline fields P / R / F1 |
|---|---|---|
| evidence of one transaction | 100.00 / 96.18 / 98.05 | 100.00 / 74.18 / 85.18 |
| lines of one payment | 100.00 / 100.00 / 100.00 | 100.00 / 98.73 / 99.36 |
| line pays evidence | 99.90 / 91.96 / **95.77** | 99.57 / 75.44 / **85.84** |
| … single payments (recall) | 92.60 | 75.54 |
| … partial payments (recall) | 98.76 | 87.42 |
| … combined payments (recall) | 62.34 | 48.72 |
| transactions counted twice | 11 of 713 | 74 of 714 (21,961.00 EUR) |

With pipeline fields, line pays evidence recall per split: test_iid 87.65, test_unseen_supplier
88.03, test_unseen_template 64.86, test_unseen_joint 61.27. corpus-v2 (pipeline, all four):
87.62.

## Limits

- On layouts the extractor has not seen, a third of the payments stay unmatched (recall
  61–65 %), against 88 % on known layouts. The held-out layouts of corpus-v3 include a
  compact bank statement and hotel folios.
- Combined payments: 62 % recall even with annotation fields on test (77 pairs), 100 % on
  validation (27 pairs). Not analysed yet.
- A part of a partial or combined payment must be linked by a readable name or by the
  document number in the reference.
- Overpayments followed by a refund are not modelled as a sum.
- The synthetic line pairs contain no hard non-matches. Real statements with two equal
  payments on the same day would be merged.
- Cash payments have no statement line, so the receipt stays unmatched by design.
- Double counting with pipeline fields comes from extraction errors in one of the copies.
