# Model card: doc-classifier

Document classifier used by `DocumentClassifier` (DESIGN.md §7.4). Trained by
`dev/training/train_classifier.py --fusion` on features exported by
`mtax features export`. It is loaded and scored in C# only. The previous versions
(`m2-59af19d0b2fe`, the same weights with one out-of-scope threshold; `m1-dae099b3e49d`,
corpus-v4; `m1-599b82e916f1`, corpus-v3) are in Git history.

- **Model version**: `m2-684ba254e987` (linear SVMs; LightGBM fusion for `subtype` and
  `purpose`, which beat their SVMs on validation by a hair: macro-F1 99.524 vs 99.522 and
  99.865 vs 99.787; the class head stays an SVM).
- **Data**: synthetic `corpus-v5` (generator 2.3.0, `configs/synthesis/corpus-v5.json`):
  train 4,122 (including variety worlds, D36), validation 319, calibration 937 (625 in
  scope and 312 out-of-scope documents of the tuning kinds, D41, which training ignores).
  The documents were read by `mtax ingest batch` with pipeline
  `1.0.0+ppocr-v5-latin/det4000-t0.3-b0.6-u1.5-d0.5-h1`. No real document was used.
- **Code**: commit `d086115` plus the S24 changes of 2026-12-29 (weights); the class
  thresholds (D47) from commit `06f5bad` plus the S35 changes (the training record says
  `06f5bad…-dirty`). Retrained with `train_classifier.py --fusion` in S35: SVM weights,
  reference vectors and vocabulary byte-identical; the ONNX heads differed only in the
  random graph name the converter writes, so the files of `m2-59af19d0b2fe` were kept.
- **Heads**:
  - `class` (7 labels), `subtype` (16), `purpose` (17);
  - direction from the subtype (D19);
  - printed VAT treatment by rules (D32);
  - out of scope: nearest neighbours with the threshold from left-out layout families
    (D36), lowered for bank statements and receipts (D47), and at least one amount on the
    page (D41).

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: labels, C, biases, fusion selection, out-of-scope rule, hashes | `41f13c9f6c370081d9416165c4c90d77d3bb8a840c8597d63c76891b7006a450` |
| `vocabulary.json` | TF-IDF vocabulary and IDF (text dimension 28,557) | `1cb29d7a24067bfae7c59df4dc98ddb1df85da13e518880cc04051020ba68c5c` |
| `svm_class.npy`, `svm_subtype.npy`, `svm_purpose.npy` | linear SVM weights | `5f5d11be…`, `d1c8648f…`, `1c4c9ff5…` |
| `fusion_subtype.onnx`, `fusion_purpose.onnx` | LightGBM over SVM scores and dense features (ONNX) | `6c47dcd1…`, `fd18ff06…` |
| `ood_data.npy`, `ood_indices.npy`, `ood_indptr.npy` | TF-IDF vectors of the train documents (CSR) for out-of-scope similarity | `5d5402d9…`, `4ae67835…`, `4e327bea…` |

`ClassifierModel.Load` checks the vocabulary hash and every file hash listed in
`model.json`. A Git LFS pointer in place of a file fails with a hint.

## Selection (validation only)

| Head | C grid winner | SVM macro-F1 | Fusion macro-F1 | Shipped |
|---|---:|---:|---:|---|
| class | 0.3 | 100.00 | 99.86 | SVM |
| subtype | 1.0 | 99.52 | 99.52 | fusion (strict win) |
| purpose | 0.3 | 99.79 | 99.87 | fusion |

Out of scope: a document is rejected if the mean cosine similarity to its 5 nearest train
documents is below 0.2967 (the 5th percentile of the in-scope train documents, each scored
only against the other layout families, D36; the old calibration rule would give 0.3549),
or below the threshold of its predicted class where that is lower (the 5th percentile of
the class's own documents, D47: bank statements 0.2807, receipts 0.2727, royalty statements
0.2966), or if it prints fewer than 1 amount (`min_amounts`; 0.44 % of the in-scope train documents
print none, D41). E-invoices are never out of scope.

Measured in C# (accuracy):

| Split | class | open set | subtype | purpose | in scope accepted |
|---|---:|---:|---:|---:|---:|
| `validation` | 100 % | 97.49 % | 99.37 % | 99.64 % | 97.45 % (similarity alone 98.09 %) |
| `validation_unseen_template` | 100 % | 97.81 % | 99.06 % | 98.91 % | 97.76 % |
| `calibration` | 100 % | 99.15 % | 100 % | 99.42 % | 98.86 % (`m2-59af19d0b2fe`: 98.37 %); tuning unknowns rejected 99.68 % |

