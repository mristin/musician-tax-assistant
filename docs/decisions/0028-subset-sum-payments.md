# D28: Partial and combined payments are matched by unique subset sums after the 1:1 pass

**Context.** D25 assigns payments one-to-one. Instalments (one invoice, 2–3 transfers),
collective transfers (one transfer, 2–3 invoices) and deposits were unmatched. Under cash
accounting (EÜR) their income or expense then went missing, or fell into the wrong year.

**Decision.** After the greedy pass, `Reconciler.SumMatches` looks for sums among the parts
still unmatched:
- it extends a 1:1 match whose amounts differ by parts that make up the remainder;
- it covers an evidence group with 2–3 lines that sum exactly to its gross;
- it covers a line with 2–3 evidence groups.

Every part must be linked to its counterpart: the counterparty name matches at least partly,
or the document number is in the reference, and the dates fall in the payment window. The
subset must be unique among at most 12 candidates, or nothing is matched. Matches carry
their kind (`one_to_one`, `partial`, `combined`); the evaluator reports recall by kind.

**Consequences.** On corpus-v1 validation+calibration, with annotated fields, payment-pair F1
rose from 94.0 to 96.8, at 100 % precision. With pipeline fields it is 92.7. Ambiguous
subsets stay unmatched and are flagged for review rather than guessed. Reversible.
