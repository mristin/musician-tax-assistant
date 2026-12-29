# Progress report: contract issuer (TODO.md S23)

Date: 2026-12-29. State: S23 is done. A decoder rule reads the name next to a party label
when the tagger finds none (D40). No model was retrained, the generator is unchanged and no
corpus was generated; a train-only labelled contract layout was tried in a pilot and
withdrawn.

## The problem

On the corpus-v4 test (S16) the issuer of the held-out contract form (`contract_form`) was
never found: 0 of 36 (`test_unseen_template` 23, `test_unseen_joint` 13), as on corpus-v2
and v3.

## Diagnosis

- **What the extractor predicts:** nothing. `issuer_name` is `absent` on all 36 forms; no
  other value takes its place. Every word of the issuer's name gets the tag O (mean
  probability of `issuer_name` 0.02, highest 0.21); on contracts of the train families it
  is above 0.95 (`validation`, `validation_unseen_template`, `test_iid`).
- **Is the name in the OCR?** Yes, in all 36. The form prints a boxed label column
  ("Veranstalter" or "Auftraggeber", "Künstler/in" or "Lehrkraft", "Termin", "Gage") with
  the values in a second column; the graph builder puts label and value on one visual row.
- **Definition:** the issuer of a contract is the organiser (performance contract) or the
  school (teaching agreement), the musician's counterparty; the musician is the recipient.
  All three contract families tag it that way (`ContractText.Parties`, `ContractForm`), so
  the annotations are consistent.
- **How the train families show the parties:** `contract_prose` and `contract_numbered`
  name them in a paragraph: "zwischen *Name*, *address* – im Folgenden „Veranstalter“ – und
  *Name*, … – im Folgenden „Künstler“ –"; `contract_numbered` also prints the issuer as a
  heading. No train document of any class has a label next to the issuer's or the
  recipient's name (no `label:issuer_name` or `label:recipient_name` token in train). The
  tagger learned "the name after *zwischen*" and has never seen a party label, so new
  features could not teach it either (D33).
- **Recipient:** found on 34 of 36 forms with the user's profile (the profile marks the
  musician's own name); without a profile, `mtax extract file` finds none.
- **Leave-families-out:** an extractor trained without both train contract families
  (`train_extractor.py --exclude-family contract_prose --exclude-family contract_numbered`,
  `m1-40f7219f9a94`) finds the heading issuer of `contract_numbered` (67 of 75 train
  documents) but takes the contract title ("Gastspielvertrag") for the issuer of
  `contract_prose` (0 of 79); it finds the recipient of neither.
- **Other held-out families** (issuer right, corpus-v4 test): `invoice_two_column` 277 of
  319, `receipt_folio` 200 of 220, `statement_compact` 136 of 141, `admin_contribution` 29
  of 31, `royalty_landscape` and `insurance_schedule` all. Of the train families,
  `invoice_sidebar` is the weakest (52 of 79 on test, 374 of 559 even on train; the dark
  sidebar of D33).

## Fix (D40)

**Party label rows** (`Decoder.LabelledParties`, `src/MusicianTax.Extraction/PartyRows.cs`):
when the tagger gives no entity for `issuer_name` (in contracts also for `recipient_name`),
a visual row that starts, or starts a column, with a party label gives the name after it:
up to the next column gap, a comma or eight words, with a capitalised word of letters and
no amount or date. Labels: the lexicon's `issuer` group in every class (without English
"from"); in contracts also Auftraggeber, Konzertveranstalter, Träger (issuer) and
Auftragnehmer, Künstler, Musiker, Lehrkraft, Dozent, Honorarkraft, Mitwirkende
(recipient), with gender forms. A row whose value is itself a label (signature line) or a
quoted role gives nothing. The value scores 0.5 and is listed for review
(`low_score:issuer_name`). `Decoder.Decode` takes the class for this (optional parameter;
`DocumentExtractor` passes it). Unit tests: `ExtractionTests` (form, colon label with
address, signature line, quoted role, invoice, tagger value kept).

Not changed: the extractor model, its features and lexicon (no train family shows the cue,
D33), the generator, the classifier, the reconciler.

## Results

