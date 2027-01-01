# D40: Names next to a party label are read by a decoder rule when the tagger finds none

**Context.** On corpus-v4 test the issuer of the held-out contract form (`contract_form`)
was never found: 0 of 36, as on corpus-v2 and v3 (S23). The form prints its parties in a
boxed label column ("Veranstalter" or "Auftraggeber", "Künstler/in" or "Lehrkraft") with
the names in a value column. The issuer's name is in the OCR text of every form (one
severely degraded copy reads the label as "Venasralier"). The tagger gives it the tag O
on every word (mean probability of `issuer_name` 0.02, highest 0.21); on the train contract
families it is above 0.95. Both train contract families name the parties in a paragraph
("zwischen *Name*, *address* – im Folgenden „Veranstalter“ – und …"), and no train family
of any class prints a label next to the issuer's or the recipient's name (no annotation in
train has a `label:issuer_name` or `label:recipient_name` token). The tagger has never seen
the cue, so features cannot teach it (D33). The issuer of a contract is the organiser or
school, the musician's counterparty, in every contract family and subtype; the definition
is consistent.

**Decision.**
- **Decoder rule** (`Decoder.LabelledParties`, `src/MusicianTax.Extraction/PartyRows.cs`):
  when the tagger gives no entity at all for `issuer_name` (in contracts also for
  `recipient_name`), a visual row that starts, or starts a column, with a party label
  gives the name after the label: the words up to the next column gap (2.5 word heights),
  a comma (an address follows) or eight words. The name must hold a capitalised word of
  letters, no amount or date, and must not itself be a party label (a signature line
  "Auftraggeber Auftragnehmer"). A quoted role ("„Veranstalter“") is not a label. Labels:
  in every class the words of the lexicon's `issuer` group except English "from"
  (Absender, Verkäufer, Vermieter, Veranstalter …); in contracts also Auftraggeber,
  Konzertveranstalter, Träger for the issuer and Auftragnehmer, Künstler, Musiker,
  Lehrkraft, Dozent, Honorarkraft, Mitwirkende for the musician, with their gender forms
  ("Künstler/in", "-in"). "Auftraggeber" is a contract label only: on an invoice it names
  the customer. The value scores 0.5, below the review score (0.6), so it is listed for
  review (`low_score`). Several label rows with different names make the field ambiguous.
- The extractor model, its features and the generator are unchanged; nothing is retrained.

**How it was decided.** The rule changes no field of any document on `validation`,
`validation_unseen_template`, calibration or train (the tagger always gives a name there,
or no label row exists), nor in a leave-families-out run (extractor trained without both
train contract families, `train_extractor.py --exclude-family`), whose train contracts
name their parties in prose. So no non-test split can show a gain; the corpus-v4 test was
read for the diagnosis, and its numbers after the change are re-evaluations of a used
test. Details: docs/progress/followups-2026-12-29-contract-issuer.md.

**Results.** corpus-v4 test, re-evaluated (test already used): issuer of `contract_form`
0 → 35 of 36, issuer name recall 90.63 → 92.73 %, all values F1 96.40 → 96.44. No other
field of any document changed; reconciliation and tax draft are unchanged.

**Rejected.**
- New lexicon words or party-role features alone: no train family shows a label next to a
  party, so the tagger cannot learn what they mean (D33).
- A train-only variety contract family with labelled parties (`contract_booking`, written
  and checked on a generator smoke dataset, then withdrawn). In a word-level pilot
  (`artifacts/s23/pilot.py`, M1 settings of `lofo_extractor.py`), its 22 documents added
  to corpus-v4 train moved issuer words on the contract form only from 0 to 10–14 % and
  cost recipient words (100 → 70 %); without the prose contracts in train the issuer rose
  to 72–78 % but the recipient fell to 0 %. The role words are in no keyword group
  (except "Veranstalter") and M1 sees no word identities, so the tagger cannot tell the
  organiser's label from the musician's. The pilot read the used test, so it only says
  the family is not ready; it is not a measurement of it.
- Copying the held-out form into training: the test would stop measuring an unseen layout
  (D36).

**Consequences.** Forms and letters that label their parties give the issuer even in a new
layout; the value is always reviewed. The rule is written for German contract words and
the lexicon's issuer roles; other wordings ("Vertragspartner") and a label above the name
are not read. For corpus-v5 a labelled contract family should come together with
keyword groups for the organiser's and the musician's roles, checked with the pilot's
leave-families-out design before the corpus is generated. Reversible.
