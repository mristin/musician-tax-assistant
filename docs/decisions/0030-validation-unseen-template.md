# D30: A held-out validation family for choosing settings on unseen layouts

**Context.** Policies that matter only on unseen layouts (the template policy, calibration
for unknown layouts) could not be chosen without looking at the test split, which is
evaluated once.

**Decision.** Generator 2.0 holds out a second layout family (for classes with at least
5 families) for the `validation_unseen_template` split and for calibration. It never appears
in train or test, and the dataset validator checks for leakage. The template policy
`adaptive` replaces the model's reading only:
- for fields the model left ambiguous or illegible, as `resolve` does;
- for fields the user had to correct on the template's own reviewed documents.

It has no parameter, so nothing is tuned on test.

**Consequences.** One fewer invoice family for training. Calibration now sees unseen
layouts, so conformal sets stay valid there. Reversible.
