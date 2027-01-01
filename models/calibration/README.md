# Model card: calibration

Isotonic calibration of field confidences, split-conformal thresholds for the classifier
heads and the auto-accept threshold, used by `Uncertainty` (DESIGN.md §7.9). Fitted in C# by
`mtax calibrate fit` on the `calibration` split only.

- **File**: `model.json` (SHA-256
  `f107b589c20b5abbbc0998690d4536fadd65bfcb80fa7b9b77ae6adcd2accc39`).
- **For**: classifier `m2-684ba254e987` and extractor `m1-dc172e8a9020`. Refit whenever
  either changes (refitted for `m2-684ba254e987`, S35: the same values as for
  `m2-59af19d0b2fe`, whose heads it shares).
- **Data**: synthetic `corpus-v5`, `calibration`: 625 in-scope documents, 4,964 values (the
  312 out-of-scope documents of the tuning kinds, D41, are skipped). Calibration includes
  the validation-held-out layout family (D30), so the sets also cover one unseen layout.
- **Auto-accept**: calibrated confidence ≥ 0.904, chosen for 99 % precision on
  calibration (corpus-v4: 0.990). The corpus-v5 extractor is surer and more often right on
  calibration (98.6 % of the values are accepted there), so a lower threshold reaches the
  same precision.

## Validation

| Split | Auto-accepted values | Precision | ECE raw / calibrated | Risk score AUROC |
|---|---:|---:|---|---:|
| `validation` | 98.51 % | 98.78 % | 0.015 / 0.006 | 90.08 |
| `validation_unseen_template` | 98.12 % | 99.34 % | 0.010 / 0.004 | 85.54 |

## Benchmark (test splits, run once, 2026-12-29)

1,612 in-scope documents of the four corpus-v5 test splits that have labels.

| Head | Target | Coverage | Mean set size |
|---|---:|---:|---:|
| class | 95 % | 99.26 % (corpus-v4: 99.04 %) | 1.000 |
| subtype | 95 % | 97.15 % | 1.000 |
| purpose | 95 % | 96.57 % | 1.000 |

Field confidence (12,682 present header values): ECE 0.010 raw, 0.010 calibrated.
Auto-accept takes 94.61 % of values at 99.16 % precision (corpus-v4: 83.96 % at 99.15 %).

Review priority: 350 of 1,612 documents have at least one header error (corpus-v4: 419 of
1,669). The risk score has AUROC 85.82 (corpus-v4: 84.41; re-evaluated after S21–S23:
84.61).

## Limits

- The sets are singletons at both targets: the classifier is nearly always sure on
  synthetic data. Real documents will need real calibration data.
- Calibration holds out only one invoice family, so the coverage on new layouts of other
  classes rests on the train-side variety (D36), not on calibration.
- The auto-accept threshold moved from 0.990 to 0.904 with the new models; on validation
  it keeps 98.8–99.3 % precision. A threshold this far from 1 depends on the isotonic fit of
  a few hundred low-confidence values; it should be watched on the next corpus.
