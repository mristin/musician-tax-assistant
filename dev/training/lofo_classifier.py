r"""
Leave-one-family-out check of the document classifier on the train split (D36).

The test splits hold out one layout family per class; ``validation_unseen_template``
holds out only one invoice family. This script holds out each train layout family in
turn (everywhere in train), fits the class head (linear SVM, the shipped ``C``) on the
rest and scores the held-out family's documents:

- closed-set class accuracy (the family is a layout the model has not seen);
- out of scope: the share rejected by the nearest-neighbour detector, whose reference
  vectors and thresholds are rebuilt without the family (from the in-scope
  ``calibration`` documents of the other families, as in training), with the global
  calibration threshold of corpus-v3 and with the leave-family-out threshold of D36
  (from the other train families scored against each other).

With the amount rule (D41) a document is also rejected if it prints fewer amounts than
the fewest that 99.5 % of the remaining in-scope train documents print ("combined").
"Class thresholds" (D47) lower the leave-family-out threshold for the class the held-out
document is predicted as, to the quantile that keeps 95 % of that class's remaining
documents; reported with the amount rule.
The out-of-scope documents of ``calibration`` (generator ≥ 2.3: tuning kinds that
``test_unknown`` never uses, D41) are scored by the detector of the full train split,
per kind.

No validation or test document is scored, so the check can drive decisions as often as
needed. The text vocabulary is the one of the full train split (a held-out family's own
words stay in the vector but have no weight), which makes the check slightly pessimistic.

Usage::

    mtax features export artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 \\
        --out artifacts/features/corpus-v3
    .venv/bin/python dev/training/lofo_classifier.py --features artifacts/features/corpus-v3
"""

from __future__ import annotations

import argparse
import dataclasses
import json
import pathlib
import sys

import numpy as np
import numpy.typing as npt
import scipy.sparse
from sklearn.svm import LinearSVC

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import features as feat
import train_classifier

#: The layout families of the corpus-v3 train split. Scoring only these keeps rounds with
#: added families comparable; added families stay in every fit.
V3_TRAIN_FAMILIES = [
    "admin_letter",
    "admin_notice",
    "contract_numbered",
    "contract_prose",
    "insurance_letter",
    "insurance_notice",
    "invoice_english",
    "invoice_minimal",
    "invoice_sidebar",
    "invoice_table_heavy",
    "receipt_quittung",
    "receipt_thermal",
    "royalty_portrait",
    "royalty_summary",
    "statement_boxed",
    "statement_list",
]

#: Classes held out one at a time as stand-ins for out-of-scope documents.
NOVEL_CLASSES = [
    "administrative",
    "bank_statement",
    "contract",
    "insurance",
    "receipt",
    "royalty_statement",
]


@dataclasses.dataclass(frozen=True)
class FamilyResult:
    """Scores of one held-out family."""

    family: str
    documents: int
    correct: int
    rejected: int
    rejected_leave_family_out: int
    rejected_combined: int
    rejected_class_thresholds: int
    confusions: dict[str, int]
    threshold: float
    threshold_leave_family_out: float


@dataclasses.dataclass(frozen=True)
class Summary:
    """Pooled scores over the held-out families."""

    documents: int
    accuracy: float
    macro_accuracy: float
    rejected: float
    rejected_leave_family_out: float
    rejected_combined: float
    rejected_class_thresholds: float


def hold_out(
    train: feat.Split, calibration: feat.Split, family: str, c: float
) -> FamilyResult:
    """Fit without ``family`` and score its documents."""
    families = np.array(train.column("family"))
    classes = np.array(train.column("class"))
    held = families == family
    fit = ~held & (classes != "unknown")
    model = LinearSVC(C=c, class_weight="balanced", random_state=0, max_iter=20000)
    model.fit(train.text[fit], classes[fit])
    pred = model.predict(train.text[held])
    truth = classes[held]
    confusions: dict[str, int] = {}
    for t, p in zip(truth, pred, strict=True):
        if t != p:
            confusions[str(p)] = confusions.get(str(p), 0) + 1

    ood = out_of_scope(train, calibration, held, pred)
    return FamilyResult(
        family=family,
        documents=int(held.sum()),
        correct=int((pred == truth).sum()),
        rejected=ood.rejected,
        rejected_leave_family_out=ood.rejected_leave_family_out,
        rejected_combined=ood.rejected_combined,
        rejected_class_thresholds=ood.rejected_class_thresholds,
        confusions=confusions,
        threshold=ood.threshold,
        threshold_leave_family_out=ood.threshold_leave_family_out,
    )


