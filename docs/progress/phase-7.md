# Progress report: Phase 7 (reconciliation)

Date: 2026-12-27. State: DESIGN.md §7.8 is implemented and measured on Linux.
Nothing is committed. The model card is
[models/reconciler/README.md](../../models/reconciler/README.md).

## Results (synthetic corpus-v1, pairwise F1)

| Task | Validation, annotations | Validation, pipeline | Test, annotations | Test, pipeline |
|---|---:|---:|---:|---:|
| evidence of one transaction | 96.94 | 97.46 | 99.00 | 95.52 |
| lines of one payment | 100.00 | 98.14 | 99.66 | 97.50 |
| line pays evidence | 94.04 | 92.41 | 95.26 | 89.76 |
| transactions counted twice | 3 / 123 | 2 / 123 | 2 / 377 | 12 / 377 |

Precision is 98–100 % throughout; the losses are in recall.

## Error analysis (test, for the next iteration)

- Payment recall: partial and combined payments (D25) and blocking misses (payments more
  than 180 days after the document, or amounts that differ by more than 1 % without a
  number in the reference).
- With pipeline fields, double counting rises from 2 to 12 transactions (2,078.57 EUR):
  a copy whose number, amount or date was misread no longer joins its group. Such cases
  should go to review when a document's issuer and amount are close to an existing group's.

## Not done / open

- A subset-sum pass for partial and combined payments.
- No hard non-matching statement lines in the synthetic data (see model card).
