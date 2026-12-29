# Model card: field-extractor

The word tagger behind `DocumentExtractor` (DESIGN.md §7.5). It was trained by
`dev/training/train_extractor.py --model lightgbm` on graphs exported by
`mtax extract export`, and it is loaded and scored in C# only. The shared decoder turns its
tag probabilities into the five field states. The previous version (`m1-53d3e270cc7a`,
corpus-v3) is in Git history.

- **Model version**: `m1-14940a009e21` (M1: LightGBM per word, 254 trees, ONNX opset 15).
- **Data**: synthetic `corpus-v4` (generator 2.2.0): train 4,128 documents (including 1,000
  of variety worlds with new receipt and statement layouts, D36), validation 300. The
  documents were read by `mtax ingest batch` and classified (closed set) by
  `doc-classifier` `m1-dae099b3e49d`. No real document was used.
- **Code**: commit `bedf535` plus the changes of 2026-12-28 (the training record says
  `bedf535…-dirty`).
- **Inputs**: 194 node features, a word id and a shape id. New since corpus-v2 (D33): 15
  block features (text height relative to the page, line rank, column segments with an
  address, legal form, the user's own block, contact details or a signature line below, and
  whether the classified subtype is one the user issues or receives) and the keyword groups
  `issuer` and `signature`.
- **Outputs**: probabilities for 31 tags: O, 17 header fields, 13 table columns.
- **Decoder rule (D31)**: a breakdown row without a tagged rate takes the rate printed on
  its row if that rate fits the row's net and VAT.
- **Statement rules (D39, 2026-12-29)**, decoder only, the model is unchanged: a booking
  date printed twice in one entity reads as one date, a tagged running balance gives the
  line amounts as differences, and a full stop OCR read after an amount is dropped. All
  values F1 after the change: `validation` 97.48 → 97.50, `validation_unseen_template`
  97.63 (unchanged), test re-evaluated (test already used) 96.41 → 96.40.
- **Party label rows (D40, 2026-12-29)**, decoder only, the model is unchanged: when the
  tagger finds no issuer name (in contracts also no recipient name), the name next to a
  party label ("Veranstalter", "Auftraggeber: …") is read and listed for review (score
  0.5). No field changes on `validation`, `validation_unseen_template`, calibration or
  train; test re-evaluated (test already used): `contract_form` issuers 0 → 35 of 36,
  issuer name recall 90.63 → 92.73 %, all values F1 96.40 → 96.44.

## Files

| File | What | SHA-256 |
|---|---|---|
| `model.json` | specification: tags, feature names, applicability by class, hashes, training record | `c41d48e541d6ae9aeb7e3773c471e646c08468e3f9795ad94cb5bfc7bd927d66` |
| `vocabulary.json` | word and shape vocabulary | `54192c38242cca03101012c882769a6920da08ae1feabe2d3436681e03d784fb` |
| `model.onnx` | LightGBM multiclass classifier (ONNX opset 15, Git LFS) | `14940a009e21d0a923b6a4e5a49e432b29701c3b9229e1a4401aebddaec22739` |

`ExtractorModel.Load` checks the tag list, the feature names, the vocabulary hash and the
ONNX hash. `mtax extract check` compares the C# outputs with the Python outputs on all
validation words (largest difference 1.6·10⁻⁶).

## Validation

Hyperparameters are unchanged from corpus-v1; early stopping on validation gives a
validation tag F1 of 99.65.

| Split | All values F1 | Header F1 | Table cells F1 | VAT breakdown rows exact (F1) |
|---|---:|---:|---:|---:|
| `validation` | 97.48 [95.82, 98.89] | 97.99 | 97.33 | 93.26 |
| `validation_unseen_template` | 97.51 [96.89, 98.03] | 98.90 | 97.04 | 90.28 |

Since S21 (2026-12-29, D38) the decoder reads a table cell whose entities parse only
together (a date wrapped over three lines: "15." / "November" / "2026"); the model is
unchanged. Statement booking dates on `validation_unseen_template` rose from 97.80 % to
99.69 % recall, all values F1 from 97.51 to 97.63 [97.20, 98.03]; `validation` is unchanged.
Re-evaluated on the used corpus-v4 test: all values F1 96.41 [95.55, 97.17], booking dates
96.73 → 98.06 % recall.

`validation_unseen_template` holds out one invoice family, so it says little about new
layouts of other classes. The block features were chosen with a leave-families-out check
on the train split (`dev/training/lofo_extractor.py`, D33): the train families are split in
two halves, each half is tagged by a model trained on the other. On corpus-v3, issuer name
recall rose from 39.6 % to 57.7 % (documents with every issuer word right: 26.1 % → 49.5 %)
and recipient name recall from 62.2 % to 81.4 %; line item descriptions lost 2.7 points of
recall and issuer VAT IDs 2.5.

## Benchmark (test splits, run once, 2026-12-28)

`test_iid`, `test_unseen_template`, `test_unseen_supplier` and `test_unseen_joint` of
corpus-v4: 1,669 documents.

| Scope | Precision | Recall | F1 |
|---|---:|---:|---:|
| **all values (headline)** | 96.80 | 95.87 | **96.33** [95.47, 97.10] |
| header fields | 97.51 | 95.01 | 96.24 |
| table cells | 96.53 | 96.19 | 96.36 |
| VAT breakdown rows, exact | 88.54 | 94.16 | 91.27 |
| line items, exact rows | 88.08 | 89.46 | 88.76 |
| statement lines, exact rows | 91.12 | 91.28 | 91.20 |

All values F1 per split: test_iid 97.64, test_unseen_supplier 96.04,
test_unseen_template 95.05, test_unseen_joint 95.65. corpus-v3 (`m1-53d3e270cc7a`, same
held-out families, other worlds): 94.93; unseen template 91.90, unseen joint 92.17.

Held-out hotel folios (`receipt_folio`): gross total right in 95.3 % of documents
(corpus-v3: about a third), document date 88.7 %, number 90.0 %.

`issuer_name`: recall 90.63 %, F1 93.49 (corpus-v3: 91.40 %, 93.67). Correct issuer names
by split: test_iid 93.4 %, test_unseen_supplier 95.4 %, test_unseen_template 88.5 %,
test_unseen_joint 85.6 %. `royalty_landscape` 34 of 34, `contract_form` 0 of 36 (35 of 36
with the party label rule of D40, re-evaluated). Templates (`adaptive`) raise header F1
from 96.95 to 97.38.

## Limits

- Synthetic numbers are an upper bound (EVALUATION.md).
- The tagger does not find the issuer of a contract form in a layout it has not seen (0 of
  36 on corpus-v4, as on corpus-v2 and v3): no train layout labels its parties, both train
  contract families name them in a "zwischen … und …" paragraph (S23, D40). The decoder's
  party label rule reads 35 of the 36 (one label is misread by OCR). Trained without both
  contract families, the tagger takes the contract title for the issuer of a prose
  contract (0 of 79) and finds the heading issuer of the numbered contract (67 of 75).
- In the leave-families-out check, three train families stay near 0 for issuer names when
  held out: a dark sidebar (`invoice_sidebar`), an English layout with the issuer above a
  "Billed to" block (`invoice_english`), and a receipt signed at the bottom
  (`receipt_quittung`). The cues are there (D33) but no other train family shows them, so
  the tagger does not learn them. The variety worlds of generator 2.2 (D36) add receipt and
  statement layouts only, so this is not re-measured.
- 41 extra VAT cells in breakdowns: the single VAT total row below a breakdown is sometimes
  read as one more breakdown row.