@dataclasses.dataclass(frozen=True)
class OutOfScope:
    """Held-out documents rejected by the detector built without them."""

    documents: int
    rejected: int
    rejected_leave_family_out: int
    rejected_combined: int
    rejected_class_thresholds: int
    threshold: float
    threshold_leave_family_out: float
    min_amounts: int


def amounts_of(split: feat.Split) -> npt.NDArray[np.int64]:
    """Return the words that read as an amount, per document (D41)."""
    result: npt.NDArray[np.int64] = train_classifier.amount_counts(split, DENSE_NAMES)
    return result


#: Dense feature names of the loaded features (set in ``main``).
DENSE_NAMES: list[str] = []


def out_of_scope(
    train: feat.Split,
    calibration: feat.Split,
    held: npt.NDArray[np.bool_],
    predicted: npt.NDArray[np.str_],
) -> OutOfScope:
    """
    Rebuild the detector without the ``held`` train documents and score them.

    ``predicted`` holds the classes the held-out documents are predicted as by a class
    head fitted without them; they choose the class threshold (D47).
    """
    families = np.array(train.column("family"))
    classes = np.array(train.column("class"))
    held_families = set(families[held])
    reference = scipy.sparse.csr_matrix(train.text[~held])
    cal_families = np.array(calibration.column("family"))
    cal_classes = np.array(calibration.column("class"))
    cal_rows = np.flatnonzero(
        (cal_classes != "unknown") & ~np.isin(cal_families, list(held_families))
    )
    cal_sim = train_classifier.cosine_top_k(
        calibration.text[cal_rows], reference, train_classifier.OOD_K
    )
    threshold = float(
        np.quantile(cal_sim, 1 - train_classifier.OOD_IN_SCOPE_ACCEPT, method="lower")
    )
    rest = np.flatnonzero(
        ~held & (classes != "unknown") & (families != "xrechnung_cii")
    )
    rest_sim = train_classifier.leave_family_out_similarity(train, rest, exclude=held)
    lfo_threshold = float(
        np.quantile(rest_sim, 1 - train_classifier.OOD_IN_SCOPE_ACCEPT, method="lower")
    )
    per_class = train_classifier.class_thresholds(
        rest_sim, classes[rest], lfo_threshold
    )
    sim = train_classifier.cosine_top_k(
        train.text[held], reference, train_classifier.OOD_K
    )
    amounts = amounts_of(train)
    min_amounts = train_classifier.choose_min_amounts(amounts[rest])
    class_threshold = np.array(
        [per_class.get(str(c), lfo_threshold) for c in predicted]
    )
    return OutOfScope(
        documents=int(held.sum()),
        rejected=int((sim < threshold).sum()),
        rejected_leave_family_out=int((sim < lfo_threshold).sum()),
        rejected_combined=int(
            ((sim < lfo_threshold) | (amounts[held] < min_amounts)).sum()
        ),
        rejected_class_thresholds=int(
            ((sim < class_threshold) | (amounts[held] < min_amounts)).sum()
        ),
        threshold=threshold,
        threshold_leave_family_out=lfo_threshold,
        min_amounts=min_amounts,
    )


@dataclasses.dataclass(frozen=True)
class UnknownKind:
    """Out-of-scope documents of one kind in ``calibration``, scored by the full detector."""

    family: str
    documents: int
    rejected_leave_family_out: int
    rejected_combined: int
    rejected_class_thresholds: int
    with_amounts: int


