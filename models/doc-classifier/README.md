# Model card: doc-classifier

Document classifier used by `DocumentClassifier` (DESIGN.md §7.4). Trained by
`dev/training/train_classifier.py --fusion` on features exported by
`mtax features export`. It is loaded and scored in C# only. The previous version
(`m2-79011daba0ee`, corpus-v2) is in Git history.

- **Model version**: `m1-599b82e916f1` (M1: linear SVMs; the LightGBM fusion was trained and
  lost to the SVM on every head, so it is not shipped).
- **Data**: synthetic `corpus-v3` (generator 2.1.0, `configs/synthesis/corpus-v3.json`):
  train 3,115, validation 300, calibration 611 documents. The documents were read by
  `mtax ingest batch` with pipeline `1.0.0+ppocr-v5-latin/det4000-t0.3-b0.6-u1.5-d0.5-h1`.
  No real document was used.
- **Code**: commit `a6ca90b` plus the changes of 2026-12-27 and 2026-12-28 (the training
  record says `a6ca90b…-dirty`).
- **Heads**:
  - `class` (7 labels), `subtype` (16, with `credit_note_incoming` since D32), `purpose`
    (17, including `office` and `mixed`);
  - direction from the subtype (D19);
  - printed VAT treatment by rules (with `exempt_rent`, § 4 Nr. 12, since D32);
  - out of scope by nearest neighbours.

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: labels, C, biases, fusion selection, OOD threshold, hashes | `d7066582fb44228486df7eb05d199686fd6b630c8b064eceda0f86134590a01a` |
| `vocabulary.json` | TF-IDF vocabulary and IDF (text dimension 24,276) | `65416369390ca15be82ccbd8f266aaa374b09a3df2557e231c4fb435db52df83` |
| `svm_class.npy` | linear SVM weights, class head | `a9939293a6ad8a31c11893c7c6287803a060a6ddda5b880f865513aa55611dd0` |
| `svm_subtype.npy` | linear SVM weights, subtype head | `1a2f62f859a08f5af4084a8015964fca8185fadef94f8f49af72f5b62fbfe0db` |
| `svm_purpose.npy` | linear SVM weights, purpose head | `0c833738d044a7c40bbf7c4b89ffb17768f68d73fd1d1325c7a1abc754213901` |
| `ood_data.npy`, `ood_indices.npy`, `ood_indptr.npy` | TF-IDF vectors of the train documents (CSR) for out-of-scope similarity | `b21b7e22…`, `76a12020…`, `10a85cd1…` |

`ClassifierModel.Load` checks the vocabulary hash and every file hash listed in
`model.json`. A Git LFS pointer in place of a file fails with a hint.

## Selection (validation only)

| Head | C grid winner | SVM macro-F1 | Fusion macro-F1 | Shipped |
|---|---|---:|---:|---|
| class | 0.3 | 99.70 | 98.57 | SVM |
| subtype | 0.1 | 99.30 | 98.39 | SVM |
| purpose | 0.3 | 100.00 | 98.80 | SVM |

Out-of-scope threshold: the mean cosine similarity to the 5 nearest train documents must be
at least 0.3629, the 5th percentile on the in-scope `calibration` documents.

Measured in C# (accuracy):

| Split | class | subtype | purpose |
|---|---:|---:|---:|
| `validation` | 99.33 % | 98.67 % | 100 % |
| `validation_unseen_template` | 99.70 % | 99.39 % | 100 % |

Equivalence: C# reproduces the Python scores of all 41 columns on validation, with a largest
difference of 1.5·10⁻⁶ (`mtax classify check`).

## Benchmark (test splits, run once, 2026-12-28)

1,788 documents (1,632 in scope, 156 unknown); 95 % bootstrap intervals over worlds.

| Head | Documents | Accuracy | Macro-F1 |
|---|---:|---:|---:|
| class (closed set) | 1,632 | 93.93 [91.84, 96.03] | 97.06 [95.98, 98.10] |
| subtype | 1,632 | 92.59 [90.44, 94.75] | 93.83 [91.53, 96.01] |
| direction | 1,632 | 99.14 | 99.13 |
| purpose | 1,348 | 95.33 | 93.13 |
| printed VAT treatment | 1,343 | 98.88 | 98.01 |
| class with unknown (open set) | 1,788 | 82.94 [78.70, 87.07] | 85.53 [82.37, 88.47] |

Class accuracy per split: test_iid 99.68 %, test_unseen_supplier 100 %,
test_unseen_template 87.99 %, test_unseen_joint 87.22 %. The new subtype
`credit_note_incoming` (17 documents) and the VAT statement `exempt_rent` (38) have F1 100 and
98.67.

Out of scope: AUROC 94.92 %. At the calibrated threshold, 86.88 % of in-scope documents are
accepted and 83.97 % of unknowns rejected.

corpus-v2 (`m2-79011daba0ee`): class 99.51 %, open set 91.14 %. The two corpora hold out
different layout families (Families.ChooseHeldOut), so the drop is not a like-for-like
comparison: almost all closed-set errors on corpus-v3 are hotel folios (`receipt_folio`, held
out in corpus-v3, trained on in corpus-v2) read as invoices, 96 of 211.

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md). No real document has been measured.
- A hotel folio in a layout the model has not seen is read as an invoice about half the
  time. The direction (expense) stays right; the subtype and the receipt rules do not.
- Open-set accuracy on unseen templates is 75.5 %, on `test_unseen_joint` 62.2 %: new
  layouts (a compact bank statement, folios) fall below the similarity threshold and are
  rejected as out of scope. Such documents go to review.
- Purpose on unseen suppliers (80.45 %) still partly follows the supplier's name.
