r"""
Leave-families-out check of the field extractor on the train split (D33).

``validation_unseen_template`` holds out a single invoice family, so it cannot show how
the tagger reads layouts unlike all it has seen. This script splits the train families
into two halves (one or more families per class in each), trains the M1 LightGBM tagger on
one half, scores per-word tags on the other, and swaps. No validation or test document is
used, so feature changes can be judged on it as often as needed.

Usage::

    mtax extract export artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 \\
        --out artifacts/features/extraction-v3
    .venv/bin/python dev/training/lofo_extractor.py \\
        --features artifacts/features/extraction-v3 --dataset artifacts/datasets/corpus-v3 \\
        --field issuer_name --field recipient_name
"""

from __future__ import annotations

import argparse
import dataclasses
import json
import pathlib
import sys

import lightgbm
import numpy as np
import numpy.typing as npt

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import graphs

SEED = 20261227


@dataclasses.dataclass(frozen=True)
class Counts:
    """Word-level counts of one tag."""

    tp: int
    fp: int
    fn: int

    def __add__(self, other: Counts) -> Counts:
        """Sum two counts."""
        return Counts(self.tp + other.tp, self.fp + other.fp, self.fn + other.fn)

    @property
    def recall(self) -> float:
        """Recall, 0 if undefined."""
        return self.tp / max(1, self.tp + self.fn)

    @property
    def precision(self) -> float:
        """Precision, 0 if undefined."""
        return self.tp / max(1, self.tp + self.fp)

    @property
    def f1(self) -> float:
        """F1, 0 if undefined."""
        return 2 * self.tp / max(1, 2 * self.tp + self.fp + self.fn)


@dataclasses.dataclass(frozen=True)
class FieldResult:
    """Scores of one field on the held-out families."""

    words: Counts
    per_family: dict[str, Counts]
    documents_exact: int
    documents: int


def halves(families: list[str]) -> tuple[set[str], set[str]]:
    """Split families into two halves, alternating within each class."""
    by_class: dict[str, list[str]] = {}
    for f in sorted(families):
        by_class.setdefault(f.split("_", 1)[0], []).append(f)
    first: set[str] = set()
    second: set[str] = set()
    for group in by_class.values():
        for i, f in enumerate(group):
            (first if i % 2 == 0 else second).add(f)
    return first, second


def counts(
    truth: npt.NDArray[np.int32], pred: npt.NDArray[np.int64], tag: int
) -> Counts:
    """Word-level counts of ``tag``."""
    return Counts(
        tp=int(((truth == tag) & (pred == tag)).sum()),
        fp=int(((truth != tag) & (pred == tag)).sum()),
        fn=int(((truth == tag) & (pred != tag)).sum()),
    )


def main() -> int:
    """Run the check and print the scores."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--features", type=pathlib.Path, required=True)
    parser.add_argument("--dataset", type=pathlib.Path, required=True)
    parser.add_argument("--field", action="append", default=None)
    parser.add_argument("--trees", type=int, default=150)
    parser.add_argument(
        "--drop",
        action="append",
        default=[],
        help="leave this node feature out of the model (repeatable)",
    )
    args = parser.parse_args()
    fields: list[str] = args.field or ["issuer_name"]

    family = {}
    for line in (
        (args.dataset / "documents.jsonl").read_text(encoding="utf-8").splitlines()
    ):
        if line:
            d = json.loads(line)
            family[d["id"]] = d["family"]
    manifest = graphs.load_manifest(args.features)
    tags: list[str] = manifest["tags"]
    names: list[str] = manifest["node_names"]
    unknown = sorted(set(args.drop) - set(names))
    if unknown:
        parser.error(f"unknown node features: {unknown}")
    keep = np.array([i for i, n in enumerate(names) if n not in set(args.drop)])
    train = graphs.load_split(args.features, "train")
    doc_family = [family[d["document_id"]] for d in train.documents]
    node_family = np.empty(len(train.tags), dtype=object)
    for k, f in enumerate(doc_family):
        node_family[train.node_ptr[k] : train.node_ptr[k + 1]] = f
    # E-invoices carry no layout; they are neither trained on nor scored here.
    families = sorted(set(doc_family) - {"xrechnung_cii"})
    pred = np.zeros(len(train.tags), dtype=np.int64)
    scored = np.zeros(len(train.tags), dtype=bool)
    for held in halves(families):
        fit = ~np.isin(node_family, [*held, "xrechnung_cii"])
        test = np.isin(node_family, list(held))
        present = sorted({int(t) for t in np.unique(train.tags[fit])})
        compact = {t: i for i, t in enumerate(present)}
        model = lightgbm.LGBMClassifier(
            objective="multiclass",
            n_estimators=args.trees,
            learning_rate=0.05,
            num_leaves=31,
            min_child_samples=20,
            min_child_weight=1.0,
            reg_lambda=1.0,
            max_delta_step=2.0,
            colsample_bytree=0.8,
            random_state=SEED,
            deterministic=True,
            force_row_wise=True,
            n_jobs=-1,
            verbose=-1,
        )
        model.fit(
            train.dense[fit][:, keep],
            np.array([compact[int(t)] for t in train.tags[fit]]),
        )
        proba = model.predict_proba(train.dense[test][:, keep])
        pred[test] = np.array(present)[np.asarray(proba).argmax(axis=1)]
        scored |= test
        print(f"trained without {sorted(held)}", flush=True)

    for name in fields:
        tag = tags.index(name)
        per_family = {
            f: counts(train.tags[node_family == f], pred[node_family == f], tag)
            for f in families
        }
        exact = total = 0
        for k, f in enumerate(doc_family):
            if f not in families:
                continue
            a, b = int(train.node_ptr[k]), int(train.node_ptr[k + 1])
            truth = train.tags[a:b] == tag
            if truth.any():
                total += 1
                exact += int(np.array_equal(truth, pred[a:b] == tag))
        words = sum(per_family.values(), Counts(0, 0, 0))
        result = FieldResult(words, per_family, exact, total)
        print(f"\n{name}")
        for f, c in sorted(result.per_family.items()):
            print(f"  {f:22s} recall {c.recall:.3f} precision {c.precision:.3f}")
        print(
            f"  words: recall {words.recall:.4f} precision {words.precision:.4f} "
            f"F1 {words.f1:.4f}; documents exact {exact}/{total} = "
            f"{exact / max(1, total):.4f}"
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())
