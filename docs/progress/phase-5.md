# Progress report: Phase 5 (constraints)

Date: 2026-12-27. State: milestones 1–3 of DESIGN.md §7.6.6 are implemented and measured
on Linux with the shipped extractor `m1-18d791c7803d`. Nothing is committed.

## Milestones

| # | Milestone | State |
|---|---|---|
| 1 | Checks over integer minor units, unit tests, checks on the annotation fields (none may fail) | done: 0 failures on 2,393 consistent train annotations and on validation |
| 2 | Choosing readings among the extractor's alternatives, decisions, `mtax check file` | done (D23: exact enumeration) |
| 3 | `mtax check eval` on validation, test once, docs | done |

## Results (synthetic corpus-v1)

| | Train | Validation | Test (once) |
|---|---:|---:|---:|
| Header and cell F1 before → after the checks | 97.43 → 97.43 | 96.66 → 96.66 | 94.22 → 94.23 |
| Readings replaced (correct) | 0 | 0 | 4 (4) |
| Deliberately inconsistent documents | 21 | 1 | 10 |
| Conflict precision / recall | 40.00 / 85.71 | 25.00 / 100.00 | 1.75 / 10.00 |
| Consistent documents with a conflict from extraction errors | 27 | 3 | 54 |

The checks are mainly a **review signal**: a conflict on a consistent document almost
always means an extraction error (OCR dropped a digit, an illegible total was read). The
right reading is rarely among the alternatives, so the checker abstains far more often
than it decides. Every decision it made on test was correct.

## Error analysis (test, for the next iteration)

- **Recall of deliberate inconsistencies is low on test** (1 of 10). The inconsistent
  test documents are receipts whose VAT differs from the rate by 1–2 minor units, and the
  per-line rounding tolerance absorbs that. Train had larger mismatches. A tighter
  tolerance needs the rounding level to be known; that is a design question.
- **3 consistent test annotations failed `vat_rate`**: an unseen invoice family with a
  zero-rated group, where the VAT was 6.7 % of the net, below the 7 % lower bound for
  several groups. **Fixed after the test run** (with several groups only the 19 % upper
  bound holds). Train and validation were re-checked (still 0 failures); the test
  numbers above are from before the fix and were not re-measured.

## Problems found and fixed on the way

- Discounts: a document discount is printed outside the line table and is not a field,
  and line discounts lower the total below quantity × price. Both made correct
  annotations fail; the checks now accept a smaller total of the same sign.
- Per-line rounding makes the VAT total deviate from the rate by up to half a minor
  unit per line; the tolerance now grows with the number of lines.

## Not done / open

- Table cells (line totals, statement amounts) are checked but not re-read.
- No VAT rate other than 7 % and 19 % (German rates) is known. Foreign currencies are
  not rate-checked.
