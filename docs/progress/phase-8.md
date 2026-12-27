# Progress report: Phase 8 (uncertainty)

Date: 2026-12-27. State: DESIGN.md §7.9 is implemented and measured on Linux.
Nothing is committed. The fitted model is `models/calibration/model.json` (SHA-256
`abb8f165c973b826e28b3408f75970cea5f4e5c7407c61738c0d8a3b7e1fc18a`), for classifier
`m2-b4f31b9d9ead` and extractor `m1-18d791c7803d`, fitted on 304 calibration documents
(2,438 present header values).

## Results (synthetic corpus-v1)

| | Validation | Test (once) |
|---|---:|---:|
| Class set coverage, target 90 / 95 % | 100.00 | 99.24 |
| Subtype set coverage | 99.34 | 96.96 |
| Purpose set coverage | 99.62 | 94.78 |
| Mean set size (all heads) | 1.00 | 1.00 |
| Field ECE raw → calibrated | 0.011 → 0.004 | 0.017 → 0.017 |
| Auto-accepted values (precision) | 98.21 % (98.93 %) | 93.59 % (98.40 %) |
| Review risk AUROC | 85.06 | 88.66 |
| Erroneous documents caught when reviewing 20 % / 30 % / 50 % | 67.8 / 74.6 / 86.4 % | 43.9 / 66.3 / 89.5 % |

## Findings

- The classifier is almost always right on calibration, so every conformal set has one
  label. The sets add nothing yet, but they will once real documents disagree.
  Coverage on test purpose (94.78 %) misses the 95 % target: the test splits contain
  unseen layouts, which breaks exchangeability with calibration. This is expected and
  is the reason review must not rely on the sets alone.
- Isotonic calibration helps in distribution (validation ECE 0.011 → 0.004) but not under
  shift (test unchanged, Brier slightly worse). The auto-accept threshold held its
  precision only roughly (98.40 % against 99 % targeted).
- Missed values dominate document errors, and they have no score. What made the review
  order useful (AUROC 70 → 85 on validation) was the extractor's own `ambiguous` and
  `illegible` states.

## Not done / open

- Mondrian (per class or per field) calibration, once real documents exist.
- Rollback of model versions is part of Phase 9's store.
