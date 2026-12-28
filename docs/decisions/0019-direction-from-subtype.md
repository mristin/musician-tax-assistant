# D19: Direction follows from the subtype

**Context.** DESIGN.md §7.2 planned direction (income, expense, neutral) as a separate
learned head. In corpus-v1 it is a function of the subtype: every `invoice_outgoing`,
`credit_note`, `cancellation`, royalty statement and contract is income, every incoming
invoice, receipt, insurance and contribution notice an expense, statements are neutral.
A learned head would only relearn that table.

**Decision.** `direction` is read from a fixed table of subtypes
(`DocumentClassifier`). Whether an invoice is incoming or outgoing is part of the
subtype, which the subtype head decides with the user's profile: mentions of the user
are replaced by placeholders (`⟨self⟩`, `⟨self_iban⟩`, `⟨self_taxid⟩`) before the text
features, and their place on the page is a feature. Without a profile, the direction of
an invoice is `unknown` and the result asks for review. For e-invoices, the seller is
compared with the profile.

**Consequences.** One model less, and no way for direction and subtype to disagree. Real
data has cases the table gets wrong: credit notes and cancellations *received* by the
user (expense side), refunds. The generator does not produce them yet; when a later
dataset does, direction becomes a learned head again or the table gains profile-based
rules for those subtypes. Reversible.

**Update (D32).** Supplier credit notes became the subtype `credit_note_incoming` (expense):
the table gained a row instead of a learned direction head.
