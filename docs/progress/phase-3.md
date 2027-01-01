# Progress report: Phase 3 (classification)

Date: 2026-12-27. State: milestones 1–5 of DESIGN.md §7.4.10 implemented and measured on
Linux; nothing is committed yet, so the CI matrix (Windows, macOS) has not run.

## Milestones

| # | Milestone | State |
|---|---|---|
| 1 | `mtax ingest batch`; `Features` project (normalization, profile, labels, vocabularies, TF-IDF, dense features); `mtax features export`; classification schema | done |
| 2 | Training environment and M1 (linear SVM per head); `Classification` project (linear scorer, e-invoice and VAT rules, out-of-scope detector); `mtax classify file` | done |
| 3 | `mtax classify eval`: metrics, bootstrap intervals, strata, out of scope; M1 on `validation` | done |
| 4 | M2 (LightGBM fusion, ONNX), equivalence test, ship decision on `validation` | done; fusion ships for `class` only |
| 5 | Test splits once for the shipped model; model card, progress report, documentation | done |

## Results

All numbers are on synthetic `corpus-v1` and are an upper bound for real documents. The
shipped model is `m2-b4f31b9d9ead`; details in
[models/doc-classifier/README.md](../../models/doc-classifier/README.md).

- **Validation** (302 documents), M1 vs M2: class accuracy 99.67 vs 100.00 %, subtype
  99.34 % for both, purpose 99.62 %, direction 99.67 %, printed VAT treatment 100 %.
  Fusion beat the SVM on validation macro-F1 only for `class`, so by the
  pre-registered per-head rule it ships there and nowhere else.
- **Test** (run once, 1,077 documents, 95 % bootstrap over worlds):

  | Head | Accuracy | Macro-F1 |
  |---|---|---|
  | class (closed set, 921) | 99.24 [98.30, 99.89] | 99.47 [98.65, 99.95] |
  | subtype (921) | 97.29 [95.83, 98.43] | 97.56 [95.80, 98.71] |
  | direction (921) | 99.78 [99.45, 100.00] | 99.76 [99.37, 100.00] |
  | purpose (768) | 94.66 [91.30, 97.51] | 91.49 [85.06, 95.84] |
  | printed VAT treatment (767) | 99.35 [98.86, 99.76] | 98.77 [97.29, 99.74] |
  | class with unknown (1,077) | 90.06 [85.61, 93.80] | 90.10 [86.93, 92.72] |

- **Out of scope**: AUROC 91.87 %; at the calibrated threshold 93.03 % of in-scope
  documents are kept and 74.36 % of unknowns rejected.
- **Equivalence**: C# reproduces the training script's scores (46 columns) within
  1.6·10⁻⁶.
- **Speed**: the whole corpus (4,097 documents) was ingested once with OCR in 98 minutes
  on 11 threads; feature export takes 23 s, training M1 and M2 about 3 minutes,
  classifying 1,077 ingested documents 14 s.
- Tests: 131 unit tests, 8 integration tests (fixture documents classified with class
  accuracy ≥ 0.9 and subtype accuracy ≥ 0.8, byte-identical output on repetition).

## Error analysis (test, for the next iteration; nothing was changed after it)

- **Setlists**: 40 of 41 unknown setlists are accepted as royalty statements, which make
  up all accepted unknowns. Both are lists of song titles. The maximum class score
  separates unknowns better (AUROC 96.9 % vs 91.9 %), but it was not the pre-registered
  detector and is only reported.
- **Unseen template and supplier together**: 30 thermal receipts of `test_unseen_joint`
  fall below the similarity threshold. The detector measures closeness to the training
  layouts, so a new layout from a new shop looks foreign.
- **Unseen suppliers**: purpose accuracy drops to 85.7 % and subtype to 94.1 %. Hotel
  folios from unseen hotels are read as till receipts (13), accommodation as sheet music
  (8): the models learned supplier names as shortcuts. Candidates: mask the issuer's
  name like the user's own, and generate more suppliers per purpose.
- Receipts read as invoices (6): all thermal receipts of unseen templates, mostly clean
  native PDFs, so the cause is the layout, not OCR.

## Problems found and fixed on the way

- **Generator-only words**: "(fiktiv)" and "synthetisches Muster ohne Rechtswirkung" were
  among the strongest class features, because the generator prints them on some families
  only. They are now removed with the marker (D21).
- **Direction of out-of-scope documents**: returning `unknown` counted as an error for
  in-scope documents rejected by mistake; direction is now always the best guess from the
  subtype, and the review list says `out_of_scope`.
- **ONNX opset**: `onnxmltools` converts LightGBM up to opset 15, not 17; the dry run had
  not noticed, because no fusion head was shipped there.
- **Early look at the test splits**: during the dry run on 15 % of the corpus (651
  documents ingested at the time) one evaluation of a throwaway M1 included the test
  splits by mistake. Its report was deleted; no setting was chosen after it, and the
  model, thresholds and ship rule shipped were fixed on validation and calibration
  before the single test run above.

## Not done / open

- FastText and the character CNN (DESIGN.md §7.4.4) are deferred: the linear models are
  near the ceiling on validation, and the open problems above are about data and the
  out-of-scope detector, not model capacity.
- Supplier shortcut and setlists (see error analysis).
- No real document has been measured.

## Next

Phase 4 (field extraction), on top of `IngestedDocument` and the predicted class.
