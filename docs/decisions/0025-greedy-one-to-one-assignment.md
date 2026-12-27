# D25: Payments are assigned one-to-one, best score first, without min-cost flow

**Context.** DESIGN.md §7.2 named assignment and min-cost flow for Phase 7. Min-cost
flow is only needed when one side may take several partners with capacities, as with
partial payments (several lines for one invoice) and combined payments (one line for two
invoices). In corpus-v1 these are 127 of 6,653 payments (1.9 %). Matching them needs
sums of amounts, which a flow on pair scores does not model either.

**Decision.** Transaction groups and payment groups are matched one-to-one: group pairs
at or above the threshold, best score first, ties by index. The pair weights are counted
on `train` labels (supervised Fellegi–Sunter estimates) instead of being fitted by EM.

**Consequences.** Deterministic, simple and exact enough for 98 % of payments. Partial
and combined payments stay unmatched (they reduce recall, not precision) and go to review.
A later version can add a subset-sum pass over unmatched lines. Reversible.
