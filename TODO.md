# TODO

Follow-ups to the open items of DESIGN.md §11 and docs/progress/phase-10.md, as decided
by the user on 2026-12-27. Numbers refer to the original list. Steps are done in the order
below; all data changes go into one new corpus (`corpus-v2`) so every model is retrained
only once.

## Decisions

| # | Item | Decision |
|---|---|---|
| 1 | `string.Normalize` is a no-op under `InvariantGlobalization` | Fix; retrain every model |
| 3 | Desktop UI (Avalonia), per-platform packages | Later, after the models are finished |
| 4 | Template policy for unseen layouts | More training data for edge cases: +500 train, +500 test documents |
| 5 | Tax drafts: output VAT +393 %, input VAT +49 %, `income.services` +43 % | Fix; make the data resemble real German musician paperwork; literature survey first |
| 6 | Credit notes/cancellations added instead of subtracted; no foreign currency | Fix sign handling; add an exchange-rate client (at least today's rates) |
| 7 | VAT breakdown rows only 54 % exact | Label the columns in the generator; +200 train, +200 test documents |
| 8 | Constraint conflicts catch only 10 % of real inconsistencies | More training data; fix |
| 9 | Purpose conformal sets cover 94.8 % (target 95 %) | More training data; fix |
| 10 | Partial payments not modelled | Model them (generator, reconciliation, evaluation) |
| 11 | XML e-invoices scored against printed values; XRechnung conformance unverified | Accepted as is |

## Steps

- [x] **S1. Literature survey** (#5): German musicians' invoices, expenses, VAT categories,
      royalties, credit notes, partial payments, foreign currency, EÜR lines →
      `docs/research/german-musician-paperwork.md`.
- [x] **S2. Unicode normalization** (#1): replace `string.Normalize` with a self-contained
      NFC/NFKC implementation (or turn off `InvariantGlobalization` where acceptable);
      tests with ligatures and decomposed accents; drop the `LatinComposition` workaround
      if it becomes redundant.
- [x] **S3. Analyse the tax-draft errors on validation** (#5): where do the excess
      `income.services` and the VAT errors come from (no test data used for decisions).
- [x] **S4. Generator realism** (#5): adjust the world generator to the survey's
      distribution (VAT categories of outgoing invoices, expense categories and rates,
      royalty statements, amounts).
- [x] **S5. VAT breakdown labels** (#7): annotate rate, net, VAT and gross columns of
      VAT breakdown rows; extractor labels and evaluation.
- [x] **S6. Credit notes and cancellations** (#6): generate them with references to the
      original document; subtract them in tax drafts; evaluation rows.
- [x] **S7. Partial payments** (#10): deposits, instalments, final invoices in the
      generator; reconciliation of one document to several payments; evaluation.
- [x] **S8. Foreign currency** (#6): exchange-rate client (ECB reference rates) as an
      explicit, opt-in command outside the offline core; local rate cache; conversion in
      tax drafts at the payment-date rate; documents still excluded when no rate is known.
- [x] **S9. "No VAT" constraint** (#5, #8): conflict when a VAT amount appears on a
      document whose printed statement says no VAT is charged; more inconsistency kinds
      in the generator so the conflict detector has data to learn from.

  Notes on S1–S9:
  - Decisions D27–D30 record the main choices.
  - Template policy (#4): the new `adaptive` policy has no parameter. On corpus-v1
    validation (known layouts) with the old models it scores F1 97.67, against
    `resolve` 97.70 and `override` 95.04. It is judged on `validation_unseen_template`
    after retraining.
  - Skipped on purpose: incoming supplier credit notes, and the §4 Nr. 12 exemption
    for rehearsal-room rent (done later as S14).
- [x] **S10. Corpus v2** (#4, #7, #8, #9): extra edge cases for unseen layouts
      (+500 train, +500 test), VAT breakdowns (+200/+200), inconsistencies, purpose
      variety; generate, validate, ingest (OCR), export features.
- [x] **S11. Retrain everything** (#1 and all data changes): classifier, extractor,
      reconciler, calibration; template policy rule chosen on validation only.
- [x] **S12. Evaluate once on test**; update model cards, progress reports, DESIGN §11,
      EVALUATION.md; remove finished items here.

  Results: docs/progress/followups-2026-12-27.md. Decisions D27–D31.
- [x] **S14. Supplier credit notes, exempt rent** (asked on 2026-12-28): generator 2.1
      (`credit_note_incoming`, `exempt_rent`), corpus-v3, classifier and tax-draft rules.
- [x] **S15. Issuer names on new layouts** (asked on 2026-12-28): block features and a
      leave-families-out check for the extractor; everything retrained on corpus-v3 and
      evaluated once on its test splits.

  Results: docs/progress/followups-2026-12-28.md. Decisions D32–D33.
- [ ] **S13. Later** (#3): Avalonia UI and self-contained packages per platform.
