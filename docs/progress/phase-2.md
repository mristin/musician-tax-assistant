# Progress report: Phase 2 (ingestion)

Date: 2026-12-27. State: milestones 1–6 of DESIGN.md §7.3.10 implemented and measured on
Linux; nothing is committed yet, so the CI matrix (Windows, macOS) has not run.

## Milestones

| # | Milestone | State |
|---|---|---|
| 1 | `Ingestion` project, `IngestedDocument` schema, limits, sniffing, layout, `mtax ingest file` | done |
| 2 | CII and UBL readers, embedded files, discrepancy check | done; XML conformance not checked by a validator |
| 3 | PDFium renderer; renderability gate in `mtax synth validate` | done |
| 4 | `Evaluation` project, `mtax ingest eval` for native and XML | done |
| 5 | PP-OCRv5 through ONNX Runtime, fetch script, model card | done |
| 6 | Tesseract reference, benchmark on the test splits | done |

## Results

All numbers are on synthetic `corpus-v1` and are an upper bound for real documents.

- **Native PDFs** (text layer, all 4,097 documents): CER 0.00 %, WER 0.02 %, box recall
  99.99 %.
- **E-invoices** (XML-only documents): every annotated field read exactly, by plain
  parsing, without machine learning. Hybrid PDFs: the field mismatches against the
  PDF's annotation all come from values the generator prints but does not put into the
  XML (service period start, net unit price after discount, tax number next to a VAT ID,
  printed VAT treatment); they are reported as discrepancies, as designed.
- **OCR** (test splits, raster and mixed, 400 documents, 37,919 visible tokens):

  | Engine | CER | WER | Box recall |
  |---|---|---|---|
  | PaddleOCR PP-OCRv5 (shipped) | **2.54 %** | **6.85 %** | **95.4 %** |
  | Tesseract 5 `deu+eng` (reference, out of the box) | 15.17 % | 22.11 % | 76.8 % |

  PaddleOCR on undegraded and lightly degraded scans: 0.23–0.25 % CER; medium 2.56 %;
  severe 26.4 %. Details per stratum in
  [models/ppocr-v5-latin/README.md](../../models/ppocr-v5-latin/README.md).
- **Speed**: 15–20 s per A4 page on one core (Xeon E-2276M); a full evaluation of the
  test splits takes about 25 minutes with 12 threads.
- Tests: 109 unit tests, 7 integration tests (native and XML read exactly, OCR of a
  clean scan with CER < 3 % and byte-identical output across parallel runs).

## Problems found and fixed on the way

- **Detection at 1600 px** (the first design default) lost small print: detection now
  runs at full resolution (`det_max_side` 4000).
- **Time limit in evaluations**: a 30 s page limit aborted most OCR pages under parallel
  load (first validation CER 34.6 %). The limit is now 120 s and switched off in
  evaluations, since scores must not depend on load.
- **Native crash** in parallel runs: a `RunOptions` object was finalized during a native
  call; options are now disposed deterministically.
- **Decorative rules**: lines of dashes on thermal receipts doubled the CER (5.15 %
  before) although no OCR engine reports them; the metric now leaves them out on both
  sides and counts them.
- **Tesseract harness**: the `tsv` config file is not found with `--tessdata-dir`, which
  silently produced empty output; the script now sets `tessedit_create_tsv` and stops on
  that error.

## Not done / open

- Severely degraded scans (CER 26 %): candidates are preprocessing (contrast, deskew)
  and an own recognizer trained on synthetic crops (deferred, DESIGN.md §7.3.6).
- Reading order: XY-cut reads table columns column by column; later phases use the
  word geometry, not the order.
- Worker-process isolation for untrusted files is postponed to Phase 9.
- No real document has been measured.
- PP-OCRv6 small was fetched for comparison; its detector is three times slower and it
  was not benchmarked further.

## Next

Phase 3 (document classification), on top of `IngestedDocument`.
