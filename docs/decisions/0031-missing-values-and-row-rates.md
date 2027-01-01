# D31: Unreadable values are neutral in reconciliation; an untagged breakdown rate is read from its row

**Context.** On `validation_unseen_template` (D30), the extractor often misses the recipient
name and the rate of VAT breakdown rows. Fitted on annotated pairs, the payment model gave a
missing name a weight of −5.2: in annotations a true match always has its printed names,
so "na" occurred almost only in non-matches. Paid invoices were then left out of the tax
draft as unpaid. Separately, a breakdown row whose net and VAT were read correctly had no
rate, because the tagger left "7 %" untagged.

**Decision.**
- `PairModel.Fit` gives the missing level (`na`) a weight of 0 for every comparison.
- For an outgoing invoice the issuer is the user, so the name level is `none` only when
  both names are readable and unrelated. If either is unreadable, the level is `na`.
- When a breakdown row has net and VAT but no tagged rate, the decoder looks on the row for
  a word, or a word and the next one, that parses as a rate whose VAT on the net equals the
  printed VAT within a cent. The value comes with its printed words as evidence, and the
  review list gets `rate_from_row:vat_breakdown`. A deliberately wrong VAT amount matches no
  rate, so the inconsistency stays visible.

Both rules have no parameter. They were checked on validation only.

**Consequences.** On validation + `validation_unseen_template`, with pipeline fields:
- payment F1 rose from 92.13 to 94.52 (precision 99.49);
- tax drafts: output VAT error fell from 22.7 % to 3.6 % and gross error from 8.1 % to 4.7 %;
- exact breakdown rows on the unseen layout rose from 36.5 % to 78.6 %.

Partial and combined payments still need a readable name or number on each part.
Reversible.
