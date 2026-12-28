# Model card: calibration

Isotonic calibration of field confidences, split-conformal thresholds for the classifier
heads and the auto-accept threshold, used by `Uncertainty` (DESIGN.md §7.9). Fitted in C# by
`mtax calibrate fit` on the `calibration` split only.

- **File**: `model.json` (SHA-256
  `9df1f6bd09f9a99aeb9226ed0ce37eed933ae0f6850d9bdb9c8c76ca1e61f307`).
- **For**: classifier `m1-dae099b3e49d` and extractor `m1-14940a009e21`. Refit whenever
  either changes.
- **Data**: synthetic `corpus-v4`, `calibration`: 600 documents, 4,672 values. Calibration includes the validation-held-out layout family (D30), so the sets
  also cover one unseen layout.
- **Auto-accept**: calibrated confidence ≥ 0.990, chosen for 99 % precision on
  calibration.

## Benchmark (test splits, run once, 2026-12-28)

1,669 in-scope documents of the four corpus-v4 test splits that have labels.

| Head | Target | Coverage | Mean set size |
|---|---:|---:|---:|
| class | 95 % | 99.04 % (corpus-v3: 93.93 %) | 1.000 |
| subtype | 95 % | 99.16 % | 1.000 |
| purpose | 95 % | 96.65 % | 1.000 |

Field confidence (13,026 present header values): ECE 0.019 raw, 0.014 calibrated.
Auto-accept takes 83.96 % of values at 99.15 % precision (corpus-v3: 88.39 % at 98.51 %).

Review priority: 419 of 1,669 documents have at least one header error (corpus-v3: 542 of
1,632). The risk score has AUROC 84.41 (corpus-v3: 78.88), and reviewing the riskiest 50 %
catches 89.3 % of them.

## Limits

- The sets are singletons at both targets: the classifier is nearly always sure on
  synthetic data. Real documents will need real calibration data.
- Calibration holds out only one invoice family, so the coverage on new layouts of other
  classes rests on the train-side variety (D36), not on calibration.
- The risk score ranks better than on corpus-v3 but worse than on corpus-v2 (AUROC 91.55).
  Not analysed yet.
