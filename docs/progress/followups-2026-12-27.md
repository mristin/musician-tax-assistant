# Progress report: follow-ups of 2026-12-27 (corpus-v2)

Date: 2026-12-27. State: TODO.md S1–S12 are done. All models were retrained on
`corpus-v2` (generator 2.0.0) and evaluated once on the test splits. S13 (UI) is next.

## What changed

- Unicode: `string.Normalize` did nothing under `InvariantGlobalization`. A managed UAX #15
  normalizer replaces it. Every model was retrained.
- Data that resembles German musicians' paperwork
  (docs/research/german-musician-paperwork.md):
  - 65 % small businesses; 7 % performances, exempt teaching, 19 % services, rights,
    reverse charge;
  - lognormal gig fees, deposits and final invoices, Storno and credit notes, foreign
    currency;
  - instalments and collective transfers, VAT shown despite an exemption, VAT breakdown
    tables;
  - more deliberate inconsistencies, office/telecom/fuel expenses.
- corpus-v2: 6,168 documents, 165 worlds. It adds the split `validation_unseen_template`
  (D30). Compared with corpus-v1: VAT-breakdown documents +296 in train and +372 in test;
  deliberately inconsistent documents 21 → 150 in train and 10 → 92 in test.
- Tax drafts (D29): payment status from bank-statement coverage, cancellations and
  negative documents subtracted, foreign currency converted (booked amount or ECB rate,
  D27), every contribution listed.
- Reconciliation: subset-sum matching of partial and combined payments (D28). Missing
  values weigh 0 (D31).
- Constraints: `vat_statement` (VAT next to a "no VAT" statement), `group_sum`.
- Templates: `adaptive` policy, without a parameter (D30), used by the archive.
- Extraction: VAT breakdown columns labelled; an untagged breakdown rate is read from its
  row (D31).
- `mtax fx fetch|show` (ECB, opt-in, the only network access).

## Results

Validation is `validation` + `validation_unseen_template`. Test is the four labelled test
splits, run once.

| Item (open question) | corpus-v1 test | corpus-v2 validation | corpus-v2 test |
|---|---:|---:|---:|
| Extraction, all values F1 | 94.22 | 97.14 / 95.88 | 93.89 [92.83, 95.00] |
| VAT breakdown rows exact, F1 (#7) | 54 | 82.09 / 78.57 | 82.85 |
| Constraint conflicts caught (#8) | 10 % | 93.9 % (P 63.3 %) | 89.1 % (P 49.1 %) |
| Purpose conformal coverage, target 95 % (#9) | 94.8 % | 99.6 % | 98.1 % |
| Template policy: header F1 model → adaptive (#4) | — | 95.95 → 96.93 (unseen layout) | 92.63 → 96.24 |
| Payments, pipeline fields, F1 (#10) | 89.76 | 94.52 | 92.91 |
| Partial / combined payments found, pipeline (#10) | not matched | 58.8 % / 62.5 % | 73.4 % / 86.6 % |
| Tax: output VAT relative error (#5) | 393.5 % | 3.6 % | 6.4 % |
| Tax: input VAT relative error (#5) | 49.2 % | 3.8 % | 22.9 % |
| Tax: gross relative error per position (#5) | 16.4 % | 4.7 % | 17.2 % |
| Classifier: class accuracy, closed set | 99.24 % | 100 % | 99.51 % |
| Out of scope: unknowns rejected | 74.4 % | — | 82.1 % |

Template policies on test, header F1 from 92.63: `resolve` 93.87, `override` 93.51,
`adaptive` 96.24. The policy was chosen on validation before the test run.

## Error analysis (test; diagnosis only, nothing tuned on it)

- **Input VAT and gross on test** are dominated by one document. A €33,931 instrument
  invoice on a scan was overpaid by €3.96, and the difference was refunded later. The
  amount comparison is then `near` (weight −6.1), and the payment stays unmatched, so the
  draft leaves the purchase out as unpaid. A €4,842 document read with the purpose
  `performance_fee` went unmapped. Without these two, `expense.instruments_equipment` is
  within about 1 % (€1,839 of €182,506).
- **Conflict precision** (49 % on test): 83 of the false conflicts come from extraction
  errors, often a breakdown row read twice. A conflict only sends the document to review.
- **Issuer names** on new layouts: 64.6 % recall. Templates recover most of this after one
  reviewed document (+3.6 points header F1 with `adaptive`).

## Open

See DESIGN.md §11:
- review of the tax mapping;
- BMF monthly rates;
- overpayment and refund pairs;
- incoming credit notes;
- §4 Nr. 12;
- the UI.
