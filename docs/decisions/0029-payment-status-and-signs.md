# D29: Unpaid documents and cancellations are decided in the tax draft, not by a model

**Context.** On corpus-v1 the draft overstated income by 43 %. Unpaid invoices were counted
on their document date, and Storno invoices were added instead of subtracted.

**Decision.**
- Under §11 EStG an amount counts when it is paid. Each draft item now has a payment status.
  `NotFound` is given only to an invoice whose bank statements cover its date through
  31 December and still show no payment (`StatementCoverage`); such an invoice is excluded,
  with the reason. When the statements do not cover that period, the status is `Unknown` and
  the document date is used, as before.
- A cancellation (by its subtype) or a document with negative totals contributes negatively.
- Every contribution is listed per document (`TaxDraft.Contributions`), with any currency
  conversion.

**Consequences.** Unpaid invoices drop out only when the user has given the statements
that show it. Payment status remains no classification head (D20).
