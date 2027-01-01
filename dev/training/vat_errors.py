r"""
Break the VAT error of ``mtax tax eval`` down by document and cause (S21).

``mtax tax eval ... --details <file.jsonl>`` writes one line per document with the
annotation draft's and the pipeline draft's view of it. The reported relative error is
Σ over archives |pipeline VAT - truth VAT| / Σ truth VAT, so errors of two documents of one
archive may cancel (for example an original left out and its copy counted instead). This
script lists the documents whose contribution differs, grouped by the first cause found:
class, direction, purpose, exclusion on one side only, position, amounts.

No model is run; it only reads the details file, so it works on any split.

Usage::

    mtax tax eval artifacts/datasets/corpus-v4 --ingested artifacts/ingested/corpus-v4 \\
        --split validation --classifier ... --extractor ... --reconciler ... \\
        --label val --details artifacts/s21/tax-val.jsonl
    .venv/bin/python dev/training/vat_errors.py artifacts/s21/tax-val.jsonl --side input
"""

from __future__ import annotations

import argparse
import collections
import dataclasses
import json
import pathlib
import sys
from typing import Any


@dataclasses.dataclass(frozen=True)
class DocumentError:
    """The VAT difference of one document, in EUR cents (pipeline - truth)."""

    world: str
    document: str
    difference: int
    cause: str
    detail: str


@dataclasses.dataclass(frozen=True)
class Breakdown:
    """The VAT error of one details file."""

    base: int
    archive_error: int
    documents: list[DocumentError]


def _vat(contribution: dict[str, Any] | None, side: str) -> int:
    if contribution is None:
        return 0
    prefix = "income" if side == "output" else "expense"
    if not str(contribution["position"]).startswith(prefix):
        return 0
    return int(contribution["vat"])


def _cause(row: dict[str, Any]) -> str:
    truth, predicted = row["truth"], row["predicted"]
    if row["truth_class"] != row["predicted_class"]:
        return f"class {row['truth_class']} -> {row['predicted_class']}"
    if row["truth_direction"] != row["predicted_direction"]:
        return f"direction {row['truth_direction']} -> {row['predicted_direction']}"
    if truth is not None and predicted is None:
        reason = str(row["predicted_excluded"] or "")
        if reason.startswith("same transaction"):
            reason = "same transaction as another document"
        return f"left out by the pipeline: {reason}"
    if predicted is not None and truth is None:
        reason = str(row["truth_excluded"] or "")
        if reason.startswith("same transaction"):
            reason = "same transaction as another document"
        return f"left out by the truth: {reason}"
    assert truth is not None and predicted is not None
    if truth["position"] != predicted["position"]:
        return "position"
    if truth["gross"] != predicted["gross"]:
        return "amounts (gross differs)"
    return "VAT split (same gross)"


def analyse(path: pathlib.Path, side: str) -> Breakdown:
    """Read a details file and attribute the VAT differences of ``side``."""
    worlds: dict[str, list[int]] = collections.defaultdict(lambda: [0, 0])
    documents: list[DocumentError] = []
    with path.open(encoding="utf-8") as stream:
        for line in stream:
            row = json.loads(line)
            truth = _vat(row["truth"], side)
            predicted = _vat(row["predicted"], side)
            worlds[row["world"]][0] += truth
            worlds[row["world"]][1] += predicted
            if truth != predicted:
                documents.append(
                    DocumentError(
                        world=row["world"],
                        document=row["document"],
                        difference=predicted - truth,
                        cause=_cause(row),
                        detail=(
                            f"{row['truth_class']}/{row['truth_purpose']} -> "
                            f"{row['predicted_class']}/{row['predicted_purpose']}"
                        ),
                    )
                )
    return Breakdown(
        base=sum(t for t, _ in worlds.values()),
        archive_error=sum(abs(p - t) for t, p in worlds.values()),
        documents=documents,
    )


def main() -> int:
    """Execute the main routine."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "details", type=pathlib.Path, help="--details file of mtax tax eval"
    )
    parser.add_argument("--side", choices=["input", "output"], default="input")
    parser.add_argument("--top", type=int, default=10, help="documents to list")
    args = parser.parse_args()

    result = analyse(args.details, args.side)
    share = 100 * result.archive_error / result.base if result.base else 0.0
    print(
        f"{args.side} VAT: base {result.base / 100:,.2f} EUR, error over archives "
        f"{result.archive_error / 100:,.2f} EUR ({share:.2f} %), "
        f"{len(result.documents)} documents differ"
    )
    by_cause: dict[str, list[DocumentError]] = collections.defaultdict(list)
    for d in result.documents:
        by_cause[d.cause].append(d)
    for cause, items in sorted(
        by_cause.items(), key=lambda kv: -sum(abs(d.difference) for d in kv[1])
    ):
        total = sum(abs(d.difference) for d in items)
        net = sum(d.difference for d in items)
        print(
            f"  {total / 100:10,.2f} EUR (net {net / 100:+10,.2f}) {len(items):4d}  {cause}"
        )
    print()
    for d in sorted(result.documents, key=lambda d: -abs(d.difference))[: args.top]:
        print(
            f"  {d.document} {d.difference / 100:+10,.2f} EUR  {d.cause}  ({d.detail})"
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())
