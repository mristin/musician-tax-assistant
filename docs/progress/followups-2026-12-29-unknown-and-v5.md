# Progress report: unknown documents (TODO.md S24) and a fresh corpus-v5 test

Date: 2026-12-29. State: S24 is done. A document that prints no amount is out of scope
(D41), chosen on out-of-scope kinds that generator 2.3 puts into the calibration split and
that `test_unknown` never uses. corpus-v5 (new seed, held-out families of corpus-v3/v4) was
generated, read and every model retrained on its train split; its test splits were
evaluated once.

## The problem

On corpus-v4 test 81.4 % of the 156 out-of-scope documents were rejected (corpus-v3:
84.0 %), the price of the threshold from left-out layout families (D36), which accepts
97.3 % of the in-scope documents (corpus-v3: 86.9 %).

## Diagnosis (on the used corpus-v4 test, for understanding only)

| Kind | Documents | Rejected | Similarity, median [10 %, 90 %] | Accepted as |
|---|---:|---:|---|---|
| flyer | 27 | 100 % | 0.191 [0.150, 0.238] | |
| newsletter | 30 | 100 % | 0.182 [0.179, 0.185] | |
| private letter | 30 | 100 % | 0.151 [0.146, 0.157] | |
| recipe | 40 | 100 % | 0.127 [0.119, 0.131] | |
| set list | 29 | **0 %** | 0.439 [0.336, 0.491] | royalty statement (29) |

Threshold 0.2917. The whole loss is the set list: it prints the musician's work titles,
which royalty statements list too, and the class head is confident (median margin 1.0).
Even the old calibration threshold (0.3590) would accept most set lists. The in-scope
documents near the threshold (within +0.03) are almost all unseen layouts:
`statement_compact` (18) and `receipt_folio` (8) on the unseen-template splits, a few
`statement_list` and `receipt_thermal`; `validation` has none. Raising the threshold would
reject exactly the documents D36 rescued.

No out-of-scope document existed outside `test_unknown`, and the held-out classes that D36
used as stand-ins are business documents. A decision needed out-of-scope documents
outside test.

## Out-of-scope kinds for tuning (generator 2.3)

`calibration_unknown_documents` adds unknown-only worlds to the calibration split, after
the variety worlds, in five kinds `test_unknown` never uses: a concert programme (work
titles and composers, half with ticket prices), a rehearsal plan (dates, times, rooms, work
titles), a technical rider (channel list), a café menu (prices) and an instrument
inventory or packing list (half with values). Three of the five print amounts on purpose.
corpus-v4 with 300 of them added (`artifacts/s24/corpus-v4u.json`) keeps its 7,180
documents byte for byte; only the 312 new documents were read.

## Decision basis (no test document)

Models of corpus-v4 (trained on its train split); tuning unknowns scored by the detector
of the full train split; leave-families-out check (`lofo_classifier.py`, shipped C 0.03).

| Rule | Tuning unknowns rejected | programme | rehearsal plan | technical rider | menu | instrument list | In scope accepted (`validation` / `validation_unseen_template` / calibration) | Held-out train families rejected |
|---|---:|---:|---:|---:|---:|---:|---|---:|
| D36 (similarity ≥ 0.2917) | 86.86 % | 100 % | 25.5 % | 100 % | 100 % | 100 % | 98.99 / 100 / 98.30 % | 4.71 % |
| similarity, 10 % quantile (0.3244) | 90.4 % | | | | | | 98.99 / 99.4 / 97.5 % | |
| similarity, 20 % quantile (0.3554) | 98.4 % | | | | | | 96.0 / 98.2 / 95.6 % | |
| **D36 + at least one amount** | **99.68 %** | 100 % | 98.2 % | 100 % | 100 % | 100 % | 98.99 / 100 / 98.30 % | 4.76 % |

