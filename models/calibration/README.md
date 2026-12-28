# Model card: calibration

Isotonic calibration of field confidences, split-conformal thresholds for the classifier
heads and the auto-accept threshold, used by `Uncertainty` (DESIGN.md §7.9). Fitted in C# by
`mtax calibrate fit` on the `calibration` split only.

- **File**: `model.json` (SHA-256
  `8fd5b7f808433eba72080274786598384f8e05097ec0fa88a4546d14c02050a3`).
- **For**: classifier `m1-599b82e916f1` and extractor `m1-53d3e270cc7a`. Refit whenever
  either changes.
- **Data**: synthetic `corpus-v3`, `calibration`: 611 documents, 4,816 present header
  values. Calibration includes the validation-held-out layout family (D30), so the sets
  also cover one unseen layout.
- **Auto-accept**: calibrated confidence ≥ 0.9747, chosen for 99 % precision on
  calibration.

## Benchmark (test splits, run once, 2026-12-28)

1,632 in-scope documents of the four test splits that have labels.

| Head | Target | Coverage | Mean set size |
|---|---:|---:|---:|
| class | 95 % | 93.93 % (corpus-v2: 99.51 %) | 1.000 |
| subtype | 95 % | 96.08 % | 1.000 |
| purpose | 95 % | 95.33 % | 1.000 |

Field confidence (12,733 present header values): ECE 0.027 raw, 0.019 calibrated.
Auto-accept takes 88.39 % of values at 98.51 % precision.

Review priority: 542 of 1,632 documents have at least one header error (corpus-v2: 836 of
1,639). The risk score has AUROC 78.88 (corpus-v2: 91.55), and reviewing the riskiest 50 %
catches 81.2 % of them.

## Limits

- The sets are singletons at both targets: the classifier is nearly always sure on
  synthetic data. Class coverage on test (93.93 %) misses the 95 % target: hotel folios in
  an unseen layout are read as invoices with confidence, and calibration holds out only one
  invoice family. Real documents will need real calibration data.
- Precision of auto-accept on test (98.51 %) is below the 99 % aimed for on calibration:
  unseen suppliers and layouts are harder than the calibration worlds.
- The risk score ranks worse than on corpus-v2 (AUROC 78.88 against 91.55), while fewer
  documents have errors. Not analysed yet.
