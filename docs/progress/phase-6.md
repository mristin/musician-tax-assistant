# Progress report: Phase 6 (templates)

Date: 2026-12-27. State: DESIGN.md §7.7 is implemented and measured on Linux.
Nothing is committed. Templates are stored by the application (Phase 9).

## Results (synthetic corpus-v1)

Clusters are formed within each split. The truth is issuer × layout family. In each
cluster with at least two documents, the first document's annotation plays the user's
correction, and the template learned from it reads the other documents. Threshold
(0.55) and policy (`resolve`) are frozen from validation; each test split ran once.

| Split | B³ P / R / F1 | Documents read with a template | Header F1: model → resolve | → override |
|---|---|---:|---|---|
| validation | 89.92 / 88.36 / 89.13 | 207 | 97.75 → 97.70 | 95.04 |
| test_iid | 85.13 / 88.42 / 86.74 | 304 | 97.95 → 97.87 | 93.20 |
| test_unseen_supplier | 90.34 / 90.59 / 90.47 | 162 | 96.93 → 96.72 | 93.74 |
| test_unseen_template | 79.07 / 84.66 / 81.77 | 101 | 85.17 → **86.92** | **92.58** |
| test_unseen_joint | 87.66 / 79.55 / 83.41 | 88 | 83.09 → **86.06** | **91.47** |

In error units (false positives plus false negatives per field), `resolve` fixed 28 and
added 6 errors on unseen templates, and fixed 39 and added 7 on unseen joint.

## Findings

- **Templates fix what the model cannot do: unseen layouts.** One corrected document per
  template lifts header F1 on unseen layout families by 7–8 points with `override`. On
  layouts the model knows, `override` costs 3–5 points (repeated labels, values that
  move), so validation chose `resolve`. That gains 1.8–3.0 points on unseen layouts and
  costs ≤ 0.2 on known ones.
- **Next iteration** (validation cannot show this, because its layouts are known): switch
  to `override` per template when its own reviewed documents show the model erring,
  e.g. after the second review of the template. This needs no test data to tune.
- Clustering errs towards merging similar house styles (precision 79–90). A wrong merge
  only means a template's labels are not found, which leaves the model's values.

## Problems found and fixed on the way

- The issuer alone is the wrong truth for a template: a shop prints receipts and
  invoices in different families. The truth is now issuer × family.
- Unweighted MinHash Jaccard was dominated by content words (B³-F1 80.4). Words weighted
  by IDF, with words seen once weighted 0, reached 89.1 (D24).
- "Broken" first missed a missed value turning into a wrong one. Fixed and broken are now
  counted in error units.

## Not done / open

- Templates are not yet stored, versioned on disk or offered in a UI (Phase 9).
- Line items are not read by templates (header fields only).
