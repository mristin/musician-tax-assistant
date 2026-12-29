r"""
Leave-family-out check of payment matching on the train split (D39).

``validation`` and ``validation_unseen_template`` hold out no bank statement layout. For
each train statement family in turn, this script trains the field extractor
(``train_extractor.py --exclude-family``) and the reconciler
(``mtax reconcile train --exclude-family``) without it, runs ``mtax reconcile eval
--details`` on the train archives that hold such a statement (pipeline and annotation
fields), and counts with ``payment_misses.py`` the true payment pairs on its statements
that are found, with the first cause of every miss. No validation or test document is
used. The classifier is the given one (trained with the family).

Usage::

    .venv/bin/python dev/training/lofo_payments.py --dataset artifacts/datasets/corpus-v4 \
        --ingested artifacts/ingested/corpus-v4 --features artifacts/features/extraction-v4 \
        --out artifacts/s22/lofo --label new \
        --mtax src/MusicianTax.Cli/bin/Release/net10.0/mtax

``--skip-extractor`` reuses ``<out>/ext-<family>`` from an earlier run (the extractors do
not depend on the reconciliation code, so two code versions can share them).
"""

from __future__ import annotations

import argparse
import collections
import dataclasses
import json
import pathlib
import subprocess
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import payment_misses

REPO = pathlib.Path(__file__).resolve().parents[2]


@dataclasses.dataclass(frozen=True)
class FoldResult:
    """The payment pairs on the statements of one held-out family."""

    family: str
    pairs: int
    found_pipeline: int
    found_annotation: int
    false_pipeline: int
    causes: dict[str, int]


def statement_families(dataset: pathlib.Path) -> list[str]:
    """List the layout families of the train bank statements."""
    families = set()
    with (dataset / "documents.jsonl").open(encoding="utf-8") as f:
        for line in f:
            d = json.loads(line)
            if d["split"] == "train" and d["class"] == "bank_statement":
                families.add(d["family"])
    return sorted(families)


def run(cmd: list[str]) -> None:
    """Run a command, failing loudly."""
    subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, cwd=REPO)


def fold(args: argparse.Namespace, family: str) -> FoldResult:
    """Train without ``family`` and score the pairs on its statements."""
    out: pathlib.Path = args.out
    ext = out / f"ext-{family}"
    rec = out / f"rec-{args.label}-{family}"
    if not args.skip_extractor:
        run(
            [
                sys.executable,
                str(REPO / "dev/training/train_extractor.py"),
                "--model",
                "lightgbm",
                "--features",
                str(args.features),
                "--dataset",
                str(args.dataset),
                "--exclude-family",
                family,
                "--out",
                str(ext),
                "--mtax",
                args.mtax,
            ]
        )
    mtax = args.mtax.split()
    run(
        [
            *mtax,
            "reconcile",
            "train",
            str(args.dataset),
            "--out",
            str(rec),
            "--thresholds",
            "0,-1,0",
            "--exclude-family",
            family,
        ]
    )
    details = {}
    for fields in ("pipe", "annot"):
        path = out / f"det-{args.label}-{family}-{fields}.jsonl"
        cmd = [
            *mtax,
            "reconcile",
            "eval",
            str(args.dataset),
            "--split",
            "train",
            "--worlds-with-family",
            family,
            "--model",
            str(rec),
            "--label",
            f"lofo-{args.label}-{family}-{fields}",
            "--details",
            str(path),
        ]
        if fields == "pipe":
            cmd += [
                "--ingested",
                str(args.ingested),
                "--classifier",
                str(args.classifier),
                "--extractor",
                str(ext),
            ]
        run(cmd)
        details[fields] = payment_misses.read_details(path)
    b = payment_misses.breakdown(details["pipe"], details["annot"], family)
    return FoldResult(
        family=family,
        pairs=b.pairs,
        found_pipeline=b.found_pipeline,
        found_annotation=b.found_annotation,
        false_pipeline=b.false_pipeline,
        causes=dict(collections.Counter(m.cause for m in b.misses)),
    )


def main() -> int:
    """Run every fold and print the shares found and the causes."""
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[1])
    parser.add_argument("--dataset", type=pathlib.Path, required=True)
    parser.add_argument("--ingested", type=pathlib.Path, required=True)
    parser.add_argument("--features", type=pathlib.Path, required=True)
    parser.add_argument("--out", type=pathlib.Path, required=True)
    parser.add_argument("--label", default="lofo")
    parser.add_argument(
        "--classifier", type=pathlib.Path, default=REPO / "models/doc-classifier"
    )
    parser.add_argument("--mtax", required=True, help="command that runs mtax")
    parser.add_argument("--family", action="append", default=None)
    parser.add_argument("--skip-extractor", action="store_true")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    results = [fold(args, f) for f in args.family or statement_families(args.dataset)]
    total = collections.Counter[str]()
    for r in results:
        print(
            f"{r.family:20s} pairs {r.pairs:5d}  found {100 * r.found_pipeline / max(r.pairs, 1):6.2f} %"
            f" (annotations {100 * r.found_annotation / max(r.pairs, 1):6.2f} %)"
            f"  false pairs {r.false_pipeline}"
        )
        total.update(r.causes)
    pairs = sum(r.pairs for r in results)
    found = sum(r.found_pipeline for r in results)
    print(f"{'all':20s} pairs {pairs:5d}  found {100 * found / max(pairs, 1):6.2f} %")
    for cause, n in total.most_common():
        print(f"  {cause:40s} {n}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