def calibration_unknowns(
    train: feat.Split, calibration: feat.Split, c: float
) -> list[UnknownKind]:
    """Score the out-of-scope ``calibration`` documents with the detector of all of train."""
    families = np.array(train.column("family"))
    classes = np.array(train.column("class"))
    rest = np.flatnonzero((classes != "unknown") & (families != "xrechnung_cii"))
    rest_sim = train_classifier.leave_family_out_similarity(train, rest)
    threshold = float(
        np.quantile(rest_sim, 1 - train_classifier.OOD_IN_SCOPE_ACCEPT, method="lower")
    )
    per_class = train_classifier.class_thresholds(rest_sim, classes[rest], threshold)
    min_amounts = train_classifier.choose_min_amounts(amounts_of(train)[rest])
    cal_classes = np.array(calibration.column("class"))
    cal_families = np.array(calibration.column("family"))
    rows = np.flatnonzero(cal_classes == "unknown")
    if len(rows) == 0:
        return []
    reference = scipy.sparse.csr_matrix(train.text)
    sim = train_classifier.cosine_top_k(
        calibration.text[rows], reference, train_classifier.OOD_K
    )
    amounts = amounts_of(calibration)[rows]
    fit = classes != "unknown"
    model = LinearSVC(C=c, class_weight="balanced", random_state=0, max_iter=20000)
    model.fit(train.text[fit], classes[fit])
    class_threshold = np.array(
        [
            per_class.get(str(p), threshold)
            for p in model.predict(calibration.text[rows])
        ]
    )
    result = []
    for family in sorted(set(cal_families[rows])):
        m = cal_families[rows] == family
        result.append(
            UnknownKind(
                family=str(family),
                documents=int(m.sum()),
                rejected_leave_family_out=int((sim[m] < threshold).sum()),
                rejected_combined=int(
                    ((sim[m] < threshold) | (amounts[m] < min_amounts)).sum()
                ),
                rejected_class_thresholds=int(
                    ((sim[m] < class_threshold[m]) | (amounts[m] < min_amounts)).sum()
                ),
                with_amounts=int((amounts[m] > 0).sum()),
            )
        )
    return result


def summarize(results: list[FamilyResult]) -> Summary:
    """Pool the per-family results."""
    documents = sum(r.documents for r in results)
    return Summary(
        documents=documents,
        accuracy=sum(r.correct for r in results) / max(1, documents),
        macro_accuracy=float(np.mean([r.correct / r.documents for r in results])),
        rejected=sum(r.rejected for r in results) / max(1, documents),
        rejected_leave_family_out=sum(r.rejected_leave_family_out for r in results)
        / max(1, documents),
        rejected_combined=sum(r.rejected_combined for r in results) / max(1, documents),
        rejected_class_thresholds=sum(r.rejected_class_thresholds for r in results)
        / max(1, documents),
    )


