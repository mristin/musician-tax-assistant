# Model card: reconciler

Three Fellegi–Sunter pair models used by `Reconciler` (DESIGN.md §7.8). `mtax reconcile
train` counts them in C# on the annotation fields of `train`; no Python is involved. After
the one-to-one assignment, partial and combined payments are matched by unique subset sums
(D28), strong links first (D38); evidence without an amount comparable with a transfer then
takes its one strongly linked transfer (D39). Missing values weigh 0 (D31). The previous
versions (`r1-566e64585cbe`, S21; `r1-ca989f855256`, corpus-v4 before S21;
`r1-89bba99d818b`, corpus-v3) are in Git history.

- **Model version**: `r1-124f6ac16538`. **Data**: synthetic `corpus-v4` (generator 2.2.0),
  `train` split (annotation fields). No real document was used. **Date**: 2026-12-29.
- **File**: `model.json` (SHA-256
  `f8f5a44accce60fc129700c9355cf79a833a5dd2569c190566af0b3f86d3221e`). It holds the
  comparisons, the weight of every level and the thresholds.
- **Training pairs** (blocked candidates, match/non-match): evidence 1,146/247, lines
  13,874/0, payment 4,962/831.
- **Retrained on 2026-12-29 (S22, D39)** with unchanged data, because the payment
  comparisons changed: the number counts as in the reference when it is in counterparty +
  reference, a reference made only of words of the names counts as missing, and words with
  digits are left out of name comparisons. Only the weight of reference `no` moved
  (−8.25 → −8.17). In the same change line pairs compare absolute amounts, the unpriced
  pass was added, and the decoder reads repeated booking dates and running balances.
- **Retrained on 2026-12-29 (S21, D38)** with unchanged data: evidence whose gross was not
  read takes net + VAT as its gross; the subset search tries strongly linked parts first,
  and a wrapped booking date is read (`Decoder`).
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
| `validation_unseen_template` | pipeline | 100.00 / 94.73 / 97.29 (before S21: 93.92 / 96.86) |

S22 left both validation splits unchanged (their statement layouts are known). On the train
split (annotation fields / pipeline fields) line-pays-evidence recall is 95.94 / 89.75 %
(S21: 95.94 / 89.55 %) at a precision of 99.88 / 99.72 % (S21: 99.90 / 99.67 %).

**Leave-family-out check (S22, D39).** Each train statement family held out from the
extractor and the reconciler in turn; share of the true pairs on its statements found with
pipeline fields (annotation fields unchanged): `statement_export` 33.7 → 81.1 %,
`statement_blocks` 64.9 → 91.1 %, `statement_list` 89.9 → 90.5 %, `statement_boxed`
90.9 → 91.6 %; all 83.9 → 90.4 % of 5,066 pairs.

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

**Re-evaluated on 2026-12-29 after S21 (test already used, so not a fresh estimate):**
line pays evidence P / R / F1 99.83 / 92.69 / 96.13 with annotation fields and
99.57 / 85.51 / 92.01 with pipeline fields; partial payments 100.00 / 95.89 % recall
(annotations / pipeline), combined 95.95 / 92.31 %, single 91.87 / 84.34 %; lines of one
payment (pipeline) 97.78 % recall. Recall per split, pipeline / annotations: test_iid
93.20 / 95.38, test_unseen_supplier 85.48 / 93.36, test_unseen_template 74.19 / 90.04,
test_unseen_joint 89.52 / 91.52.

**Re-evaluated on 2026-12-29 after S22 (test already used):** line pays evidence P / R / F1
99.83 / 95.18 / 97.45 with annotation fields and 99.76 / 87.58 / 93.27 with pipeline
fields. Recall per split, pipeline / annotations: test_iid 93.23 / 95.38,
test_unseen_supplier 85.48 / 93.36, test_unseen_template 78.97 / 97.15 (precision 99.33 /
99.58), test_unseen_joint 92.42 / 93.97. The reported pipeline recall on
`test_unseen_template` counts 83 pairs of two compact statements read as invoices (their
"transactions" pair with every line of the other statements); of the 498 true pairs,
88.96 % are found with pipeline fields (S21: 83.13 %) and 95.98 % with annotation fields
(S21: 88.96 %).

As run once on 2026-12-28, line pays evidence recall per split (pipeline / annotations):
test_iid 91.87 / 95.22, test_unseen_supplier 85.48 / 93.36, test_unseen_template 72.94 / 89.23,
test_unseen_joint 87.62 / 87.28. corpus-v3 (`r1-89bba99d818b`, same held-out families,
other worlds), pipeline: 75.44 overall, 64.86 and 61.27 on the two unseen-template splits,
21,961.00 EUR counted twice.

## Limits

- On `test_unseen_template` 79.0 % of the payment pairs are found with pipeline fields
  (re-evaluated after S22; 72.9 % as first run, 74.2 % after S21) against 97.2 % with
  annotation fields. What is left: two compact statements read as invoices, document
  dates of the held-out hotel folio swallowed by its number, lines OCR read wrongly,
  illegible lines, and refunds (below).
- A second transfer for evidence already matched (a refund, or the refund of an
  overpayment) is never matched: the assignment is one-to-one. It is the largest cause
  left with annotation fields (99 of the 5,066 train pairs).
- Evidence without a comparable amount (foreign currency against a euro statement, no
  amount read) is matched only when exactly one strongly linked transfer is in the window
  (D39); a supplier with several transfers in that time stays unmatched.
- Combined payments: 62 % recall with annotation fields on corpus-v3 test, 94.6 % on
  corpus-v4 test; the small counts (70–77 pairs) leave this uncertain.
- A part of a partial or combined payment must be linked by a readable name or by the
  document number in the reference.
- The synthetic line pairs contain no hard non-matches. Real statements with two equal
  payments on the same day would be merged.
- Cash payments have no statement line, so the receipt stays unmatched by design.
- Double counting with pipeline fields comes from extraction errors in one of the copies.
