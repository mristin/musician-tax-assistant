# Model card: field-extractor

The word tagger behind `DocumentExtractor` (DESIGN.md §7.5). It was trained by
`dev/training/train_extractor.py --model lightgbm` on graphs exported by
`mtax extract export`, and it is loaded and scored in C# only. The shared decoder turns its
tag probabilities into the five field states. The previous versions (`m1-14940a009e21`,
corpus-v4; `m1-53d3e270cc7a`, corpus-v3) are in Git history.

- **Model version**: `m1-dc172e8a9020` (M1: LightGBM per word, 228 trees, ONNX opset 15).
- **Data**: synthetic `corpus-v5` (generator 2.3.0): train 4,122 documents (including
  variety worlds with new receipt and statement layouts, D36), validation 319. The
  documents were read by `mtax ingest batch` and classified (closed set) by
  `doc-classifier` `m2-59af19d0b2fe`. No real document was used.
- **Code**: commit `d086115` plus the S24 changes of 2026-12-29 (the training record says
  `d086115…-dirty`). Hyperparameters and features are those of corpus-v4.
- **Inputs**: 194 node features, a word id and a shape id. New since corpus-v2 (D33): 15
  block features (text height relative to the page, line rank, column segments with an
  address, legal form, the user's own block, contact details or a signature line below, and
  whether the classified subtype is one the user issues or receives) and the keyword groups
  `issuer` and `signature`.
- **Outputs**: probabilities for 31 tags: O, 17 header fields, 13 table columns.
- **Decoder rule (D31)**: a breakdown row without a tagged rate takes the rate printed on
  its row if that rate fits the row's net and VAT.
- **Statement rules (D39)**, decoder only: a booking date printed twice in one entity
  reads as one date, a tagged running balance gives the line amounts as differences, and a
  full stop OCR read after an amount is dropped. Wrapped dates are read (D38).
- **Party label rows (D40)**, decoder only: when the tagger finds no issuer name (in
  contracts also no recipient name), the name next to a party label ("Veranstalter",
  "Auftraggeber: …") is read and listed for review (score 0.5).

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: tags, feature names, applicability by class, hashes, training record | `2fb1269b4207cff377c7a3819c3fb41ed18209bf85395593bcfeefd7808f5675` |
| `vocabulary.json` | word and shape vocabulary | `c6e328f424e4798ddbf6924a576da42031b067e0b90ad9f96488421507002aa5` |
| `model.onnx` | LightGBM multiclass classifier (ONNX opset 15, Git LFS) | `dc172e8a9020e955a7545047f4cc013dc7fc7995c6aec28b74916b59af21b9ad` |

`ExtractorModel.Load` checks the tag list, the feature names, the vocabulary hash and the
ONNX hash. `mtax extract check` compares the C# outputs with the Python outputs on all
validation words (largest difference 9.5·10⁻⁷).

## Validation

Hyperparameters are unchanged from corpus-v1; early stopping on validation gives a
validation tag F1 of 99.56.

| Split | All values F1 | Header F1 | Table cells F1 | VAT breakdown rows exact (F1) | Issuer name recall |
|---|---:|---:|---:|---:|---:|
| `validation` | 97.79 [96.95, 98.71] | 97.21 | 98.03 | 88.51 | 93.99 % |
| `validation_unseen_template` | 97.03 [96.22, 97.78] | 97.70 | 96.78 | 78.11 | 96.17 % |
| `calibration` | 97.19 [96.55, 97.76] | 97.88 | 96.96 | | |

`validation_unseen_template` holds out one invoice family, so it says little about new
layouts of other classes. The block features were chosen with a leave-families-out check
on the train split (`dev/training/lofo_extractor.py`, D33): the train families are split in
two halves, each half is tagged by a model trained on the other. On corpus-v3, issuer name
recall rose from 39.6 % to 57.7 % (documents with every issuer word right: 26.1 % → 49.5 %)
and recipient name recall from 62.2 % to 81.4 %; line item descriptions lost 2.7 points of
recall and issuer VAT IDs 2.5.

## Benchmark (test splits, run once, 2026-12-29)

`test_iid`, `test_unseen_template`, `test_unseen_supplier` and `test_unseen_joint` of
corpus-v5: 1,612 documents.

| Scope | Precision | Recall | F1 |
|---|---:|---:|---:|
| **all values (headline)** | 97.85 | 96.95 | **97.40** [96.82, 97.90] |
| header fields | 98.33 | 96.03 | 97.17 |
| table cells | 97.67 | 97.30 | 97.48 |
| VAT breakdown rows, exact | 94.21 | 93.14 | 93.67 |
| line items, exact rows | 87.39 | 89.12 | 88.25 |
| statement lines, exact rows | 96.99 | 97.06 | 97.02 |

All values F1 per split: test_iid 98.18, test_unseen_supplier 96.60,
test_unseen_template 97.22, test_unseen_joint 96.59.

Held-out hotel folios (`receipt_folio`): gross total right in 93.1 % of documents, document
date 93.7 %, number 96.1 %.

`issuer_name`: recall 95.52 %, F1 96.94. Correct issuer names by split: test_iid 93.2 %,
test_unseen_supplier 97.2 %, test_unseen_template 96.0 %, test_unseen_joint 98.1 %.
`contract_form` 25 of 25 (party label rule, D40).

corpus-v4 (`m1-14940a009e21`, same held-out families, other worlds): all values F1 96.33
[95.47, 97.10] as first run, 96.44 re-evaluated after the decoder rules of S21–S23 (test
already used); issuer name recall 90.63 → 92.73 %, `contract_form` 0 → 35 of 36.
corpus-v3 (`m1-53d3e270cc7a`): 94.93.

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md).
- The tagger does not find the issuer of a contract form in a layout it has not seen (0 of
  36 on corpus-v4, as on corpus-v2 and v3): no train layout labels its parties, both train
  contract families name them in a "zwischen … und …" paragraph (S23, D40). The decoder's
  party label rule reads them (35 of 36 on corpus-v4, 25 of 25 on corpus-v5). Trained
  without both contract families, the tagger takes the contract title for the issuer of a
  prose contract (0 of 79) and finds the heading issuer of the numbered contract (67 of
  75; corpus-v4).
- In the leave-families-out check, three train families stay near 0 for issuer names when
  held out: a dark sidebar (`invoice_sidebar`), an English layout with the issuer above a
  "Billed to" block (`invoice_english`), and a receipt signed at the bottom
  (`receipt_quittung`). The cues are there (D33) but no other train family shows them, so
  the tagger does not learn them. The variety worlds of generator 2.2 (D36) add receipt and
  statement layouts only, so this is not re-measured.
- 41 extra VAT cells in breakdowns: the single VAT total row below a breakdown is sometimes
  read as one more breakdown row.
