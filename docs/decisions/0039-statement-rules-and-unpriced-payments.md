# D39: Statement lines read for unseen layouts; evidence without a comparable amount takes its one linked transfer

**Context.** On corpus-v4 `test_unseen_template` 72.9 % of the payment pairs were found with
pipeline fields and 89.2 % with annotation fields (S22). The held-out compact statement
prints no reference column. `validation` and `validation_unseen_template` hold out no
statement layout, so they cannot show this. Decisions were therefore made on a new
leave-family-out check over the four train statement families
(`dev/training/lofo_payments.py`, EVALUATION.md): for each family, the extractor
(`train_extractor.py --exclude-family`) and the reconciler (`mtax reconcile train
--exclude-family`) are trained without it, and the payment pairs on its statements are
scored on train. `mtax reconcile eval --details` and `dev/training/payment_misses.py`
give every missed pair its first cause. Before this change the check found 83.9 % of the
5,066 true pairs (annotation fields: 95.1 %). By far the largest losses were in reading the
statement lines of the held-out layout, not in the reconciler:

1. A layout that prints the booking and the value date side by side ("03.01.2026
   03.01.2026") was tagged as one date entity of two dates, which does not parse: every
   line lost its date (`statement_export` held out: 140 pairs).
2. A running balance column was taken for the amount column, or both were tagged and each
   gave a row of its own (`statement_export`: 92 pairs).
3. A layout that stacks name and purpose put the document number into the counterparty
   and name fragments ("GmbH", "KG Walter KG") into the reference. The reference then
   "did not contain the number" (weight −8.25) and the names compared as "some"
   (`statement_blocks`: 124 pairs).
4. On degraded copies OCR drops the minus sign or reads a speck after the amount
   ("466.48."). A sign-flipped line did not group with its copies, and the evaluation
   did not align it with its printed line.

With annotation fields the misses on the compact statement were mostly evidence that has
no amount comparable with a transfer: foreign-currency invoices paid in euros (25 of 55
pairs on `test_unseen_template`) and documents whose amount is illegible (16). Elsewhere
such evidence is linked by the number in the reference; without that column nothing links
it.

**Decision.**
- `Decoder`: a booking-date cell whose text reads only as its space-separated parts gives
  one date when the parts agree (ambiguous otherwise). A trailing full stop after an amount
  is dropped. When the tagged amounts of consecutive printed lines differ by an amount
  printed on the later line (≥ 60 % of the lines, ≥ 2 checks), they are a running
  balance: each line's amount is the difference of its balance and the previous one (the
  opening balance for the first), with the printed amount as evidence; two anchors on one
  line make one line; the review says `amount_from_balance:statement_lines`.
- `Reconciler`: line pairs are blocked and compared on the absolute amount. The number
  counts as "in the reference" when it is in counterparty + reference; a reference whose
  words all occur in the names (and that has no digit) is treated as missing rather than
  as "no number"; words with digits are left out of name comparisons. After the
  one-to-one and subset passes, evidence whose amount cannot be compared with any
  transfer (no amount, or a foreign currency against a euro line) takes the one unmatched
  transfer strongly linked to it (name match, or the number) within the window and scored
  at or above the threshold; with several candidates, or one transfer two such groups
  could take, nothing is matched.
- Evaluation: an extracted line is aligned with its printed line by equal amount and date,
  then equal amount without the sign and equal date, then equal amount.
- The reconciler was retrained (`r1-124f6ac16538`; only the weight of reference `no`
  moved, −8.25 → −8.17). The extractor and the classifier are unchanged. The generator is
  unchanged.

Rejected: a "reference without a digit is missing" rule. It recovered the split columns
as well, but on train with annotation fields it matched private purchases ("Drogerie",
"Miete Wohnung") to receipts of the same amount (15 false pairs against 5 before; the
rule taken gives 6).

**Consequences.** Leave-family-out check, true pairs found with pipeline fields, before →
after: `statement_export` 33.7 → 81.1 % (false pairs 52 → 2), `statement_blocks` 64.9 →
91.1 %, `statement_list` 89.9 → 90.5 %, `statement_boxed` 90.9 → 91.6 %; together 83.9 →
90.4 %. `validation` and `validation_unseen_template` are unchanged on every
reconciliation measure (their statement layouts are read without these rules; the running
balance rule never fires on them). On corpus-v4 `test_unseen_template`, re-evaluated (test
already used): see EVALUATION.md and docs/progress/followups-2026-12-29-payments-unseen.md.
Foreign-currency invoices matched this way are converted by their booked euro amount
(D27). Not addressed: a second transfer for evidence already matched (refunds and refunds
of overpayments, the largest remaining cause with annotation fields), illegible lines,
statements read as invoices, and document dates swallowed by the number in the held-out
hotel folio. Reversible.
