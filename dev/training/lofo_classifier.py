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

    ood = out_of_scope(train, calibration, held)
    return FamilyResult(
        family=family,
        documents=int(held.sum()),
        correct=int((pred == truth).sum()),
        rejected=ood.rejected,
        rejected_leave_family_out=ood.rejected_leave_family_out,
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
    threshold: float
    threshold_leave_family_out: float


def out_of_scope(
    train: feat.Split, calibration: feat.Split, held: npt.NDArray[np.bool_]
) -> OutOfScope:
    """Rebuild the detector without the ``held`` train documents and score them."""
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
    lfo_threshold = float(
        np.quantile(
            train_classifier.leave_family_out_similarity(train, rest, exclude=held),
            1 - train_classifier.OOD_IN_SCOPE_ACCEPT,
            method="lower",
        )
    )
    sim = train_classifier.cosine_top_k(
        train.text[held], reference, train_classifier.OOD_K
    )
    return OutOfScope(
        documents=int(held.sum()),
        rejected=int((sim < threshold).sum()),
        rejected_leave_family_out=int((sim < lfo_threshold).sum()),
        threshold=threshold,
        threshold_leave_family_out=lfo_threshold,
    )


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
            f" (leave-family-out threshold {r.rejected_leave_family_out / r.documents:7.2%})"
            f"  confused with {r.confusions}",
            flush=True,
        )
    s = summarize(results)
    # A class held out entirely stands in for out-of-scope documents (no unknown document
    # is in train, validation or calibration).
    novel = {}
    classes = np.array(train.column("class"))
    for cls in NOVEL_CLASSES:
        o = out_of_scope(train, calibration, classes == cls)
        novel[cls] = o
        print(
            f"class {cls:22s} held out: rejected {o.rejected / o.documents:7.2%}"
            f" (leave-family-out threshold {o.rejected_leave_family_out / o.documents:7.2%})",
            flush=True,
        )
    print(
        "novel classes rejected, mean over classes: "
        f"{np.mean([o.rejected / o.documents for o in novel.values()]):.2%}"
        " (leave-family-out threshold "
        f"{np.mean([o.rejected_leave_family_out / o.documents for o in novel.values()]):.2%})"
    )
    print(
        f"\nheld-out families: {len(results)}, {s.documents} documents; "
        f"class accuracy {s.accuracy:.2%} (macro over families {s.macro_accuracy:.2%}); "
        f"rejected as out of scope {s.rejected:.2%} (leave-family-out threshold {s.rejected_leave_family_out:.2%})"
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
                },
                indent=2,
            )
            + "\n",
            encoding="utf-8",
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())
