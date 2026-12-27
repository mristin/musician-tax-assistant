# Model card: doc-classifier

Document classifier used by `DocumentClassifier` (DESIGN.md §7.4). Trained by
`dev/training/train_classifier.py --fusion` on features exported by
`mtax features export`; loaded and scored in C# only.

- **Model version**: `m2-b4f31b9d9ead` (M2: linear SVMs, LightGBM fusion for `class`).
- **Data**: synthetic `corpus-v1` (DATASET.md); train 2,414, validation 302,
  calibration 304 documents, read by `mtax ingest batch` with pipeline
  `1.0.0+ppocr-v5-latin/det4000-t0.3-b0.6-u1.5-d0.5-h1`. No real document was used.
- **Code**: commit `324f44f` plus the uncommitted Phase 3 changes (the training record
  says `324f44f…-dirty`); date 2026-12-27.
- **Heads**: `class` (7 labels), `subtype` (15), `purpose` (16, including `mixed`); direction from
  the subtype (D19), printed VAT treatment by rules, out of scope by nearest neighbours.

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: labels, C, biases, fusion selection, OOD threshold, hashes | `7b35b85db56b015009e493f0544eafd4ea19d7c5118ca80f5339b31f07207a11` |
| `vocabulary.json` | TF-IDF vocabulary (7,923 word, 13,811 character terms) and IDF | `cb79701c8c869eb5b8df0d2fc0ffd89e1c9c35d3c45724a12717bd51e8f2591e` |
| `svm_class.npy` | linear SVM weights, class head | `ffea0bcf9316c52ecc9cb6467a3dbc67f48540e18ee618597da845ee5dfec8f4` |
| `svm_subtype.npy` | linear SVM weights, subtype head | `8dd41d51b157161048b94b483766536237236bd10e2e495326142f7801b481cb` |
| `svm_purpose.npy` | linear SVM weights, purpose head | `858444d18beac9bd810a5eb271a94ae16c0d8b16ae6147d245b59f9a358eba3e` |
| `fusion_class.onnx` | LightGBM fusion of SVM scores and 36 dense features (ONNX opset 15) | `f7e2552d3016db9b1fbaba251083fbf3e570a659559276c861e10d584f30cda3` |
| `ood_data.npy`, `ood_indices.npy`, `ood_indptr.npy` | TF-IDF vectors of the train documents (CSR) for out-of-scope similarity | `6d0449a8…`, `dec60296…`, `9b7818c5…` |

`ClassifierModel.Load` checks the vocabulary hash and every file hash listed in
`model.json`; a Git LFS pointer instead of a file fails with a hint.

## Selection (validation only)

| Head | C grid winner | SVM macro-F1 | Fusion macro-F1 | Shipped |
|---|---|---:|---:|---|
| class | 0.3 | 99.45 | 100.00 | fusion |
| subtype | 10 | 99.23 | 98.79 | SVM |
| purpose | 0.1 | 99.79 | 99.23 | SVM |

Out-of-scope threshold: mean cosine similarity to the 5 nearest train documents of 0.3455,
the 5th percentile on the in-scope `calibration` documents.

Measured in C# on `validation` (302 documents, no unknowns), M1 (`--linear`) vs M2:
class accuracy 99.67 vs 100.00 %, subtype 99.34 vs 99.34 % (macro-F1 99.23 vs 98.54: the
one insurance document M2 moves to the right class gets the wrong subtype), direction
99.67 %, purpose 99.62 %, printed VAT treatment 100 %. The ship rule is per head, so
M2 ships.

Equivalence: C# reproduces the Python scores of all 46 columns on validation with a
largest difference of 1.6·10⁻⁶ (`mtax classify check`).

## Benchmark (test splits, run once, 2026-12-27)

1,077 documents (921 in scope, 156 unknown); 95 % bootstrap intervals over worlds.

| Head | Documents | Accuracy | Macro-F1 |
|---|---:|---:|---:|
| class (closed set) | 921 | 99.24 [98.30, 99.89] | 99.47 [98.65, 99.95] |
| subtype | 921 | 97.29 [95.83, 98.43] | 97.56 [95.80, 98.71] |
| direction | 921 | 99.78 [99.45, 100.00] | 99.76 [99.37, 100.00] |
| purpose | 768 | 94.66 [91.30, 97.51] | 91.49 [85.06, 95.84] |
| printed VAT treatment | 767 | 99.35 [98.86, 99.76] | 98.77 [97.29, 99.74] |
| class with unknown (open set) | 1,077 | 90.06 [85.61, 93.80] | 90.10 [86.93, 92.72] |

Per split (accuracy, class / subtype / purpose): test_iid 100 / 99.5 / 99.4 %;
test_unseen_template 97.4 / 97.4 / 99.2 %; test_unseen_supplier 100 / 94.1 / 85.7 %;
test_unseen_joint 97.7 / 95.3 / 88.9 %.

Out of scope: AUROC 91.87 %; at the calibrated threshold 93.03 % of in-scope documents
are accepted and 74.36 % of unknowns rejected; recall of unknowns when 95 % of in-scope
documents are kept 73.72 %. The maximum class score has AUROC 96.93 % (diagnostic, not
used).

Speed: classifying an ingested document takes milliseconds; the evaluation of 1,077
documents took 14 s with 12 threads (ingestion, cached, excluded).

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md); no real document has been
  measured.
- **Setlists** are accepted as royalty statements (40 of 41): both are lists of song
  titles, and the character n-gram similarity does not tell them apart. Flyers,
  newsletters, letters and recipes are all rejected.
- **Unseen template and supplier together** (`test_unseen_joint`): 30 thermal receipts
  fall below the similarity threshold and are rejected as out of scope.
- **Unseen suppliers**: purpose and subtype partly follow the supplier's name rather
  than the content (hotel folios read as till receipts, 13; accommodation as sheet
  music, 8).
- Severe scans: class accuracy 94.4 % (2 of 36 wrong; OCR CER on them is 26 %).
- Printed VAT treatment: 5 statements missed (4 small business, 1 reverse charge), all
  read as `none`.
