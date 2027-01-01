# D46: A combined transfer may pay an invoice up to a year old and is searched before instalments; an undated invoice can be a part of a sum

Date: 2026-12-29 (S34).

**Context.** On the corpus-v5 test, combined payments (one transfer for two invoices) were
found for 55.6 % of their pairs with pipeline fields and 66.7 % with annotation fields,
against about 95 % on corpus-v4; 28 of the 31 pairs missed with annotation fields were on
`test_unseen_template`. The causes were found without the test splits. `calibration`
showed the problem too (annotation fields 68.2 %, 7 of 22 pairs missed), and so did `train`
(91.0 %, 11 of 122). All are in the sum search of the reconciler (D28), not in reading:

1. **The older invoice was outside the window.** The generator merges two on-time payments
   of one customer into one transfer dated at the later one (`CombineTransfers`, unchanged
   since generator 2.0), so the older invoice may be months older: on the non-test splits of
   corpus-v5 the gap between an invoice and its combined transfer reaches 286 days. The sum
   search linked a part only inside the candidate window, 30 days before to 180 days after
   the document date. Every pair beyond 180 days was missed: 4 of 4 on `calibration`, 10 of
   10 on `train` (corpus-v4 train: 11 of 11, a smaller share).
2. **Without a reference column the newer part was lost too.** With a reference, the newer
   invoice takes the transfer one-to-one by its number and only the older part is missed.
   The held-out compact statement (`statement_compact`, only in the `test_unseen_template`
   and `test_unseen_joint` archives) prints no reference column, so nothing anchors the
   transfer, the search for the whole sum fails on the older part, and both pairs are
   missed. This is why the misses gather on `test_unseen_template`; the larger share of old
   parts in the corpus-v5 worlds explains the drop against corpus-v4.
3. **Instalments of another invoice took a part.** On a statement without references, two
   instalments of another invoice of the same customer (whose amount was not read) summed
   to the gross of one part of a combined transfer. Instalments were searched before
   combined transfers, so they took that part: a false partial payment, and the combined
   transfer was lost (compact proxy below: 16 false pairs, 3 combined pairs).
4. **An undated invoice was never a part.** The representative of an evidence group in the
   sum search had to have a date, so an invoice printed without one (a hard case of the
   generator) never completed a combined or partial payment, even when it took the transfer
   by its number (`calibration`: R010229 + R010230).

No non-test split holds a statement without a reference column, and the leave-family-out
check of payments (D39) holds out only train families, which all print one. Two proxies were
added:
- `mtax reconcile eval --without-references` reads and annotates every statement line
  without its reference, as the compact statement prints it. It showed the second cause on
  `calibration` (combined 54.5 % with annotation fields) and `train` (83.6 %).
- A fresh corpus of 1,230 documents (generator 2.3, corpus-v5 settings, seed 20261340,
  held-out families seed 20261341, validation split only; `artifacts/s34/proxy`), whose
  held-out families leave the compact statement in, OCR-ingested and read by the shipped
  models, which never saw that layout (nor `invoice_two_column`, held out in corpus-v5 and
  present there). Scored on the 15 archives with a compact statement
  (`--worlds-with-family statement_compact`), it showed the third cause.

**Decision.** `Reconciler.SumMatches`:
- The evidence parts of a combined transfer may be up to `MaxCombinedDays` = 366 days older
  than the transfer (still at most 30 days younger). The exact sum to the cent, the link of
  every part by name or number and a unique subset (D28) carry the wider window. The
  one-to-one candidates, partial payments and the unpriced matches keep 180 days.
- When a one-to-one match is completed to a combined payment, only parts no larger than
  the remaining amount are candidates, so larger invoices of the same customer no longer
  take places among the twelve candidates.
- Combined transfers (one line, several invoices) are searched before instalments (one
  invoice, several lines). A combined transfer needs two or three invoices that sum to one
  booked amount; instalments of one invoice rarely imitate that.
- A group's dated copy speaks for it in the sum search, an undated one only if no copy is
  dated; undated evidence has no window there, as for the one-to-one candidates, and comes
  last in the order by distance in time.

No model was retrained: the pair weights and thresholds are fitted on pairs, not on the
assignment, so `mtax reconcile train` gives the same model. No new interface text.

Rejected: a wider window for every candidate pair (the payment model scores `later` low for
a reason: a lone transfer to the same customer months later is usually another invoice);
matching a part by the number in the reference alone without a sum (it fails on short
numbers contained in longer ones, and a compact statement has no reference).

**Consequences.** Combined payments found (`mtax reconcile eval`, row "combined payments"),
annotation / pipeline fields, before → after:

| Data | Combined payments | False pairs (all kinds) |
|---|---|---|
| `validation`, `validation_unseen_template` | 100 / 100 → 100 / 100 % | unchanged (0) |
| `calibration` | 68.18 / 68.18 → 100 / 100 % | unchanged (0 / 1) |
| `train` | 90.98 / 86.33 → 97.54 / 94.87 % | unchanged (6 / 17) |
| `calibration` without references | 54.55 / 54.55 → 100 / 100 % | unchanged |
| `train` without references | 83.61 / 79.49 → 97.54 / 96.58 % | unchanged |
| leave-family-out, corpus-v4 train | 91.63 / 88.79 → 98.68 / 95.52 % | unchanged |
| compact proxy | 85.71 / 85.71 → 100 / 100 % | 17 / 18 → 1 / 2 |

The undated rule also completes instalments of undated invoices (train: 19 / 14 more
partial pairs). True pairs found with pipeline fields (`payment_misses.py`): calibration
90.15 → 91.09 %, train 87.80 → 88.27 %, leave-family-out 90.62 → 91.06 %. Tax draft with
pipeline fields, gross / output VAT error: calibration 0.52 / 1.30 → 0.29 / 0.00 %, train
0.62 / 1.77 → 0.51 / 0.00 % (income invoices whose payment was not found), `validation` and
`validation_unseen_template` unchanged. Searching combined transfers first changes nothing
on the corpus-v5 splits (identical details); it acts only where instalments could imitate
a part, as on the proxy.

corpus-v5 test, re-evaluated (test already used, not looked at for the decision):
combined payments 66.67 → 98.93 % with annotation fields, 55.56 → 61.11 % with pipeline
fields (`test_unseen_template` 39.13 → 100 % and 39.13 → 45.65 %); tax draft output VAT
7.58 → 1.16 %, gross 6.09 → 5.79 %. The gap left with pipeline fields on
`test_unseen_template` does not show on any non-test split nor on the compact proxy
(21 of 21 there, five on `invoice_two_column`); it needs another proxy or a new corpus to
be understood, and was not looked into on test.

Left: a combined transfer whose anchoring invoice has no amount read (the sum cannot be
checked; 3 pairs on `train`), and parts older than a year. Reversible.
