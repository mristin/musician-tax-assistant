# Model card: reconciler

Three Fellegi–Sunter pair models used by `Reconciler` (DESIGN.md §7.8). They are counted in
C# by `mtax reconcile train` on the annotation fields of `train`; no Python is involved.

- **Model version**: `r1-de2eef3ddea1`. **Data**: synthetic `corpus-v1`, `train` split
  (annotation fields). No real document was used. **Date**: 2026-12-27.
- **File**: `model.json` (SHA-256 `604d6787aeb7236d8cb9c3e576e8761ab756783ab716f70f3ef940880affaf7a`):
  the comparisons, the weight of every level, and the thresholds.
- **Training pairs** (blocked candidates, match/non-match): evidence 714/54, lines
  6,972/0, payment 2,396/333. The line model never saw a non-match: on synthetic data,
  equal amount and date on two statements always means the same payment.
- **Thresholds** (validation; best F1, ties nearest 0): evidence 0, lines −1, payment 0.

## Benchmark (test splits, run once, 2026-12-27)

23 archives (worlds) of `test_iid`, `test_unseen_template`, `test_unseen_supplier` and
`test_unseen_joint`: 614 invoices and receipts, 3,055 statement lines.

| Task (pairwise) | Annotation fields P / R / F1 | Pipeline fields P / R / F1 |
|---|---|---|
| evidence of one transaction | 100.00 / 98.02 / 99.00 | 100.00 / 91.42 / 95.52 |
| lines of one payment | 99.32 / 100.00 / 99.66 | 98.88 / 96.16 / 97.50 |
| line pays evidence | 100.00 / 90.96 / 95.26 | 98.21 / 82.65 / 89.76 |
| transactions counted twice | 2 of 377 | 12 of 377 (2,078.57 EUR) |

Validation, for comparison: line pays evidence F1 94.04 with annotation fields, 92.41 with
pipeline fields.

## Limits

- Partial and combined payments are not matched in full (one-to-one assignment, D25).
- The synthetic line pairs contain no hard non-matches. Real statements with two equal
  payments on the same day (two identical tickets) would be merged; the weights need real
  data before they can be trusted.
- Cash payments have no statement line, so the receipt stays unmatched by design.
- Double counting with pipeline fields comes from extraction errors in the number,
  amount or date of one of the copies.
