# D48: Goods used privately too are found by their names; only the business share the user enters counts

Date: 2026-12-29 (S36).

**Context.** On the corpus-v5 test, 1,664 EUR of the input VAT error (v4: 634 EUR) were
purchases used partly privately (a laptop, a studio monitor) that the pipeline counted in
full under a single purpose while the truth left them out "to be split by hand". What the
generator does: every purchase from an electronics supplier (laptop, audio interface,
studio monitor, USB microphone, external hard disk) has the purpose `mixed`; half of the
invoices and 40 % of the receipts also carry a private share of 20–50 % in the transaction
(`private_share`, review reason `mixed_private_use`). No document prints that share, and
neither the annotation nor the profile holds it. The truth draft leaves every `mixed`
document out, and so did the pipeline whenever the purpose head said `mixed`; the error
came only from documents for which the head said something else.

What the system did with such a document: the purpose head (a linear model over words,
then a fusion head) learns purposes mostly from issuer names and layout words, which do
not carry over to a new supplier or layout. Shown on non-test data: the S34 proxy corpus
(`artifacts/s34/proxy`, 1,230 documents of fresh worlds, read by the shipped models,
never used for training) has 76 `mixed` invoices and receipts, of which the head read 29
as accommodation, office, repair or a fee: a laptop receipt from "Viertelkontor OHG" in a
hotel's receipt layout ("Vielen Dank für Ihren Aufenthalt!") went to accommodation at
0.97, the top words being "potsdam" and character grams of the issuer. On corpus-v5
`validation`, `validation_unseen_template` and `calibration` the head was right on all
`mixed` documents it read (the issuers occur in training), so these splits show no error.
The proxy's input VAT error from this cause was 3,680 EUR (per-document differences) on a base of 29,453 EUR. Nothing in the
pipeline let a user count only the business share either: the D43 line purposes split a
document into whole lines, a laptop used 60 % for work is one line.

German practice: input VAT (Vorsteuer) only for the business share; a purchase used for
business less than 10 % cannot be assigned to the business for VAT at all (§ 15 Abs. 1
Satz 2 UStG); the EÜR expense is the business share too (§ 4 Abs. 4, § 12 EStG), and VAT
that cannot be deducted is part of the cost (§ 9b Abs. 1 EStG).

**Decision.**
- **Recognition by the goods.** `MixedUseGoods` (Classification) lists goods commonly used
  privately too: computers, laptops, notebooks, tablets, phones and smartphones, screens and
  monitors, hard disks and SSDs, printers, cameras, TVs, game consoles, routers, webcams,
  headsets, audio interfaces, USB microphones. A word matches if it contains a name (German
  compounds: "Gaming-Laptop"), ends with one of "monitor", "drucker", "printer" (not
  "Monitorwege", "Druckerpapier", "Druckerei") or is "PC", "Handy", "Tablet", "Router",
  "SSD". On a purchase (direction expense, or the subtype `invoice_incoming` when no profile
  decides the direction) such a word sets the purpose `mixed`, whatever the head said; its
  explanation is `rule:<word>` and the low-margin reason for the purpose is dropped. Every
  expense whose purpose is `mixed` gets the review reason `mixed_use`.
- **The share comes from the user.** A per-document business share in whole percent
  (0–100), entered in review (a field below the header fields, for expense documents of the
  draft classes) or with `mtax archive correct <dir> <id> --business-share <percent>`;
  empty clears it. Stored in `documents.business_share` (migration 0003, NULL = never
  entered), saved with the other corrections and audited in the same `corrected` entry
  (`business_share` before/after); refused on a document that is not an expense.
- **The draft counts the business part.** `DraftItem.BusinessShare`: an expense with a share
  below 100 % counts that share of its counted net and VAT (each rounded half away from
  zero to the cent) before any split by lines (D43), with the note
  `business_share:<id>:<percent>`. Below 10 %: no input VAT, the share of the gross counts
  as net, rate 0 % (the line rates no longer label the parts). 0 %: left out as private.
  The share gives no position: a `mixed` document still needs purposes on its lines (D43),
  without them it stays out as before. Income ignores a share.

So a purchase of mixed-use goods is never counted in full and never left out silently: it
is flagged, stays out of the draft, and counts with its business share once the user has
entered the share and the purposes.

**Decision basis (no test document).** Shipped models, no retraining.

| Data | Before | After |
|---|---:|---:|
| Proxy, `mixed` invoices and receipts read as mixed | 47 of 76 | 75 of 76 |
| Proxy, documents read as mixed that are not (all from the head) | 3 | 3 |
| Proxy, input VAT error (base 29,453 EUR) | 46.67 % | 34.45 % (mixed-use part 3,680 → 0 EUR) |
| Proxy, gross error | 44.02 % | 36.25 % |
| corpus-v5 train, `validation`, `validation_unseen_template`, `calibration` (5,697 documents): `mixed` invoices and receipts read as mixed / documents read as mixed that are not | 302 of 302 / 0 | 302 of 302 / 0 |
| `validation` / `validation_unseen_template` / `calibration` / train, input VAT error | 0.22 / 0.30 / 0.12 / 0.12 % | unchanged |
| … purpose accuracy (`validation`, `validation_unseen_template`, `calibration`) | 99.34 % | 99.34 % |

The remaining proxy error is copies and payments (5,559 EUR of copies left in two groups,
3,622 EUR of two invoices whose payment was not found), not purposes.

**Rejected.**
- *Counting the truth's private share in the truth draft*: the evaluation compares drafts
  before review; no document says the share, so the pipeline could only match it by
  guessing. Both drafts leave `mixed` documents out until a user enters the share.
- *A default share in the profile per kind of goods*: the profile says who the user is
  (D44); a default would count a guess without anyone looking at the document, and real
  shares differ per item (a studio laptop and a family laptop).
- *A share per line*: the common case is one item on one document; a document-level share
  combined with the D43 line purposes covers a receipt with a private item and a mixed
  one only approximately (the share applies to all business lines), which is noted for
  the user in the hint.
- *Retraining the purpose head with item features only*: the head would still see issuers
  and layouts; the names of the goods decide the question directly and need no new corpus.
- *A purpose drop-down for the whole document next to the share*: a broader correction of
  the purpose than S36 needs; the D43 line purposes already give a `mixed` document its
  positions.

**Consequences.** Archives move to schema version 3 (older archives and backups are migrated
on opening and restore; a version-2 program refuses version-3 archives). Seven new texts
in all 14 languages (`docs/translations/s36-mixed-use.md`). A purchase that names such goods
for a business-only purpose (a music shop's in-ear monitor) is flagged; confirming it with
line purposes and no share counts it in full. The list is German and English words only.
corpus-v5 test, re-evaluated (test already used): mixed-use part of the input VAT error
1,664 → 2 EUR, input VAT error 4.94 → 0.27 %, gross 5.68 → 3.29 %, purpose accuracy
96.57 → 97.67 % (`mixed` recall 82 → 97 %).
