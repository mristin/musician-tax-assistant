# Model card: doc-classifier

Document classifier used by `DocumentClassifier` (DESIGN.md §7.4). Trained by
`dev/training/train_classifier.py --fusion` on features exported by
`mtax features export`. It is loaded and scored in C# only. The previous version
(`m1-599b82e916f1`, corpus-v3) is in Git history.

- **Model version**: `m1-dae099b3e49d` (M1: linear SVMs; the LightGBM fusion was trained and
  did not beat the SVM on any head, so it is not shipped).
- **Data**: synthetic `corpus-v4` (generator 2.2.0, `configs/synthesis/corpus-v4.json`):
  train 4,128 (including 1,000 documents of variety worlds, D36), validation 300,
  calibration 600 documents. The documents were read by `mtax ingest batch` with pipeline
  `1.0.0+ppocr-v5-latin/det4000-t0.3-b0.6-u1.5-d0.5-h1`. No real document was used.
- **Code**: commit `bedf535` plus the changes of 2026-12-28 (the training record says
  `bedf535…-dirty`).
- **Heads**:
  - `class` (7 labels), `subtype` (16, with `credit_note_incoming` since D32), `purpose`
    (17, including `office` and `mixed`);
  - direction from the subtype (D19);
  - printed VAT treatment by rules (with `exempt_rent`, § 4 Nr. 12, since D32);
  - out of scope by nearest neighbours, threshold from left-out layout families (D36).

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: labels, C, biases, fusion selection, OOD threshold, hashes | `96c31e481192092cd967586fa3c187914d7e18b6740951900da7df636f3f02c1` |
| `vocabulary.json` | TF-IDF vocabulary and IDF (text dimension 28,014) | `159cf9a233abda6803050467b1340b51a15415b05ac8146f2395f442f29cf33d` |
| `svm_class.npy` | linear SVM weights, class head | `2e018fade945f44fd58d24e380b197c79c0b9d57faf8b334783eeb7193cbdbe6` |
| `svm_subtype.npy` | linear SVM weights, subtype head | `964861f84e958703d5eea3d2270273c20b347d143c49908435ca4dcb502f0c9a` |
| `svm_purpose.npy` | linear SVM weights, purpose head | `c4980855010d69ba2823e8d68d4625d3cfdcb948834df2a1464411cd41ffd1cb` |
| `ood_data.npy`, `ood_indices.npy`, `ood_indptr.npy` | TF-IDF vectors of the train documents (CSR) for out-of-scope similarity | `d526843c…`, `21899aa1…`, `62ff0616…` |

`ClassifierModel.Load` checks the vocabulary hash and every file hash listed in
`model.json`. A Git LFS pointer in place of a file fails with a hint.

## Selection (validation only)

| Head | C grid winner | SVM macro-F1 | Fusion macro-F1 | Shipped |
|---|---|---:|---:|---|
| class | 0.03 | 100.00 | 100.00 | SVM (fusion only on a strict win) |
| subtype | 0.3 | 100.00 | 98.81 | SVM |
| purpose | 0.3 | 100.00 | 100.00 | SVM |

Out-of-scope threshold (D36): the mean cosine similarity to the 5 nearest train documents
must be at least 0.2917. That is the 5th percentile of the in-scope train documents, each
scored only against train documents of other layout families (4,101 documents; XRechnung
documents are left out, their text is not a layout). The old rule, the 5th percentile on
`calibration`, would give 0.3590 and rejected a third to a half of a layout family the
model had not seen in the leave-families-out check.

Measured in C# (accuracy):

| Split | class | open set | subtype | purpose |
|---|---:|---:|---:|---:|
| `validation` | 100 % | 99.00 % | 100 % | 100 % |
| `validation_unseen_template` | 100 % | 100 % | 100 % | 100 % |

Leave-families-out check on train (`dev/training/lofo_classifier.py`, D36; each corpus-v3
train family held out in turn, C = 0.3): class accuracy 99.06 % (corpus-v3: 79.33 %),
lowest `royalty_summary` and `receipt_quittung` at 96.7–96.9 %; 4.71 % of a held-out
family rejected as out of scope; whole classes held out as stand-ins for unknown documents
are rejected 93.79 % of the time.

Equivalence: C# reproduces the Python scores of all 41 columns on validation, with a largest
difference of 2.2·10⁻⁶ (`mtax classify check`).

## Benchmark (test splits, run once, 2026-12-28)

1,825 documents (1,669 in scope, 156 unknown); 95 % bootstrap intervals over worlds.

| Head | Documents | Accuracy | Macro-F1 |
|---|---:|---:|---:|
| class (closed set) | 1,669 | 99.10 [98.60, 99.55] | 99.41 [99.01, 99.71] |
| subtype | 1,669 | 98.50 [97.47, 99.25] | 98.88 [98.10, 99.47] |
| direction | 1,669 | 99.40 | 99.35 |
| purpose | 1,404 | 96.65 | 93.07 |
| printed VAT treatment | 1,394 | 99.07 | 99.37 |
| class with unknown (open set) | 1,825 | 95.45 [93.97, 96.61] | 94.01 [92.32, 95.19] |

Class accuracy per split: test_iid 99.67 %, test_unseen_supplier 99.17 %,
test_unseen_template 99.54 %, test_unseen_joint 97.65 %. Hotel folios in the held-out layout
(`receipt_folio`): 95.9 % right (corpus-v3: 54.5 %). Compact statements
(`statement_compact`): 6.4 % rejected as out of scope (corpus-v3: 66.4 %).
`credit_note_incoming` (22 documents) and `exempt_rent` (28) have F1 100.

Out of scope: AUROC 95.28 %. At the threshold, 97.26 % of in-scope documents are accepted
and 81.41 % of unknowns rejected.

corpus-v3 (`m1-599b82e916f1`, same held-out families, other worlds): class 93.93 %, open
set 82.94 %, in-scope accepted 86.88 %, unknowns rejected 83.97 %.

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md). No real document has been measured.
- The new threshold accepts more unknown documents (81.4 % rejected on test, 84.0 % with
  corpus-v3's threshold): flyers and letters that look like business documents pass to
  classification. Review shows them like every other document.
- Hotel folios in an unseen layout are still read as invoices 4 % of the time; the
  direction (expense) stays right.
- Purpose on unseen suppliers (87.82 %) still partly follows the supplier's name.
- The layout variety is hand-written; real layouts are far more varied.
