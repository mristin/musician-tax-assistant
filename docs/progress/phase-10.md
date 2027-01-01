# Progress report: Phase 10 (tax drafts)

Date: 2026-12-27. State: DESIGN.md §7.11 is implemented. The mapping is shipped
**unreviewed**. Nothing is committed.

## Results (synthetic corpus-v1; pipeline drafts against annotation drafts)

| | Validation (8 archives) | Test (23 archives, once) |
|---|---:|---:|
| Gross, relative absolute error per position | 11.19 % | 16.43 % |
| Exact position totals | 81.16 % | 68.27 % |
| Output VAT, relative error | 12.36 % | 393.50 % |
| Input VAT, relative error | 6.45 % | 49.24 % |

Royalties, insurance and social insurance were exact in 22–23 of 23 test archives.

## Error analysis (test, for the next iteration)

- `income.services` is overstated on test (83,615 EUR against 58,405 EUR). Direction is
  right for 99.8 % of invoices (Phase 3 report), so the excess comes from amounts or
  grouping on unseen outgoing-invoice layouts. The cause has not been analysed yet.
- Output VAT: most outgoing test invoices carry no VAT (small business, exempt teaching,
  reverse charge), so the truth base is small and any VAT read from such a document
  weighs heavily. A VAT total on a document whose printed VAT statement says
  "no VAT" should be a constraint conflict (Phase 5); that check does not exist yet.
- On validation, the first evaluation double-counted royalty and insurance statements
  (gross error 44.6 %) because only invoices and receipts were grouped. All draft classes
  are grouped now.

## Design gaps (open)

- Credit notes and cancellations are added as absolute values instead of being
  subtracted; this affects both drafts alike, so the evaluation cannot see it.
- The mapping must be reviewed by a qualified person. EÜR follows cash accounting; the
  draft prefers payment dates, but rules for recurring payments around the turn of the
  year, depreciation of instruments and mixed private/business use are not modelled.
- No exchange rates (foreign-currency documents are excluded and listed).
