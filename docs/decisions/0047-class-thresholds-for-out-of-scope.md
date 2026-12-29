# D47: Out-of-scope threshold per predicted class, never above the pooled one

Date: 2026-12-29 (S35).

**Context.** On the corpus-v5 test, 18.3 % of the compact bank statements
(`statement_compact`, a held-out layout) were rejected as out of scope, all by the
similarity (corpus-v4: 6.4 %). `statement_compact` is held out of every non-test split, so
the cause was looked for on proxies only:

- the S34 proxy corpus (`artifacts/s34/proxy`: 1,230 documents, generator 2.3 with the
  corpus-v5 settings, seed 20261340, held-out families seed 20261341, validation worlds
  that print the compact statement; read by the shipped models, which never saw it): 8 of
  91 compact statements rejected (8.8 %), 4 of them clean native PDFs, similarity
  0.257–0.293 against the threshold 0.2967;
- the leave-family-out check on corpus-v5 train (`lofo_classifier.py`, D36), which holds
  out the train statement families in turn;
- the tuning unknowns of corpus-v5 `calibration` (D41) and whole held-out classes as the
  check that no out-of-scope document gets through.

The similarity was not wrong about these documents; the threshold was pooled. The D36
threshold keeps 95 % of all in-scope train documents scored against the other layout
families, so it keeps 95 % on average over classes whose documents are alike to very
different degrees. A bank statement's words are about half party names (the share of the
word block's weight on words of party names: 46–58 % in the four train statement families,
10 % in `invoice_english`, 18 % in `receipt_quittung`), the rest dates and amounts: even a
statement in a *known* layout from another world scores only about 0.37 (median), against
0.77–0.80 for the train receipt families.
So statements and receipts took most of the pooled 5 %: of the held-out train families,
`statement_boxed` lost 8.6 % and `receipt_quittung` 15.0 %, contracts and administrative
letters almost none. The compact statement is the extreme case: no reference column (no
"Rechnung", "Miete", "Gage"), 88 word terms against about 150, 27 % of the weight on label
words, so it sits at the lower edge of the statements, where the pooled threshold cuts.

Variety in training was not the cause to fix: the nearest train documents of every compact
statement are statements (boxed, list, export, blocks), and the similarity of a statement
to its own layout in other worlds is already low. Leaving the same world out as well as
the family (party names repeat inside a world) moved the pooled threshold by 0.003 only.

**Decision.** `train_classifier.py` adds `class_thresholds` to the out-of-scope rule in
`model.json`: per class, the quantile of the same leave-family-out scores that keeps 95 %
of that class's in-scope train documents, **but never above the pooled threshold**. The
class is the one the class head predicts (the e-invoice rule gives `invoice`).
`OutOfScopeSpec.ThresholdFor` applies it; `OutOfScopeResult.Threshold` reports the
threshold applied. A class with fewer than 20 train documents keeps the pooled threshold.
The amount rule (D41) is unchanged. On corpus-v5 train: bank statements 0.2807, receipts
0.2727, royalty statements 0.2966, every other class the pooled 0.2967. The thresholds are
part of the model version.

No weight changed: `train_classifier.py --fusion` on the corpus-v5 features gives
byte-identical SVM weights, reference vectors and vocabulary; the two ONNX fusion heads
differ only in the random graph name that the converter writes, so the shipped ONNX files
were kept and `model.json` names them. Classifier `m2-59af19d0b2fe` → `m2-684ba254e987`;
calibration refitted for it (identical apart from the classifier version).

**Decision basis (no test document).**

| Data | Before (pooled) | After (class thresholds) |
|---|---:|---:|
| Proxy, compact statements rejected | 8 of 91 (8.79 %) | 5 of 91 (5.49 %) |
| Proxy, in-scope accepted (all families) | 96.68 % | 97.68 % (hotel folios rejected 10 → 2 of 231) |
| Leave-family-out, held-out train families rejected (with the amount rule) | 4.69 % | 3.11 % |
| … `statement_boxed` / `statement_list` | 8.60 / 4.73 % | 5.73 / 3.64 % |
| … `receipt_quittung` / `receipt_thermal` | 15.04 / 5.33 % | 5.01 / 4.19 % |
| Whole classes held out, rejected (mean) | 92.97 % | 92.97 % |
| `calibration` tuning unknowns rejected (similarity alone) | 99.68 % (90.38 %) | 99.68 % (90.38 %), every kind unchanged |
| `calibration` in scope accepted | 98.37 % | 98.86 % |
| `validation` / `validation_unseen_template` in scope accepted | 97.45 / 97.76 % | 97.45 / 97.76 % |

The out-of-scope documents of `calibration` that the class head reads as receipts (77
menus and inventories with values) score at most 0.252, below the receipt threshold
0.2727, except the one menu that passed before as well (0.304); none is read as a bank
statement.

**Rejected.**
- A full per-class quantile (also raising the threshold of classes whose documents are
  alike): administrative letters, contracts and insurance have two train families each,
  so their quantile (0.43–0.58) comes from one pair of layouts, and a third layout would
  be rejected on that evidence. D36's objection to a per-class threshold was to one fitted
  on calibration documents in known layouts; this one keeps the leave-family-out scores.
- Weighting the words by how class-specific they are (one minus the class entropy of the
  term): compact statements rejected 2.2 % on the proxy, but the tuning unknowns fell to
  95.2 % (concert programmes 100 → 78 %), because the programmes then look like royalty
  statements.
- Fewer or more neighbours (k = 1, 2, 3, 10): within one point of k = 5 on every check.
- A statement layout without references among the variety families (D36): it would copy
  the held-out family into training.

**Consequences.** The threshold is lower for bank statements and receipts only; an
out-of-scope document that the class head reads as one of them passes if its similarity
lies between 0.27–0.28 and 0.2967 and it prints an amount (none of the tuning kinds
does). corpus-v5 test, re-evaluated (test already used): compact statements rejected
19 → 8 of 104 (18.27 → 7.69 %), in-scope documents accepted 97.56 → 98.37 %, unknown
documents rejected 100 → 100 % (similarity alone 82.05 % unchanged), open-set class accuracy
97.29 → 98.02 %. Reversible: an empty `class_thresholds` restores D36 + D41.
