# Progress report: follow-ups of 2026-12-28 (corpus-v3)

Date: 2026-12-28. State: TODO.md S14 and S15 are done. Two open items of DESIGN.md §11 were
fixed, every model was retrained on `corpus-v3` (generator 2.1.0) and evaluated once on its
test splits. S13 (UI) is next.

## What changed

- **Supplier credit notes and exempt rent** (D32):
  - new subtype `credit_note_incoming` (expense): a paid original invoice, a credit note
    with negative amounts for a return, a defect or a bonus, and the refund on the bank
    statement;
  - new printed VAT statement `exempt_rent` (§ 4 Nr. 12 UStG) on monthly rehearsal-room
    rent, with rules, the "no VAT" check and the CII exemption reason;
  - e-invoice type codes: 381 from a supplier is a `credit_note_incoming`, 381 from the
    user a `cancellation`, 389 a self-billed `credit_note`;
  - `Subtypes.Reverses` marks what the tax draft subtracts. `mtax tax draft` on an archive
    did not pass it before, so a Storno printed with positive amounts was added.
- **Issuer names on new layouts** (D33): 15 block features (relative text height, column
  segments with addresses, legal forms, the user's block, signature and contact lines,
  whether the user issues or receives the document) and two keyword groups. The
  classifier's subtype is passed to the extractor for this.
- `dev/training/lofo_extractor.py`: a leave-families-out check on the train split, so
  feature changes can be judged on new layouts without the test splits.
- **Reconciliation truth for correcting documents**: a cancellation or credit note lists the
  transaction it corrects. Training and evaluation counted it as a copy of the original;
  `OwnTransactions` now keeps only its own transaction (reconciler card).
- The fixture classification test scores families the training corpus held out against a
  lower bar (80 % over all, 90 % on training families) and names the documents it gets
  wrong.
- Renderer: the signature name on a `receipt_quittung` moves to the next line when it would
  overlap the date (found by the dataset gates on corpus-v3).

## corpus-v3

6,143 documents in 161 worlds, seed 20261228, all hard gates pass. 110 supplier credit notes
(train 59, test 17) and 66 exempt-rent transactions; both are oversampled on purpose (D32).
Held-out test families: admin_contribution, contract_form, insurance_schedule,
invoice_two_column, receipt_folio, royalty_landscape, statement_compact.
`validation_unseen_template` holds out invoice_din5008.

## Results

Validation is `validation` / `validation_unseen_template`. Test is the four labelled test
splits, run once (reconciliation and tax: re-evaluated, see below). corpus-v2 holds out
other families than corpus-v3, so the test columns are not like for like.

| Item | corpus-v2 test | corpus-v3 validation | corpus-v3 test |
|---|---:|---:|---:|
| Issuer name recall | 64.58 % | 99.39 % (unseen template) | 91.40 % |
| Issuer name right, unseen templates | 33.6 % | — | 88.9 % |
| Extraction, all values F1 | 93.89 | 96.92 / 95.09 | 94.93 [93.89, 95.96] |
| VAT breakdown rows exact, F1 | 82.85 | 96.63 / 92.09 | 87.32 |
| `credit_note_incoming`, subtype F1 | — | — | 100 (17 documents) |
| `exempt_rent`, VAT statement F1 | — | — | 98.67 (38 documents) |
| Template policy: header F1 model → adaptive | 92.63 → 96.24 | 98.60 → 98.83 | 95.48 → 96.45 |
| Payments, pipeline fields, F1 | 92.91 | 91.17 | 85.84 |
| Classifier: class accuracy, closed set | 99.51 % | 99.33 % / 99.70 % | 93.93 % |
| Out of scope: unknowns rejected | 82.1 % | — | 84.0 % |
| Constraint conflicts caught (P) | 89.1 % (49.1 %) | 100 % (38.9 %) | 82.2 % (50.0 %) |
| Tax: output VAT relative error | 6.4 % | 2.4 % / 0.0 % | 25.5 % |
| Tax: input VAT relative error | 22.9 % | 7.5 % / 39.2 % | 30.1 % |
| Tax: gross relative error per position | 17.2 % | 9.7 % / 16.3 % | 21.4 % |

Leave-families-out on corpus-v3 train (D33), without → with the block features: issuer
name recall 39.6 → 57.7 %, documents exact 26.1 → 49.5 %, recipient name 62.2 → 81.4 %.

## Error analysis (test; diagnosis only, nothing tuned on it)

- **Classifier**: almost every closed-set error is a hotel folio (`receipt_folio`, held out
  in corpus-v3, trained on in corpus-v2) read as an invoice, 96 of 211. In the open set, a
  compact bank statement (`statement_compact`, held out) falls below the similarity
  threshold and is rejected as out of scope in 89 of 134 cases.
- **Reconciliation**: the first test run showed evidence grouping recall 92.0 % even with
  annotation fields (corpus-v2: 95.6 %). On validation the misses were credit notes that the
  truth tied to the original invoice and its payment. The truth was fixed (`OwnTransactions`),
  the reconciler retrained on train and checked on validation (grouping 81.9 → 95.1 %,
  payments 90.4 → 94.7 % recall with annotation fields), and reconciliation and tax were run
  on test again: grouping 96.2 %, payments 92.0 % (annotations). With pipeline fields,
  payment recall is 87.7 % and 88.0 % on test_iid and test_unseen_supplier but 64.9 % and
  61.3 % on the splits with unseen layouts.
- **Tax drafts**: the output VAT base on test is small (about 3,370 EUR over 41 archives,
  most simulated musicians are small businesses), and three documents make up 654 of the
  858 EUR of error: a self-billed credit note in an unseen layout whose VAT is not read, an
  incoming invoice booked as income, and a self-billed credit note booked where the truth
  sees a copy of another document. On validation the output VAT error is 2.4 %. On
  `validation_unseen_template` one 10,196 EUR invoice whose payment is not found makes up
  most of the input VAT error.
- **Issuer names**: of the families held out in both corpora, `royalty_landscape` rose from
  58.8 % to 93.8 %; `contract_form` stays at 0 %. In the leave-families-out check, a dark
  sidebar, an English layout with a "Billed to" block and a signed receipt stay near 0
  when held out; explicit features for these cues gave nothing (D33).

## Open

- Issuer names in layouts unlike every training layout; more layout variety in the
  generator (D33).
- Unseen layouts weaken the chain (folios, compact statements, payment matching).
- Combined payments: 62 % recall on test with annotation fields, 100 % on validation; not
  analysed.
- The tax mapping still needs a qualified reviewer; the UI (S13) is next.
