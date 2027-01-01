# D33: Block features for names, chosen with a leave-families-out check

**Context.** On corpus-v2 test the extractor found 64.6 % of issuer names, 33.6 % on unseen
templates (invoice_english 3 %, contract_form 0 %, receipt_thermal 26 %). The word features
described a word and its four neighbours, so the tagger learned where each training layout
puts the issuer. `validation_unseen_template` (D30) holds out one invoice family and scored
issuer names at 94 %, so validation could not show the problem; the test splits may not be
used to choose features.

**Decision.**
- `dev/training/lofo_extractor.py` measures new-layout behaviour on the train split only:
  the train families of each class are split in two halves, each half is tagged by a model
  trained on the other half, and word recall, precision and exact documents are reported
  per field and family. `--drop` leaves named features out. It is a relative check; with
  half of the families missing it is harsher than the shipped model's situation.
- 15 block features join the node features (194 in all):
  - text height relative to the page's largest and median word, the line's rank on the
    page;
  - column segments (a line cut at gaps wider than 2.5 word heights, corrected for the
    page's aspect), linked to the segments above and below;
  - per segment: share of alphabetic words, an address line (postcode and town, or street
    and number), an address up to three segments below or above, a legal form, the user's
    own name in the block, first line of a block, a signature line up to two segments
    below, contact details (VAT ID, tax number, IBAN, e-mail, web, phone) up to six below,
    the user's name elsewhere on the page;
  - whether the classified subtype is one the user issues (`invoice_outgoing`,
    `cancellation`) or receives. The classifier's subtype is passed to the graph builder for
    this; unknown subtypes set neither.
- Keyword groups `issuer` (Absender, Vermieter, seller, landlord …) and `signature`
  (Unterschrift, Stempel, signed …) join the lexicon.
- Absolute x position stays. Without it (`--drop x0 --drop x1 --drop cx`) sidebar issuers
  were found more often in a targeted check on corpus-v2 (78 → 232 of 575 words), but over
  all corpus-v3 families issuer recall fell from 57.7 % to 52.1 % and dates from 79.5 % to
  76.2 %.

**Results.** Leave-families-out on corpus-v3 train, without → with the block features:
issuer name recall 39.6 → 57.7 %, documents exact 26.1 → 49.5 %; recipient name 62.2 →
81.4 %. Line item descriptions lost 2.7 points and issuer VAT IDs 2.5. On corpus-v3 test,
issuer name recall is 91.4 %, and the issuer name is right on 88.9 % of unseen-template
documents (corpus-v2: 33.6 %, with other held-out families).

**Rejected.**
- A recipient heading above the block ("Kunde", "Billed to") and the user's block split into
  issuer side and recipient side as explicit features. The values were right, but holding out
  `invoice_english`, `invoice_sidebar` or `receipt_quittung` one at a time showed no gain:
  no other train family shows these cues, so the tagger cannot learn them.
- Row-level blocks (a whole visual line as one block). They merged a sidebar issuer with
  the recipient next to it; column segments replaced them.

**Consequences.** The three families above still score near 0 for issuer names when held
out. More layout variety in the generator, not more features, is the next lever. The node
features changed, so every extractor must be retrained; `ExtractorModel.Load` rejects a
model with other feature names. Reversible.