def main() -> int:
    """Run the check and print the scores."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--features", type=pathlib.Path, required=True)
    parser.add_argument("--c", type=float, default=0.3, help="SVM C of the class head")
    parser.add_argument(
        "--family",
        action="append",
        default=None,
        help="hold out only this family (repeatable; default: the corpus-v3 train families)",
    )
    parser.add_argument("--json", type=pathlib.Path, default=None, help="write results")
    args = parser.parse_args()

    manifest = feat.load_manifest(args.features)
    DENSE_NAMES[:] = manifest["dense_names"]
    dim = int(manifest["text_dimension"])
    train = feat.load_split(args.features, "train", dim)
    calibration = feat.load_split(args.features, "calibration", dim)
    present = set(train.column("family"))
    families = [f for f in (args.family or V3_TRAIN_FAMILIES) if f in present]

    results = []
    for family in families:
        r = hold_out(train, calibration, family, args.c)
        results.append(r)
        print(
            f"{r.family:22s} {r.documents:5d} docs  accuracy {r.correct / r.documents:7.2%}"
            f"  rejected {r.rejected / r.documents:7.2%}"
            f" (leave-family-out threshold {r.rejected_leave_family_out / r.documents:7.2%},"
            f" with the amount rule {r.rejected_combined / r.documents:7.2%},"
            f" class thresholds {r.rejected_class_thresholds / r.documents:7.2%})"
            f"  confused with {r.confusions}",
            flush=True,
        )
    s = summarize(results)
    # A class held out entirely stands in for out-of-scope documents that resemble the
    # business documents (the unknown documents of calibration, D41, are scored below).
    novel = {}
    classes = np.array(train.column("class"))
    for cls in NOVEL_CLASSES:
        held = classes == cls
        fit = ~held & (classes != "unknown")
        model = LinearSVC(
            C=args.c, class_weight="balanced", random_state=0, max_iter=20000
        )
        model.fit(train.text[fit], classes[fit])
        o = out_of_scope(train, calibration, held, model.predict(train.text[held]))
        novel[cls] = o
        print(
            f"class {cls:22s} held out: rejected {o.rejected / o.documents:7.2%}"
            f" (leave-family-out threshold {o.rejected_leave_family_out / o.documents:7.2%},"
            f" with the amount rule {o.rejected_combined / o.documents:7.2%},"
            f" class thresholds {o.rejected_class_thresholds / o.documents:7.2%})",
            flush=True,
        )
    print(
        "novel classes rejected, mean over classes: "
        f"{np.mean([o.rejected / o.documents for o in novel.values()]):.2%}"
        " (leave-family-out threshold "
        f"{np.mean([o.rejected_leave_family_out / o.documents for o in novel.values()]):.2%},"
        " with the amount rule "
        f"{np.mean([o.rejected_combined / o.documents for o in novel.values()]):.2%},"
        " class thresholds "
        f"{np.mean([o.rejected_class_thresholds / o.documents for o in novel.values()]):.2%})"
    )
    unknowns = calibration_unknowns(train, calibration, args.c)
    for u in unknowns:
        print(
            f"calibration {u.family:24s} {u.documents:4d} docs ({u.with_amounts} with amounts):"
            f" rejected {u.rejected_leave_family_out / u.documents:7.2%},"
            f" with the amount rule {u.rejected_combined / u.documents:7.2%},"
            f" class thresholds {u.rejected_class_thresholds / u.documents:7.2%}"
        )
    if unknowns:
        n = sum(u.documents for u in unknowns)
        print(
            f"calibration unknowns: {n} documents, rejected "
            f"{sum(u.rejected_leave_family_out for u in unknowns) / n:.2%}, with the amount rule "
            f"{sum(u.rejected_combined for u in unknowns) / n:.2%}, class thresholds "
            f"{sum(u.rejected_class_thresholds for u in unknowns) / n:.2%} (macro over kinds "
            f"{np.mean([u.rejected_leave_family_out / u.documents for u in unknowns]):.2%} → "
            f"{np.mean([u.rejected_combined / u.documents for u in unknowns]):.2%} → "
            f"{np.mean([u.rejected_class_thresholds / u.documents for u in unknowns]):.2%})"
        )
    print(
        f"\nheld-out families: {len(results)}, {s.documents} documents; "
        f"class accuracy {s.accuracy:.2%} (macro over families {s.macro_accuracy:.2%}); "
        f"rejected as out of scope {s.rejected:.2%} (leave-family-out threshold {s.rejected_leave_family_out:.2%}, "
        f"with the amount rule {s.rejected_combined:.2%}, class thresholds {s.rejected_class_thresholds:.2%})"
    )
    if args.json is not None:
        args.json.write_text(
            json.dumps(
                {
                    "summary": dataclasses.asdict(s),
                    "families": [dataclasses.asdict(r) for r in results],
                    "novel_classes": {
                        k: dataclasses.asdict(v) for k, v in novel.items()
                    },
                    "calibration_unknowns": [dataclasses.asdict(u) for u in unknowns],
                },
                indent=2,
            )
            + "\n",
            encoding="utf-8",
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())