The rehearsal plan plays the set list's part (similarity 0.15–0.37, read as a royalty
statement); one of its 55 documents has an amount-like word and passes. The amount rule
changes no in-scope decision on the validation splits or calibration and rejects 2 more of
3,821 documents of held-out train families. The 17 in-scope train documents without an
amount (0.41 %) are all severely degraded raster copies. Whole held-out classes print
amounts and are rejected as before (93.79 % mean). C# reproduces the Python decisions on
calibration (unknown recall 86.86 → 99.68 %, `mtax classify eval`).

Rejected: a higher quantile (it costs 2–4 points of in-scope acceptance for less),
the class margin (set lists and rehearsal plans are confident; unseen in-scope layouts have
the lowest margins), tuning kinds in train (the class head would learn them as a class).

## corpus-v4 test, re-evaluated with the S24 classifier (test already used)

Classifier `m1-4d89ebc9c969`: the same weights and threshold as `m1-dae099b3e49d`, plus
`min_amounts` 1 (the rule is part of the version). Calibration refitted for it; extractor
and reconciler unchanged.

| Measure | first (2026-12-28) | before S24 | after S24 |
|---|---:|---:|---:|
| Unknown documents rejected | 81.41 % | 81.41 % | **100 %** |
| In-scope documents accepted | 97.26 % | 97.26 % | 97.20 % |
| Class accuracy, open set | 95.45 % | 95.45 % | 96.99 % |
| Payments with pipeline fields, F1 | 91.29 | 93.27 | 93.27 |
| Tax draft: gross / output VAT / input VAT error | 13.34 / 2.01 / 19.38 % | 4.45 / 0.73 / 2.30 % | 4.45 / 0.73 / 2.30 % |

The one in-scope document newly rejected is a severely degraded thermal receipt from an
unseen supplier with no readable amount; it changes no draft total. The set lists are now
rejected because they print no amount, and so are all synthetic `test_unknown` kinds: none
of them prints an amount (the flyer prints "Eintritt 15 €", without decimals). On these
kinds the rule separates perfectly by construction; the tuning check above is the estimate
to trust, and an out-of-scope document that prints amounts and resembles a business
document still passes.

## corpus-v5

**Why.** S21–S24 changed decoding, reconciliation and the out-of-scope rule, each measured
on the used corpus-v4 test. corpus-v5 gives them an unbiased test.

**Config.** `configs/synthesis/corpus-v5.json`: seed 20261230; `held_out_families_seed`
20261228, so the held-out families are those of corpus-v3 and v4 (admin_contribution,
contract_form, insurance_schedule, invoice_two_column, receipt_folio, royalty_landscape,
statement_compact; validation family invoice_din5008) and the three corpora stay
comparable; S24 did not need other families. Targets as corpus-v4 plus 300 tuning unknowns
in calibration. Generated with generator 2.3.0 in 812 s: 7,465 documents in 213 worlds,
7,676 pages; **all hard gates pass**. The first attempt crashed in a VAT-mismatch hard case
of a credit note with two-digit VAT (a minus sign was swapped like a digit); fixed so that
every case that did not crash gives the same value. OCR: 2 h 47 min (`mtax ingest batch`).

**What was retrained.** As for corpus-v4 in S16, every model on the corpus-v5 train split,
with the settings of corpus-v4 (no new tuning): classifier `m2-59af19d0b2fe`
(`train_classifier.py --fusion`; fusion won on validation for subtype and purpose, by
0.002 and 0.08 points), extractor `m1-dc172e8a9020` (LightGBM, 228 trees), reconciler
`r1-7ff4761d4abb` (`mtax reconcile train --thresholds 0,-1,0`), calibration refitted on
the calibration split (auto-accept 0.904). They replace the corpus-v4 models in `models/`.
Both equivalence checks pass (classifier 1.4·10⁻⁶ over 74 columns, extractor 9.5·10⁻⁷).

**Validation (before the test run).**

