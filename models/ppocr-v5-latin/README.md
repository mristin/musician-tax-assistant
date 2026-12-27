# Model card: ppocr-v5-latin

OCR models used by `PaddleOcrEngine` (DESIGN.md §7.3.6). Fetched by
`python3 dev/fetch_models.py ppocr-v5-latin`, which checks every hash.

| File | What | Size | SHA-256 |
|---|---|---|---|
| `det.onnx` | PP-OCRv5 mobile text detector (DB) | 4.8 MB | `4d97c44a20d30a81aad087d6a396b08f786c4635742afc391f6621f5c6ae78ae` |
| `rec.onnx` | PP-OCRv5 mobile Latin recognizer (CTC) | 7.9 MB | `b20bd37c168a570f583afbc8cd7925603890efbcdc000a59e22c269d160b5f5a` |
| `dict.txt` | character dictionary of the recognizer | 1.6 KB | `3c0a8a79b612653c25f765271714f71281e4e955962c153e272b7b8c1d2b13ff` |

- **Source**: ONNX conversions of the official PaddleOCR weights by the RapidOCR
  project, `https://www.modelscope.cn/models/RapidAI/RapidOCR` (paths in
  `dev/fetch_models.py`). The URLs point to the `master` branch, so the hashes, not the
  URLs, pin the files.
- **License**: Apache-2.0 (PaddleOCR and RapidOCR); see THIRD_PARTY_NOTICES.md.
- **Training data**: PaddlePaddle's; not known to us in detail. No document of this
  project was used to train or tune the weights.
- **Settings** (tuned on `validation` only): 200 dpi, detection at full resolution
  (`det4000`), binary threshold 0.3, box threshold 0.6, unclip 1.5, drop score 0.5.
  200 dpi beat 150 dpi on validation (visible CER 2.46 % vs 2.91 %).

## Benchmark (synthetic `corpus-v1`, test splits, raster and mixed documents)

400 documents, 410 pages, 37,919 visible tokens; date 2026-12-27; pipeline
`1.0.0+ppocr-v5-latin/det4000-t0.3-b0.6-u1.5-d0.5-h1`. Tesseract 5 (`deu+eng`,
tessdata_best, `--psm 3`, same 200 dpi page images, no preprocessing) is the reference.

| Stratum | Tokens | PaddleOCR CER / WER / box recall | Tesseract CER / WER / box recall |
|---|---|---|---|
| all | 37,919 | **2.54 % / 6.85 % / 95.4 %** | 15.17 % / 22.11 % / 76.8 % |
| raster, no degradation | 8,649 | 0.23 % / 1.63 % / 96.6 % | 2.32 % / 7.26 % / 86.3 % |
| raster, light | 17,272 | 0.25 % / 1.69 % / 97.7 % | 2.79 % / 7.27 % / 88.7 % |
| raster, medium | 7,453 | 2.56 % / 11.51 % / 95.1 % | 36.13 % / 52.42 % / 56.0 % |
| raster, severe | 2,601 | 26.40 % / 49.98 % / 75.1 % | 89.27 % / 97.66 % / 9.4 % |
| mixed (light) | 1,944 | 0.07 % / 0.36 % / 98.0 % | 0.60 % / 2.62 % / 98.0 % |

Per split, PaddleOCR CER: test_iid 4.13 %, test_unseen_supplier 1.13 %,
test_unseen_template 1.77 %, test_unseen_joint 1.70 %, test_unknown 0.55 % (test_iid
holds most of the severe pages). Full reports: `mtax ingest eval` writes
`reports/ingestion-<engine>.{md,json}` into the dataset.

**Speed**: about 15–20 s per A4 page on one core of a Xeon E-2276M (detection at full
resolution is about half of it); sessions use one thread for determinism.

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md); no real document has been
  measured yet.
- Severely degraded scans (strong blur, shadow, noise together) lose a quarter of the
  characters; WER on medium degradation is 11.5 %, mostly from split or merged words.
- Decorative rules (`-----`) are not recognized; the evaluation leaves them out.
