# D32: Supplier credit notes are their own subtype; exempt rent is a printed VAT statement

**Context.** Generator 2.0 produced credit notes only from the user's side (self-billed
Gutschrift, Storno). A supplier's credit note for a return, a defect or a bonus reduces an
expense and its input VAT, and the money comes back to the user's account. D19 foresaw that
such documents break the "direction follows from the subtype" table. Rehearsal rooms let
long term are usually VAT-exempt under § 4 Nr. 12 a UStG (research §3, about 60 %), and the
invoices print that statement.

**Decision.**
- New subtype `credit_note_incoming` (class `invoice`, direction `expense`). The subtype head
  tells it from `credit_note` with the user profile, as it does for incoming and outgoing
  invoices: the user is the recipient, not the issuer. For e-invoices, type code 381 sold by
  the user is a `cancellation`, sold by someone else a `credit_note_incoming`; 389 is the
  self-billed `credit_note`.
- `Subtypes.Reverses` (cancellation, credit_note_incoming) marks documents the tax draft
  subtracts however their amounts are printed. The archive's `mtax tax draft` now passes it
  too (it passed nothing before, so a Storno printed with positive amounts was added).
- Generator 2.1: `supplier_credit_note_weight` makes a paid original invoice, a credit note
  with negative amounts dated 5–40 days later that names the original, and a refund on the
  bank statement. `rent_exempt_share` prints monthly rehearsal-room rent from landlords that
  are not small businesses without VAT and with a § 4 Nr. 12 statement; when it is set,
  rehearsal rooms are drawn twice as often as other suppliers of incoming invoices. Both
  default to 0, so configurations of generator 2.0 still produce the same data.
- corpus-v3 sets the weight to 6 (next to 55 for incoming invoices) and the share to 0.6.
  Both document kinds are rare in a musician's year; the corpus oversamples them on purpose
  so that every test split holds enough of them to measure. Rates in the corpus are not
  rates in real archives.
- `exempt_rent` joins the printed VAT statements (rules, "no VAT" constraint, CII exemption
  reason).

**Consequences.** Credit notes are always printed with negative amounts in the generator;
the positive-amount case is covered by `Reverses`, not by data. Credit notes settled by
offsetting against the next invoice are not generated. Reversible.