Extraction, `mtax extract eval` with the shipped models, before → after:

| Split | All values F1 | Issuer name recall | Fields changed |
|---|---:|---:|---:|
| `validation` | 97.50 → 97.50 | 95.65 % → 95.65 % | 0 |
| `validation_unseen_template` | 97.63 → 97.63 | 99.08 % → 99.08 % | 0 |
| calibration | 96.93 → 96.93 | 96.96 % → 96.96 % | 0 |
| train | 97.69 → 97.69 | 93.39 % → 93.39 % | 0 |
| leave-families-out (no contracts in train), train contracts | — | 67 / 154 → 67 / 154 | 0 |
| test, re-evaluated (test already used) | 96.40 → **96.44** [95.58, 97.19] | 90.63 % → **92.73 %** | 35 |
| … `contract_form` issuers | | 0 / 36 → **35 / 36** | |
| … `test_unseen_template` / `test_unseen_joint` issuers | | 88.48 / 85.60 % → 93.55 / 89.01 % | |

The 35 changed fields are all `contract_form` issuers going from absent to the right name;
no value became wrong. The one form left is a severely degraded copy whose label OCR reads
as "Venasralier". Issuer name precision on test 96.55 → 96.62 %; recipient names unchanged
(97.43 %).

The rule changes no field on `validation`, `validation_unseen_template`, calibration or
train (per-document outcome files compared): the tagger gives an issuer entity there, or
no label row exists. It also changes nothing in the leave-families-out run, whose train
contracts name their parties in prose.
So the only evidence of its benefit is the used test; its safety (no change elsewhere) is
shown on every non-test split.

Reconciliation and the tax draft (test, re-evaluated): the detail files are byte-identical
before and after (payments F1 93.27, gross error 4.45 %, output VAT 0.73 %, input VAT
2.30 %). A contract's issuer name does not enter the draft or the payment matching.

## Pilot: a labelled contract layout for training (withdrawn)

A train-only variety family `contract_booking` (generator 2.3 draft, D36 conventions: a
booking or teaching agreement with its parties either as two blocks under their roles or as
one "role: name" line each) was written, rendered in a smoke dataset (`artifacts/s23/smoke`,
728 documents, 22 `contract_booking`, every hard gate passed) and tried in a word-level
pilot (`artifacts/s23/pilot.py`, the M1 settings of `lofo_extractor.py`, 150 trees, dense
features only so that the two exports join). Words tagged right on the contract form
(diagnosis on the used test) and on the train contracts:

| Training | `contract_form` issuer words, recall (precision) | `contract_form` recipient words, recall | Train contracts, issuer words | `validation` issuer docs exact |
|---|---:|---:|---:|---:|
| A corpus-v4 train | 0 % | 100 % | (trained on) | 295 / 297 |
| B A + 22 `contract_booking` | 10–14 % (33–39 %) | 70 % | (trained on) | 295 / 297 |
| C A without the contract families | 27–42 % (23–44 %) | 77–80 % | 0 % | — |
| D C + 22 `contract_booking` | 72–78 % (41–59 %) | 0–2 % | 0 % | — |

The prose contracts teach "the issuer follows *zwischen*", which keeps the form's issuer
at O; the labelled family pulls the other way but cannot say which label is whose: the role
words are in no keyword group (except "Veranstalter") and M1 sees no word identities, so
the musician's row is tagged as the issuer's (D). The family was therefore withdrawn
(generator stays 2.2, fixtures unchanged). For corpus-v5 it should come together with
keyword groups for the organiser's and the musician's roles (a feature change, full
retrain), checked with this design (C/D on non-test data) before the corpus is generated.
Because the pilot read the used test, it only shows that the family is not ready.

## Remaining

- On the contract form the service start ("Termin"/"Beginn" row) is never found (0 of 36)
  and the document date is right on 19 of 36: the same missing label cue, for dates. Not
  changed here; a labelled contract layout with role and date labels in corpus-v5 (see the
  pilot) is the remedy.
- The rule reads only a label to the left of the name; a label above the name (the block
  style) is left to the tagger.
- `invoice_sidebar` issuers (D33) are unchanged.
- A fresh test needs a new corpus (planned after S24).
