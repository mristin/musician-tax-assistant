# D41: A document without an amount is out of scope; out-of-scope kinds for tuning in calibration

**Context.** On corpus-v4 test only 81.4 % of the out-of-scope documents were rejected
(corpus-v3: 84.0 %), the price of the threshold from left-out layout families (D36), which
had raised the in-scope acceptance on unseen layouts to 97.3 % (S24). A diagnosis on the
used corpus-v4 test showed that the whole loss is one kind: every flyer, newsletter,
private letter and recipe was rejected (similarity 0.12–0.24 against a threshold of
0.2917), and all 29 set lists were accepted (median similarity 0.44) and read as royalty
statements. A set list prints the musician's work titles, which royalty statements list
too. No threshold on the similarity can separate them: the calibration rule (0.3590)
would accept most of them as well and rejected a third to a half of unseen layouts (D36).
No out-of-scope document existed outside `test_unknown`, so no non-test split could choose
a rule (DESIGN.md §7.4.5; D36 used whole held-out classes as stand-ins, and they are
business documents with amounts).

**Decision.**
- **Amount rule.** A document is out of scope if its similarity is below the D36 threshold
  *or* it prints fewer amounts than `min_amounts` (`model.json`, `out_of_scope`). An amount
  is a word that the `amount_share` feature counts (`DenseFeatures.AmountCount`: digits with
  two decimals, optional grouping, sign and €). Every in-scope class (invoices, receipts,
  statements, contracts with a fee, royalty statements, premiums, contributions) is about
  money, and a document without any amount cannot change the tax draft. `min_amounts` is
  the largest value that rejects at most 0.5 % of the in-scope train documents
  (`train_classifier.py`): 1 on corpus-v4 and corpus-v5 (0.41 % and 0.44 % of the
  in-scope train documents print none, on corpus-v4 all severely degraded raster copies,
  almost all below the similarity threshold already). E-invoices are never out of scope (unchanged). The rule is part of
  the model version. `OutOfScopeResult` reports the count and the minimum; the evaluation
  reports acceptance and recall of the combined decision and, next to them, of the
  similarity alone.
- **Out-of-scope kinds for tuning** (generator 2.3.0): `calibration_unknown_documents`
  plans unknown-only worlds in the calibration split, after the variety worlds (so every
  other world keeps its bytes: corpus-v4 with them is byte-identical in its 7,180
  documents). Their five kinds never appear in `test_unknown`
  (`Families.TuningUnknown`): a concert programme (work titles and composers, half with
  ticket prices), a rehearsal plan (dates, times, rooms, work titles), a technical rider
  (channel list), a café menu (prices) and an instrument inventory or packing list (half
  with values). Three of five print amounts on purpose, so the amount rule cannot pass
  this check by construction. Training ignores unknown documents of calibration (the D36
  threshold and `calibrate fit` use in-scope documents only); `lofo_classifier.py` scores
  them per kind with the detector of the full train split.
- A generator fix found with the new seed: the "swapped digits" VAT mismatch of a credit
  note with a two-digit (negative) VAT crashed; the digits are now those of the absolute
  value. Every case that did not crash gives the same value as before.

**Decision basis (no test document).** corpus-v4 with 312 tuning documents
(`artifacts/s24/corpus-v4u.json`, only the new documents ingested), models trained on
corpus-v4 train:

| Rule | Tuning unknowns rejected (macro over kinds) | rehearsal plan | In scope accepted: `validation` / `validation_unseen_template` / calibration | Held-out train families rejected (LOFO) |
|---|---:|---:|---|---:|
| D36: similarity, 5 % of left-out families | 86.86 % (85.09 %) | 25.5 % | 98.99 / 100 / 98.30 % | 4.71 % |
| similarity, 10 % quantile | 90.4 % | | 98.99 / 99.4 / 97.5 % | |
| similarity, 20 % quantile | 98.4 % | | 96.0 / 98.2 / 95.6 % | |
| **D36 + amount rule** | **99.68 % (99.64 %)** | 98.2 % | 98.99 / 100 / 98.30 % | 4.76 % |

The rehearsal plan is the tuning kind that resembles the business documents (similarity
0.15–0.37), as the set list does on test; the other four kinds are below the threshold.
Whole held-out classes, the D36 stand-ins, are rejected as before (93.79 %): they print
amounts. The amount rule rejects 2 more of the 3,821 documents of held-out train families
and no in-scope document of the validation splits or calibration.

**Results.** corpus-v4 test, re-evaluated (test already used): unknowns rejected
81.41 → 100 %, in-scope accepted 97.26 → 97.20 % (one severe thermal receipt without a
readable amount), payments and tax draft unchanged. corpus-v5 (models retrained on its
train split): the tuning unknowns of its calibration split are rejected 90.38 → 99.68 %
(one menu of 72 passes), held-out train families 4.61 → 4.69 %, `validation` in-scope
acceptance 98.09 → 97.45 % (two severe scans whose OCR kept no amount). corpus-v5 test
(fresh, run once): unknowns rejected 100 % (similarity alone 82.05 %), in-scope accepted
97.56 % (the same as by the similarity alone), open-set class accuracy 97.29 %. Details in
docs/progress/followups-2026-12-29-unknown-and-v5.md.

**Rejected.**
- A higher similarity quantile: 98 % of the tuning unknowns needs the 20 % quantile, which
  costs 2–4 points of in-scope acceptance on the validation splits and gives back what D36
  won on unseen layouts.
- The class margin as a second score: the set lists and rehearsal plans are confidently
  royalty statements (median margin 1.0 and 0.55), while unseen in-scope layouts have the
  lowest margins (5 % quantile 0.22 on corpus-v4 `test_unseen_template`).
- Tuning kinds in train (`unknown_in_training_share`): the class head would learn them as a
  class, and their own kinds would then measure nothing.
- New `test_unknown` kinds: the corpus-v4 → v5 comparison would break.

**Consequences.** The synthetic `test_unknown` kinds print no amount at all, so on them the
rule separates perfectly; the number to trust is the tuning check, and an out-of-scope
document that prints amounts and resembles a business document (a price list, an
inventory with values) passes as before. An in-scope document whose OCR finds no amount
is now marked out of scope; it is still shown for review. corpus-v5 is generated with the
tuning kinds (300 documents). Reversible: `min_amounts` 0 restores D36.
