# Progress report: Phase 4 (field extraction)

Date: 2026-12-27. State: milestones 1–5 of DESIGN.md §7.5.9 are implemented and
measured on Linux. Nothing is committed yet, so the CI matrix (Windows, macOS) has not
run.

## Milestones

| # | Milestone | State |
|---|---|---|
| 1 | Extraction schema, value parsers, labels, word graph with visual rows, `mtax extract export` | done |
| 2 | M0 rules, shared decoder (five states, rows, applicability), `mtax extract eval` | done |
| 3 | M1 LightGBM tagger, `mtax extract check` (largest difference 1.1e-6) | done |
| 4 | M2 graph network (PyTorch → ONNX opset 17), equivalence test (2e-6), ship decision | done; M1 ships (tie) |
| 5 | Test splits once; model card, progress report, documentation | done |

## Results

All numbers are on synthetic `corpus-v1` and are an upper bound for real documents.
Details are in [models/field-extractor/README.md](../../models/field-extractor/README.md).

| | Validation (selection) | Test (once) |
|---|---:|---:|
| Headline micro-F1, all values | 96.66 [94.89, 98.13] | 94.22 [92.57, 95.92] |
| Header fields F1 | 97.61 | 93.45 |
| Table cells F1 | 96.28 | 94.51 |
| Exact rows: line items, statement lines | 91.02, 91.60 | 85.33, 90.57 |

Test by split: iid 96.71, unseen supplier 96.88, unseen template 89.27, unseen joint
88.41.

## Error analysis (test, for the next iteration; nothing was changed after it)

- **Unseen layout families** account for most of the drop from validation to test. Unseen
  suppliers in seen families score as well as iid.
- **Receipts** (84.33) suffer most: thermal receipts of an unseen family plus degraded
  scans. Severe scans reach only 56.29 F1, with a recall of 48.63.
- **E-invoice false positives** (115): the XML carries values the PDF does not print,
  and the annotation counts only what is printed. The scoring treats this correctly as a
  disagreement, but it is arguably not an error of the product. A future evaluation could
  score XML documents against the XML.
- **VAT breakdown**: three of four columns have no train labels (a generator gap).
  `vat_total` recall (75.28) suffers where breakdown and totals share labels.
- **Opening balance** recall is 69.74: on unseen statement families the label wording
  differs.

## Problems found and fixed on the way

- Ingestion lines stop at block borders, so "the word to the right of a label" was in
  another line. Visual rows are now rebuilt from geometry (D22), which raised M0's date
  recall from 2 % to usable levels.
- Skewed scans shifted row assignment by one. Rows are now compared after removing the
  median baseline angle per page: exact line-item rows went from 84 % to 91 % on
  validation.
- LightGBM multiclass boosting diverged after about 16 trees. Fixed with min_child_weight,
  L2 regularization and max_delta_step, and a lower learning rate.
- The first M2 export was wrong: ONNX `ScatterND` (from `index_add`) does not accumulate
  repeated indices. The export assertion caught it. The export now uses a dense
  incidence matrix, and the training script checks dense against sparse and ONNX against
  PyTorch.
- Truth rows whose cells are all absent were counted as missed rows; they are now
  skipped. "0,001 €" parsed as 1 €; grouping must now be in threes without a leading
  zero group.

## Not done / open

- The VAT breakdown columns cannot be learned until the generator annotates them.
- Real documents have not been measured.
- Currency is never read from the page.

## Next

Phase 5 (constraints) checks the extracted amounts against each other and abstains or
reports conflicts.