| Split | Class / open set | In scope accepted | Extraction F1 | Payments, pipeline recall (F1) | Tax: gross / output VAT / input VAT |
|---|---|---:|---:|---|---|
| `validation` | 100 / 97.49 % | 97.45 % | 97.79 | 93.10 % (96.43) | 2.09 / 3.79 / 95.34 % |
| `validation_unseen_template` | 100 / 97.81 % | 97.76 % | 97.03 | 93.99 % (96.90) | 1.79 / 0.00 / 0.30 % |
| `calibration` | 100 / 98.83 % | 98.37 % | 97.19 | 92.77 % (96.18) | 0.68 / 1.30 / 0.26 % |

The input VAT error of `validation` (base 8,289 EUR) is one document: a severely degraded
copy of an office invoice whose VAT was read as 7,846.00 EUR on a gross of 9.33 EUR (net
−7,836.67), counted instead of its clean parent, for which no payment was found. A draft
row whose VAT exceeds its gross should never pass; this is a follow-up, not part of S24,
and was not fixed before the test run.

**Test (run once).** See the table in EVALUATION.md, "corpus-v5 test". In short, corpus-v4
first → corpus-v4 re-evaluated → corpus-v5: class accuracy 99.10 → 99.10 → 99.32 %, unknown
documents rejected 81.41 → 100 → 100 % (similarity alone on v5: 82.05 %), in-scope
accepted 97.26 → 97.20 → 97.56 %, extraction F1 96.33 → 96.44 → 97.40, issuer recall
90.63 → 92.73 → 95.52 % (`contract_form` 0/36 → 35/36 → 25/25), payment recall with
pipeline fields 84.29 → 87.58 → 92.14 % (F1 91.29 → 93.27 → 95.76; test_unseen_template
72.94 → 78.97 → 83.70 %), tax draft gross 13.34 → 4.45 → 6.09 %, output VAT 2.01 → 0.73 →
8.73 %, input VAT 19.38 → 2.30 → 8.38 %, auto-accept 83.96 → 83.74 → 94.61 % of values at
99.15–99.16 % precision.

What the fresh test shows beyond the re-evaluation:
- The S21–S23 gains hold on new worlds: payments on unseen statement layouts, contract
  issuers, input VAT far below the 19.4 % of the first corpus-v4 run.
- The tax draft errors are higher than the corpus-v4 re-evaluation, on small bases: output
  VAT 152 of 1,740 EUR (nine income invoices whose payment one side found and the other
  did not), input VAT 2,763 of 32,977 EUR (mixed-use purchases 1,664 EUR, which the truth
  leaves for a split by hand; one receipt's VAT split 654 EUR; copies counted instead of
  the original 529 EUR; two receipts rejected as out of scope 19 EUR).
- Combined payments: 66.7 % recall with annotation fields, 55.6 % with pipeline fields
  (corpus-v4: 94.6 / 90.8 %); 31 of 93 pairs are missed even with annotation fields,
  28 of them on `test_unseen_template` (its annotation recall 86.8 %, corpus-v4 97.2 %). Not
  analysed.
- Compact statements in the held-out layout are rejected as out of scope 18.3 % of the
  time (corpus-v4: 6.4 %), all by the similarity; the amount rule adds none.
- Subtype accuracy 97.89 % (corpus-v4: 98.50 %), with the fusion head for subtype.

## Left open

- An out-of-scope document that prints amounts and resembles a business document passes
  (one menu of 72 in corpus-v5 calibration). The synthetic `test_unknown` kinds print no
  amounts, so 100 % there overstates real use.
- Severe scans whose OCR keeps no amount are now out of scope (two on corpus-v5
  `validation`); they are shown for review.
- A draft row with VAT above its gross (validation, above).
- Combined payments and `test_unseen_template` payments on corpus-v5.
- Compact statements rejected more often on corpus-v5.
- The screenshots were not rendered again with the new models.
