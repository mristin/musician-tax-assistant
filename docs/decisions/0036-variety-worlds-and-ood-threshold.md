# D36: Variety worlds for unseen layouts; the out-of-scope threshold from left-out families

**Context.** On corpus-v3 test, closed-set class accuracy fell to 93.9 % (99.5 % on
corpus-v2): hotel folios (`receipt_folio`, held out) were read as invoices, and 89 of 134
compact bank statements (`statement_compact`, held out) were rejected as out of scope.
Payment recall with pipeline fields was 61–65 % on the splits with unseen layouts, against
88 % on known ones. The train split had only two receipt families (a thermal till receipt
and a small signed "Quittung") and two statement families. `validation_unseen_template`
holds out one invoice family (D30) and scored 99.7 %, so it could not show the problem, and
the corpus-v3 test splits had been used.

**Decision.**
- `dev/training/lofo_classifier.py` holds out each of the 16 corpus-v3 train families in
  turn (everywhere in train), fits the class SVM on the rest and scores the held-out
  family: closed-set accuracy and the share rejected as out of scope. It also holds out
  whole classes as stand-ins for out-of-scope documents (no unknown document exists outside
  `test_unknown`). Only train and calibration documents are used, so it can drive
  decisions; only the corpus-v3 families are scored, so rounds with added families stay
  comparable.
- Generator 2.2.0 adds **variety worlds**: `variety_train_documents` extra train documents
  in worlds planned after all other splits, so every other world keeps its index and its
  bytes. Variety worlds print 70 % of their receipts and bank statements in five new
  layout families, and every issuer there mixes layouts:
  - `receipt_a4_paid` (an A4 bill that is paid on the spot: "Barrechnung", "Rechnung
    (bezahlt)", a payment box), `receipt_ticket` (a ticket or booking voucher with boxed
    fields and a bar code), `receipt_online` (a printed e-mail or web payment
    confirmation);
  - `statement_blocks` (each booking a block, the reference under the name),
    `statement_export` (an online-banking export with value date and running balance).
  They are never held out and never a house style, so the held-out families of a seed do
  not change. `held_out_families_seed` lets a new corpus keep an older corpus's held-out
  families: corpus-v4 (seed 20261229) keeps those of corpus-v3.
- The out-of-scope **threshold** keeps 95 % of the in-scope train documents scored against
  the documents of the *other* layout families (mean cosine to the 5 nearest), not 95 % of
  the calibration documents. Calibration documents are mostly in layouts the model was
  trained on, so that threshold rejected a third to a half of the documents in a layout it
  had not seen.

**Results.** On the leave-families-out check (train only), closed-set accuracy over the 16
held-out families rose from 79.3 % to 97.2 % with the first 1,000 variety documents
(`receipt_thermal` 4 → 98 %, `receipt_quittung` 37 → 83 %), so the rounds stopped there.
With the new threshold, 4.7 % of a held-out family's documents are rejected, against
20.4 % with the calibration rule. On the fresh corpus-v4 test splits (run once): class
accuracy 99.10 % (corpus-v3: 93.93 %), hotel folios in the held-out layout 95.9 % right,
compact statements rejected 6.4 % (corpus-v3: 66 %), payment recall with pipeline fields
84.3 % (75.4 %). Details in docs/progress/followups-2026-12-28-unseen-layouts.md.

**Rejected.**
- A threshold per predicted class (from the calibration documents predicted as the class).
  On corpus-v3 it lowered the rejection of held-out statement families (list 45 → 18 %,
  boxed 31 → 4.5 %), but with the variety receipts it rejected the held-out receipt
  families almost entirely (thermal 100 %), because receipts are alike within a family:
  20.4 → 28.8 % rejected over all held-out families.
- Copying the held-out families into training, or making the variety families look like
  them: the test would stop measuring unseen layouts.

**Consequences.** Unknown documents that resemble business documents are accepted more
often: in the check, held-out classes were rejected 90.9 % of the time instead of 95.6 %
(insurance letters 85 %, receipts 61 %); on corpus-v4 test 81.4 % of the unknown documents
are rejected (corpus-v3: 84.0 %), while 97.3 % of the in-scope documents are accepted
(86.9 %). Corpus-v4 must be regenerated and re-ingested in full; models trained
on it carry the new threshold in `model.json` (no format change). Reversible.
