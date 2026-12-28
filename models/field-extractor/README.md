# Model card: field-extractor

The word tagger behind `DocumentExtractor` (DESIGN.md §7.5). It was trained by
`dev/training/train_extractor.py --model lightgbm` on graphs exported by
`mtax extract export`, and it is loaded and scored in C# only. The shared decoder turns its
tag probabilities into the five field states. The previous version (`m1-81e35a17dbe8`,
corpus-v2) is in Git history.

- **Model version**: `m1-53d3e270cc7a` (M1: LightGBM per word, 356 trees, ONNX opset 15).
- **Data**: synthetic `corpus-v3` (generator 2.1.0): train 3,115 documents (275,971
  words), validation 300 (30,141 words). The documents were read by `mtax ingest batch` and
  classified (closed set) by `doc-classifier` `m1-599b82e916f1`. No real document was used.
- **Code**: commit `a6ca90b` plus the changes of 2026-12-27 and 2026-12-28 (the training
  record says `a6ca90b…-dirty`).
- **Inputs**: 194 node features, a word id and a shape id. New since corpus-v2 (D33): 15
  block features (text height relative to the page, line rank, column segments with an
  address, legal form, the user's own block, contact details or a signature line below, and
  whether the classified subtype is one the user issues or receives) and the keyword groups
  `issuer` and `signature`.
- **Outputs**: probabilities for 31 tags: O, 17 header fields, 13 table columns.
- **Decoder rule (D31)**: a breakdown row without a tagged rate takes the rate printed on
  its row if that rate fits the row's net and VAT.

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: tags, feature names, applicability by class, hashes, training record | `24264ea0b82d35056ab10c318ef4748dfcfdf4c0ab6e835a00289d0b240e3321` |
| `vocabulary.json` | word and shape vocabulary | `2a47be2ebe407bdf2a08bc3b6989e8d33bfe5452b4f0b0168dd0a202e1d15e0a` |
| `model.onnx` | LightGBM multiclass classifier (ONNX opset 15, Git LFS) | `53d3e270cc7ac0aed0d4b276937f8555b0c6b23df8092f2e720527fcb02e3a96` |

`ExtractorModel.Load` checks the tag list, the feature names, the vocabulary hash and the
ONNX hash. `mtax extract check` compares the C# outputs with the Python outputs on all
validation words (largest difference 1.3·10⁻⁶).

## Validation

Hyperparameters are unchanged from corpus-v1; early stopping on validation gives a
validation tag F1 of 99.62.

| Split | All values F1 | Header F1 | Table cells F1 | VAT breakdown rows exact (F1) |
|---|---:|---:|---:|---:|
| `validation` | 96.92 [95.02, 98.48] | 97.26 | 96.81 | 96.63 |
| `validation_unseen_template` | 95.09 [93.05, 96.79] | 98.14 | 93.80 | 92.09 |

`validation_unseen_template` holds out one invoice family, so it says little about new
layouts of other classes. The block features were chosen with a leave-families-out check
on the train split (`dev/training/lofo_extractor.py`, D33): the train families are split in
two halves, each half is tagged by a model trained on the other. On corpus-v3, issuer name
recall rose from 39.6 % to 57.7 % (documents with every issuer word right: 26.1 % → 49.5 %)
and recipient name recall from 62.2 % to 81.4 %; line item descriptions lost 2.7 points of
recall and issuer VAT IDs 2.5.

## Benchmark (test splits, run once, 2026-12-28)

`test_iid`, `test_unseen_template`, `test_unseen_supplier` and `test_unseen_joint`:
1,632 documents.

| Scope | Precision | Recall | F1 |
|---|---:|---:|---:|
| **all values (headline)** | 95.55 | 94.33 | **94.93** [93.89, 95.96] |
| header fields | 96.65 | 92.74 | 94.65 |
| table cells | 95.13 | 94.95 | 95.04 |
| VAT breakdown rows, exact | 86.11 | 88.57 | 87.32 |
| line items, exact rows | 76.06 | 78.58 | 77.30 |
| statement lines, exact rows | 92.48 | 92.10 | 92.29 |

All values F1 per split: test_iid 97.20, test_unseen_supplier 98.17,
test_unseen_template 91.90, test_unseen_joint 92.17. corpus-v2 (`m1-81e35a17dbe8`, 1,639
documents): 93.89.

`issuer_name`: recall 91.40 %, F1 93.67 (corpus-v2: 64.58 %, 75.18). Correct issuer names by
split: test_iid 94.2 %, test_unseen_supplier 96.3 %, test_unseen_template 88.9 %,
test_unseen_joint 86.3 % (corpus-v2: 33.6 % and 33.9 % on the last two). The corpora hold
out different families; of the two held out in both, `royalty_landscape` rose from 58.8 % to
93.8 % and `contract_form` stayed at 0 %. Templates (`adaptive`) no longer add to issuer
names (95.15 → 94.89 after the first document of an issuer; corpus-v2: 78.03 → 90.61).

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md).
- The issuer of a contract form in a layout the tagger has not seen is not found (0 of 17
  on unseen templates, as on corpus-v2); the cause is not analysed yet.
- In the leave-families-out check, three train families stay near 0 for issuer names when
  held out: a dark sidebar (`invoice_sidebar`), an English layout with the issuer above a
  "Billed to" block (`invoice_english`), and a receipt signed at the bottom
  (`receipt_quittung`). The cues are there (D33) but no other train family shows them, so
  the tagger does not learn them; more layout variety in the generator is the remedy.
- 41 extra VAT cells in breakdowns: the single VAT total row below a breakdown is sometimes
  read as one more breakdown row.
