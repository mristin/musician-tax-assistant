# Model card: field-extractor

The word tagger behind `DocumentExtractor` (DESIGN.md §7.5). It was trained by
`dev/training/train_extractor.py --model lightgbm` on graphs exported by
`mtax extract export`, and it is loaded and scored in C# only. The shared decoder turns
its tag probabilities into the five field states.

- **Model version**: `m1-18d791c7803d` (M1: LightGBM per word, 259 trees, ONNX opset 15).
- **Data**: synthetic `corpus-v1` (DATASET.md); train 2,414 documents (200,044 words),
  validation 302 (25,215 words). Documents were read by `mtax ingest batch` with the
  Phase 2 pipeline and classified (closed set) by `doc-classifier` `m2-b4f31b9d9ead`. No
  real document was used.
- **Code**: commit `324f44f` plus the uncommitted Phase 3–4 changes (the training record
  says `324f44f…-dirty`). Date: 2026-12-27.
- **Inputs**: 171 node features (geometry, word type, visual row, keyword groups of the
  word and its labels, four neighbours, class), a word id and a shape id (vocabulary of
  1,386 words and 214 shapes, minimum document frequency 3).
- **Outputs**: probabilities for 31 tags (O, 17 header fields, 13 table columns).

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: tags, feature names, applicability by class, hashes, training record | `f3a5e3f0744af4b3c1a8341934dc83087d690b99641cb55b7054bc8619dbc08e` |
| `vocabulary.json` | word and shape vocabulary | `d0104056f59af0cb69faa5c6f4763869be1a0e99ae90f774d169004bb2856079` |
| `model.onnx` | LightGBM multiclass classifier (ONNX opset 15, Git LFS) | `18d791c7803d3eca5fae52b10e5b0c5309ba4a4503a2b1b668e50bbb7043b596` |

`ExtractorModel.Load` checks the tag list, the feature names, the vocabulary hash and the
ONNX hash. A Git LFS pointer in place of the file fails with a hint. `mtax extract check`
compares the C# outputs with the Python outputs on all validation words (largest
difference 1.1e-6).

## Selection (validation only)

The rule was fixed in advance: the model with the higher micro-F1 over field values on
`validation` ships, and a tie keeps the simpler model.

| Model | Headline F1 [95 % CI] | Header F1 | Table cells F1 |
|---|---:|---:|---:|
| M0 rules (`m0-rules-1`) | 24.10 [19.80, 29.28] | 59.27 | 1.47 |
| **M1 LightGBM tagger** (`m1-18d791c7803d`) | **96.664** [94.89, 98.13] | 97.61 | 96.28 |
| M2 graph network (`m2-5315258bd574`, 3 attention layers, best epoch 21 of 29) | 96.661 [94.85, 98.15] | 98.10 | 96.07 |

M1 and M2 are equal within noise: 8,375 against 8,382 true positives and 237 against 245
false positives. M1 scores slightly higher and is the simpler model, so M1 ships. The
graph network stays reproducible with `--model graph`; its ONNX export uses a dense
incidence matrix, because ONNX `ScatterND` does not accumulate repeated indices.

## Benchmark (test splits, run once, 2026-12-27)

`test_iid`, `test_unseen_template`, `test_unseen_supplier` and `test_unseen_joint`:
921 documents. `test_unknown` is not scored.

| Scope | Precision | Recall | F1 |
|---|---:|---:|---:|
| **all values (headline)** | 96.13 | 92.38 | **94.22** [92.57, 95.92] |
| header fields | 96.89 | 90.24 | 93.45 |
| table cells | 95.85 | 93.21 | 94.51 |
| test_iid | 97.80 | 95.66 | 96.71 |
| test_unseen_supplier | 97.25 | 96.50 | 96.88 |
| test_unseen_template | 93.11 | 85.74 | 89.27 |
| test_unseen_joint | 92.69 | 84.51 | 88.41 |
| scans, severe | 66.83 | 48.63 | 56.29 |
| receipts | 89.57 | 79.66 | 84.33 |
| e-invoices (XML) | 73.07 | 95.41 | 82.76 |

Exact rows: line items 85.33, statement lines 90.57, VAT breakdown 54.09. 96.04 % of
correct header values point to the annotated box (IoU ≥ 0.5).

## Limits

- **Unseen layouts.** Unseen layout families cost about 7.5 F1 points; unseen suppliers in
  seen families cost nothing. Templates (Phase 6) target this gap.
- **Severe scans.** Recall falls to 49 %; most misses are words that OCR lost.
- **VAT breakdown.** The rate, net and gross columns have no train labels (the generator
  never annotates them), so they cannot be learned. Only the VAT column is read.
- **E-invoices.** The XML values are the result. The annotation holds only what is
  printed, so XML values the PDF does not show count as false positives (115).
  XML conformance is unverified (DATASET.md).
- **Currency** is never read from the page (always `absent`); a currency column that is
  printed counts as missed.
- **Synthetic only.** The scores are an upper bound for real documents.
