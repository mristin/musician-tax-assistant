# D20: Payment status is not a classification head

**Context.** DESIGN.md §7.2 listed payment status among the heads of Phase 3. A document
cannot show whether it was paid later, paid in part, paid together with other invoices
or written off: in corpus-v1 the payment events (`payments.jsonl`) are independent of
what the invoice prints. What a document does say about payment ("Betrag dankend
erhalten", card payment on a till receipt) follows from its subtype.

**Decision.** No payment-status head. The status of a transaction is decided by
reconciliation with bank statements (Phase 7), where the evidence is.

**Consequences.** Phase 3 makes no claim it cannot support with document evidence.
Phase 4 may still extract explicit payment notes as fields (with evidence), which
Phase 7 can use. Reversible.
