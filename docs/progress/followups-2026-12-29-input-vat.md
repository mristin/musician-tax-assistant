# Progress report: input VAT error (TODO.md S21)

Date: 2026-12-29. State: S21 is done. Four causes found and fixed in code (D38), the
reconciler retrained on unchanged data; no other model was retrained and no corpus
generated.

## The problem

On corpus-v4 test (S16) the input VAT (Vorsteuer) of the tax draft deviated by 19.38 %
(output VAT 2.01 %, gross 13.34 %). On the validation splits it was 1.08 % (`validation`)
and 5.14 % (`validation_unseen_template`).

The measure is Σ over archives |pipeline input VAT − truth input VAT| / Σ truth input VAT.
The truth draft is built from the annotations, the generator's transactions and the real
payment dates, with the same `TaxDraftBuilder` as the pipeline. The base is not small:
11,898 EUR on `validation`, 5,156 EUR on `validation_unseen_template`, 40,002 EUR on test,
88,620 EUR on train. Errors of two documents of one archive cancel (an original left out,
its unmerged copy counted).

## Method

`mtax tax eval --details` writes each document's contribution to both drafts.
`dev/training/vat_errors.py` (new) attributes the differences by document and by the
first cause found. Decisions were checked on `validation`, `validation_unseen_template`,
`calibration` and `train` (pipeline fields on train are optimistic for extraction, but the
changes are in matching and drafting logic). The corpus-v4 test was read for diagnosis
only; its numbers below are re-evaluations of a used test.

## Breakdown before the fix (corpus-v4 test, diagnosis)

Sum of the absolute per-document differences (8,026 EUR; 7,723 EUR over archives, with the
corrected truth of fix 4 below), by the first cause found:

| Cause | Documents | Input VAT, EUR |
|---|---:|---:|
| Left out by the pipeline as "no payment found", although paid | 6 | 6,816.85 |
| Truth "mixed purpose" (split by hand), pipeline a single purpose | 2 | 634.18 |
| Copy and original not grouped, or the other copy counted (mostly cancel) | 19 | 241.13 |
| Receipt or invoice amount or date not read by the pipeline | 9 | 141.39 |
| Truth "no payment found" or "no amount", pipeline counted | 3 | 100.17 |
| Class (receipt or invoice read as unknown or as the other) | 6 | 51.53 |
| Purpose without a position, amounts | 3 | 40.81 |

Two instrument invoices (32,487 and 9,823 EUR gross) made 6,758 EUR. On
`validation_unseen_template` the largest item (179 EUR of 265 EUR) was of the same kind;
on `validation` the largest (102 EUR) is an invoice with two totals.

## Root causes and fixes (D38)

1. **Wrapped statement dates.** A statement layout prints long dates ("15. November
   2026") in a narrow column, so they wrap over three lines. The tagger marks the three
   parts as separate entities; none reads as a date, so the line had no booking date. The
   payment was matched, but without a date `StatementCoverage` called the invoice unpaid
   (D29) and the draft left it out. Fixes: `Decoder` reads a cell's entities together when
   none parses alone; a matched payment without a readable date gives the status `Unknown`
   (dated by the document) instead of `NotFound`.
2. **Instalments behind a namesake.** Three instalments of 10,828.98 EUR to "Tonladen
   Baumann e.K." were not among the 12 candidates of the subset search (D28): a dozen
   transfers to "Florian Baumann" share one name token (a weak link) and were closer in
   time. The search now tries strong links (name matches, or the number in the reference)
   first.
3. **Gross not read.** Net and VAT were read, the gross was not; reconciliation had no
   amount and found no candidate. `Evidence.Of` now uses net + VAT (as the draft already
   did). The reconciler was retrained (`r1-566e64585cbe`; a few more training pairs, weights
   moved by at most 0.5).
4. **The unreadable copy counted (truth and pipeline).** Within one group the draft
   counted the document with the smallest id. When that was a severely degraded copy whose
   totals are illegible, the transaction dropped out with "no amount"; on train this
   removed a 16,463 EUR invoice from the truth. The draft now prefers the copy with amounts,
   then with a date. This changes the truth of the measure, so "before" numbers below are
   given with the corrected truth as well.

Not fixed (model errors, no validation signal to tune on):
- Purpose: a laptop and a studio monitor (mixed use, to be split by hand) read as
  instrument and software on test (634 EUR). `validation` and `validation_unseen_template`
  have no such error (21 mixed-purpose documents, all right).
- Receipts whose amount or date the extractor misses, and copies not grouped because
  their fields differ after OCR (these mostly cancel within the archive).
- An English invoice with two totals ("Amount due" and "Balance"): the VAT is read as
  ambiguous between the VAT and the amount due, the gross as the balance; the checks find
  no consistent reading, so the VAT counts as 0 (102 EUR on `validation`).
- On train, six documents count in the pipeline although the truth has "no amount": their
  annotations mark the totals as illegible, but OCR read them (165 EUR).

## Results

Input VAT, relative error over archives. "Before" is the S16 code and models; "before,
corrected truth" is the same pipeline with fix 4 applied to both drafts. The base is the
truth input VAT with the corrected truth.

| Split | Base (EUR) | Before | Before, corrected truth | After |
|---|---:|---:|---:|---:|
| `validation` | 11,898 | 1.08 % | 1.08 % | 1.08 % |
| `validation_unseen_template` | 5,156 | 5.14 % | 4.87 % | **1.36 %** |
| `calibration` | 13,390 | 0.12 % | 0.04 % | 0.04 % |
| `train` | 88,620 | 4.09 % | 0.50 % | **0.19 %** |
| test, re-evaluated (test already used) | 40,002 | 19.38 % | 19.31 % | **2.30 %** |

Other measures, before (tax measures with the corrected truth) → after:

| Measure | `validation_unseen_template` | train | test, re-evaluated |
|---|---|---|---|
| Output VAT error | 0.00 → 0.00 % | 7.95 → 5.47 % | 2.01 → 0.73 % |
| Gross error (exact positions) | 2.20 % (93.59 %) → 0.79 % (96.15 %) | 2.53 % (95.18 %) → 1.83 % (95.71 %) | 13.16 % (82.80 %) → 4.78 % (84.52 %) |
| Payments, pipeline fields, recall (precision) | 93.92 → 94.73 % (100 %) | 88.77 → 89.55 % (99.67 %) | 84.29 → 85.51 % (99.56 → 99.57 %) |
| Payments, annotation fields, recall | 95.15 → 95.15 % | 95.74 → 95.94 % | 91.39 → 92.69 % |
| Extraction F1, all values | 97.51 → 97.63 | — | 96.33 → 96.41 |

`validation` is unchanged on every measure. On test, partial payments are now found at
95.9 % recall with pipeline fields (89.7 % before) and 100 % with annotation fields (92.0 %).

## Remaining

- The remaining test input VAT error (920 EUR) is two purpose errors (634 EUR), copies not
  grouped and receipts not read; none is in matching or drafting logic.
- The output VAT error on train (5.47 %) is higher than on the other splits; it was not
  examined here (S21 is about input VAT).
- A fresh test of these changes needs a new corpus; S22–S24 change models too, so one
  corpus-v5 test after them is enough.