On `validation` the amount rule rejects two severely degraded scans whose OCR kept no
amount (a contract and an administrative letter).

Leave-families-out check on train (`dev/training/lofo_classifier.py`, D36, C = 0.3): class
accuracy 98.76 % (macro over families 98.98 %); 4.61 % of a held-out family rejected by the
similarity, 4.69 % with the amount rule, 3.11 % with the class thresholds (D47;
`statement_boxed` 8.60 → 5.73 %, `receipt_quittung` 15.04 → 5.01 %); whole classes held out are rejected 92.97 % of the
time; the out-of-scope documents of `calibration` 90.38 % by the similarity and 99.68 % with
the amount rule (programme 100 %, rehearsal plan 48.2 → 100 %, technical rider 100 %, menu
98.6 %, instrument list 100 %), the same with the class thresholds. Compact statements of
the S34 proxy corpus (a layout this model never saw): 8.79 → 5.49 % rejected.

Equivalence: C# reproduces the Python scores of all 74 columns on validation, with a largest
difference of 1.4·10⁻⁶ (`mtax classify check`).

## Benchmark (test splits, run once, 2026-12-29)

1,768 documents (1,612 in scope, 156 unknown); 95 % bootstrap intervals over worlds.

| Head | Documents | Accuracy | Macro-F1 |
|---|---:|---:|---:|
| class (closed set) | 1,612 | 99.32 [98.67, 99.76] | 99.56 [99.16, 99.86] |
| subtype | 1,612 | 97.89 [96.77, 98.81] | 97.16 [95.24, 98.55] |
| direction | 1,612 | 99.94 | 99.94 |
| purpose | 1,371 | 96.57 [94.49, 98.35] | 95.16 |
| printed VAT treatment | 1,369 | 98.98 | 99.26 |
| class with unknown (open set) | 1,768 | 97.29 [95.82, 98.48] | 97.40 [95.43, 98.63] |

Class accuracy per split: test_iid 100 %, test_unseen_supplier 100 %, test_unseen_template
98.50 %, test_unseen_joint 98.62 %. Hotel folios in the held-out layout (`receipt_folio`):
95.7 % right. Compact statements (`statement_compact`, 104): 18.3 % rejected as out of scope
(corpus-v4: 6.4 %), all by the similarity; re-evaluated with the class thresholds of
`m2-684ba254e987` (test already used): 7.7 %. Purpose on unseen suppliers: 91.62 %.
`credit_note_incoming` (41 documents) and `exempt_rent` (19) have F1 100.

Out of scope: 97.56 % of in-scope documents accepted (similarity alone: the same), 100 % of
unknowns rejected (similarity alone: 82.05 %; every set list passes the similarity and
prints no amount). AUROC of the similarity 95.92 %. Re-evaluated with `m2-684ba254e987`
(S35, D47; test already used): in-scope accepted 98.37 %, unknowns rejected 100 %
(similarity alone 82.05 %), open set 98.02 %; the closed-set heads are unchanged.

corpus-v4 (`m1-dae099b3e49d`, same held-out families, other worlds), first run: class
99.10 %, open set 95.45 %, in scope accepted 97.26 %, unknowns rejected 81.41 %. Re-evaluated
with the amount rule (`m1-4d89ebc9c969`, the same weights; test already used): open set
96.99 %, in scope accepted 97.20 %, unknowns rejected 100 %.

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md). No real document has been measured.
- No synthetic `test_unknown` kind prints an amount, so the amount rule rejects all of them
  by construction. The tuning kinds of `calibration` are the better estimate: an
  out-of-scope document that prints amounts and resembles a business document (a price
  list, an inventory with values) still passes (one menu of 72 on corpus-v5 calibration).
- An in-scope scan whose OCR finds no amount is marked out of scope (0.4 % of train,
  mostly severe scans that the similarity rejects anyway). It is still shown for review.
- Bank statements are the least alike class across layouts (half of their words are party
  names), so an unseen statement layout with little text beside the names is still the
  most often rejected in-scope document (compact statements 7.7 % on the used corpus-v5
  test, D47). An out-of-scope document read as a statement or receipt meets the lower
  threshold of that class.
- The layout variety is hand-written; real layouts are far more varied.
