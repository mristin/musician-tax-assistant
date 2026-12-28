# Model card: reconciler

Three Fellegi–Sunter pair models used by `Reconciler` (DESIGN.md §7.8). `mtax reconcile
train` counts them in C# on the annotation fields of `train`; no Python is involved. After
the one-to-one assignment, partial and combined payments are matched by unique subset sums
(D28). Missing values weigh 0 (D31). The previous version (`r1-89bba99d818b`, corpus-v3)
is in Git history.

- **Model version**: `r1-ca989f855256`. **Data**: synthetic `corpus-v4` (generator 2.2.0),
  `train` split (annotation fields). No real document was used. **Date**: 2026-12-28.
- **File**: `model.json` (SHA-256
  `de38843b3bdbfae2e17baef0e7d7c758d6a36027bda0896433b7080119dfe530`). It holds the
  comparisons, the weight of every level and the thresholds.
- **Training pairs** (blocked candidates, match/non-match): evidence 1,146/241, lines
  13,874/0, payment 4,962/823.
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
| `validation` | annotations | 95.85 / 100.00 / 97.88 |
| `validation` | pipeline | 95.71 / 97.10 / 96.40 |
| `validation_unseen_template` | annotations | 100.00 / 95.15 / 97.52 |
| `validation_unseen_template` | pipeline | 100.00 / 93.92 / 96.86 |

## Benchmark (test splits, run once, 2026-12-28)

42 archives (worlds) of `test_iid`, `test_unseen_template`, `test_unseen_supplier` and
`test_unseen_joint` of corpus-v4: about 1,130 invoices and receipts, 5,800 statement lines.

| Task (pairwise) | Annotation fields P / R / F1 | Pipeline fields P / R / F1 |
|---|---|---|
| evidence of one transaction | 100.00 / 95.59 / 97.75 | 98.67 / 86.07 / 91.94 |
| lines of one payment | 100.00 / 100.00 / 100.00 | 99.86 / 96.93 / 98.38 |
| line pays evidence | 99.82 / 91.39 / **95.42** | 99.56 / 84.29 / **91.29** |
| … single payments (recall) | 91.19 | 83.56 |
| … partial payments (recall) | 92.00 | 89.73 |
| … combined payments (recall) | 94.60 | 90.77 |
| transactions counted twice | 11 of 732 | 34 of 734 (9,436.00 EUR) |

Line pays evidence recall per split (pipeline / annotations): test_iid 91.87 / 95.22,
test_unseen_supplier 85.48 / 93.36, test_unseen_template 72.94 / 89.23,
test_unseen_joint 87.62 / 87.28. corpus-v3 (`r1-89bba99d818b`, same held-out families,
other worlds), pipeline: 75.44 overall, 64.86 and 61.27 on the two unseen-template splits,
21,961.00 EUR counted twice.

## Limits

- On `test_unseen_template` a quarter of the payments stay unmatched with pipeline fields
  (recall 72.9 % against 89.2 % with annotation fields). The held-out compact bank statement
  prints no reference column, so even with annotation fields some lines cannot be linked.
- Combined payments: 62 % recall with annotation fields on corpus-v3 test, 94.6 % on
  corpus-v4 test; the small counts (70–77 pairs) leave this uncertain.
- A part of a partial or combined payment must be linked by a readable name or by the
  document number in the reference.
- Overpayments followed by a refund are not modelled as a sum.
- The synthetic line pairs contain no hard non-matches. Real statements with two equal
  payments on the same day would be merged.
- Cash payments have no statement line, so the receipt stays unmatched by design.
- Double counting with pipeline fields comes from extraction errors in one of the copies.
