# D45: A field misread on a copy is no evidence against it; the copy whose amounts agree counts; an impossible VAT is never counted

Date: 2026-12-29 (S33).

**Context.** On corpus-v5 `validation` the input VAT of the tax draft deviated by 95.3 %
(base 8,289 EUR), all from one document: a severely degraded raster copy of a 49.33 EUR
office invoice, read with a gross of 9.33 EUR ("49,33" lost its first digit), no net and a
VAT of 7,846.00 EUR ("7.846" taken from another line). The draft counted the copy and left
its clean original out as "no payment found". The corpus-v5 test lost 529 EUR of input VAT
to copies counted instead of their original, and S22 saw a "6,50." receipt copy counted
next to its original. The causes, found with the pipeline fields of `validation`,
`validation_unseen_template`, `calibration` and `train` (`artifacts/s33`), all in code that
does not depend on the split:

1. **Copy and original were not grouped.** The evidence pair model (D25) counts its weights
   on annotated pairs, and on annotation fields a copy never differs from its original: the
   level `differ` is seen only in non-matches (number −6.78, amount −6.34, issuer `none`
   −6.34). One misread field therefore outweighs every agreeing field. The invoice above:
   number equal (+3.46), date same (+0.59), issuer high (+0.75), amount 9.33 against 49.33
   (−6.34): −1.54, below the threshold 0. Of the grouping misses (pairs of one transaction
   in two groups), all 6 on `validation` and `calibration`, 3 of 5 on
   `validation_unseen_template` and about half of the 88 on `train` were of this kind: one number, gross or issuer off by an OCR error ("INV-81245" for
   "INV-01245", "G5-…" for "GS-…", "Taxt Somnier"), the other fields equal.
2. **The ungrouped copy took the payment.** The transfer's reference held the number
   "26/355", so the copy alone matched the transfer (the number links regardless of the
   amount), and the original was left without one; its statements cover the year, so it
   became "no payment found" (D29). The copy was counted with its payment date.
3. **The draft had no check on the amounts it counts.** A VAT eight hundred times the gross
   (net −7,836.67) went into the Vorsteuer. Within a group, the draft also took any copy
   with amounts (D38) before the one whose amounts agree.

**Decision.**
- `Reconciler.CompareEvidence`: a field that differs only as OCR misreads differ is set to
  `na` (no evidence), when the rest of the pair agrees:
  - the number, if it is one character off (dropped, added, or one of a fixed list of
    confusable pairs such as 0/8, 0/6, 6/8, 3/8, 1/7, 5/S, 1/I, G5/GS; digits next to each
    other, such as 5/6 or 8/9, are not confusable, so consecutive numbers stay apart), the
    grosses are equal and of one sign (a cancellation repeats the amount, negative, under
    the next number: the one false pair this rule made on `train` before the sign was
    required), and the date is the same or the issuer agrees, nothing disagreeing;
  - the gross, if its digits are one digit off in the same way, the numbers are equal and
    the date or issuer agrees, nothing disagreeing;
  - the issuer name, if number, gross (one sign) and date are all equal.
  Two amounts one digit apart without an equal number (two purchases in one shop) stay
  apart. The weights are unchanged: refitted on corpus-v5 train, `mtax reconcile train`
  gives the same model (`r1-7ff4761d4abb`), as annotation fields never hold such a pair.
  No model was retrained.
- `TaxDraftBuilder`: among equally reviewed documents of a group, the one whose amounts
  agree counts first (a plausible VAT; net + VAT = gross within a cent when all three were
  read), then any with amounts, then with a date, then the smallest id.
- `TaxDraftBuilder`: a VAT that no rate allows — negative, or above 30 % of the net (the
  highest EU rate is 27 %) — is never counted: the gross (else the net) counts with VAT
  unknown, and the existing warning "VAT unknown for #…" flags the document for review. No
  new text in the interface.

Rejected: retraining the evidence model on pipeline fields (the train split's OCR errors
would teach the weights, but they would shift with every extractor and the clean pairs
would be counted twice); a fuzzy issuer comparison for every pair (it also feeds the payment
model, and two shops with similar names are common); a date level for misread years (it
would merge daily purchases of one shop, which differ by one digit of the day).

**Consequences.** Pipeline fields, shipped models, `mtax tax eval` (gross / output VAT /
input VAT error), before → after:

| Split | Gross | Output VAT | Input VAT | Evidence grouping misses (all draft classes) |
|---|---|---|---|---|
| `validation` | 2.09 → 1.75 % | 3.79 → 0.00 % | 95.34 → 0.22 % | 6 → 2 |
| `validation_unseen_template` | 1.79 → 1.12 % | 0.00 → 0.00 % | 0.30 → 0.30 % | 5 → 4 |
| `calibration` | 0.68 → 0.52 % | 1.30 → 1.30 % | 0.26 → 0.12 % | 6 → 1 |
| `train` | 1.00 → 0.62 % | 1.77 → 1.77 % | 0.40 → 0.12 % | 88 → 63 |

No false pair on any of these splits, before or after. With `mtax reconcile eval`
(invoices and receipts, pipeline fields) the grouping recall rises on `validation` from
92.68 to 97.56 % (transactions counted twice 6 → 2) and on `calibration` from 94.08 to
97.04 %, precision unchanged; payment recall on `validation` 93.10 → 94.98 %. corpus-v5
test, re-evaluated (test already used, not looked at for the decision): input VAT 8.38 →
4.97 % (copies counted instead of their original 529 → 56 EUR, a misread VAT split
670 → 15 EUR), output VAT 8.73 → 7.58 %, gross 6.09 % unchanged, grouping unchanged. The VAT check alone (old grouping)
gives `validation` input VAT 0.88 %: the copy's VAT is no longer counted, but the original
is still left out. The VAT check also changes the truth draft, which is built by the same
code: the generator prints a wrong VAT on some hard cases (61.43 + 23.57 = 85.00), and
these now count with VAT unknown on both sides (input VAT base `calibration` 16,440.61 →
16,417.04 EUR, `train` 74,531.58 → 74,445.62 EUR; output VAT bases unchanged). The output
VAT of `validation` fell to 0 because an income invoice read with a net above its gross
(a negative VAT) now counts its gross with VAT unknown.

Left: copies whose number has two misread characters or a misread year, issuer names read
partly ("Kammertonforan" against "Kammertonforum", level `some`) when the number is missing,
and the two insurance notices of `validation` whose policy numbers differ in a 2/3 (not a
confusable pair). Reversible.
