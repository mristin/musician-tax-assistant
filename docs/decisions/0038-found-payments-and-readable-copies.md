# D38: A found payment is never "missing"; strong links first in sums; the readable copy counts

**Context.** On corpus-v4 test the input VAT of the tax draft deviated by 19.4 % (S21).
Broken down per document (`dev/training/vat_errors.py` on the `--details` file of
`mtax tax eval`), 6,817 of the 7,750 EUR came from six invoices that the pipeline left out
as "no payment found" although the payment was on the statements; two of them, instrument
purchases of 32,487 and 9,823 EUR, made 6,758 EUR. On `validation_unseen_template` the
largest item (179 EUR) was of the same kind. The causes, each in code that does not depend
on the split:

1. A long date wrapped in a narrow statement column ("15." / "November" / "2026") was tagged
   as three entities, none of which reads as a date alone, so the line had no booking date.
   The payment was matched, but `PaymentFacts` gave no date, and `StatementCoverage` then
   reported the invoice as unpaid (D29), so the draft left it out.
2. Three instalments of an invoice were among the parts the subset search (D28) did not
   see: it took the 12 linked candidates closest in time, and a dozen transfers to a
   namesake ("Florian Baumann" against "Tonladen Baumann e.K.": one shared token, a weak
   link) were closer than the second and third instalment.
3. An invoice whose gross was not read (net and VAT were) had no amount for reconciliation,
   so no payment was a candidate.

The breakdown of the train split showed a fourth cause, in the metric's truth as well as in
the pipeline: when a severely degraded copy and its original fall into one group, the
draft counted the one with the smaller id. If that was the copy whose totals are
illegible, the whole transaction was left out with "no amount". In the truth draft this
removed, for example, a 16,463 EUR instrument invoice from one train archive; correcting it
alone lowers the input VAT error of the unchanged pipeline on train from 4.09 % to 0.50 %.

**Decision.**
- `Decoder`: when no single entity of a table cell parses, the cell's entities are read
  together, top to bottom.
- `PaymentFacts` records whether a payment was matched (`Matched`); `StatementCoverage`
  gives such a document the status `Unknown` (dated by its document date) instead of
  `NotFound`, even if the matched line has no readable date.
- `Reconciler.SumMatches` orders candidates by link strength first (the name matches, or
  the reference holds the number), then by distance in time. The cap of 12 stays.
- `Evidence.Of` uses net + VAT as the gross when the gross was not read (as the tax draft
  already does). The reconciler was retrained, as this adds a few training pairs.
- `TaxDraftBuilder` counts, among equally reviewed documents of one group, the first that
  has amounts, then the first that has a date, then the smallest id.

Not changed: purpose errors (a laptop read as an instrument), receipts whose amount or date
the extractor misses, and an invoice with two totals whose VAT the extractor reads as
ambiguous. These are model errors, measured but not tuned here.

**Consequences.** Input VAT error, "before" with the corrected truth: `validation` 1.08 %
(unchanged), `validation_unseen_template` 4.87 → 1.36 %, train 0.50 → 0.19 %, calibration
0.04 % (unchanged). On corpus-v4 test, re-evaluated after the test had been used:
19.31 → 2.30 % (19.38 % as first reported, with the old truth); output VAT 2.01 → 0.73 %,
gross 13.16 → 4.78 %. Payment recall with pipeline fields rises on train (88.77 →
89.55 %) and `validation_unseen_template` (93.92 → 94.73 %) at equal precision. The metric
stays an error over archives, so a left-out original and its counted copy cancel.
Reversible; no model besides the reconciler was retrained.
