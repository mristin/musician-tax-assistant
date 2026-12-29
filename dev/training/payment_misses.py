r"""
Break the missed payments of ``mtax reconcile eval`` down by cause (S22).

``mtax reconcile eval ... --details <file.jsonl>`` writes one line per true payment pair
(an invoice or receipt and a printed statement line that pays it, from the annotations),
with what the reconciliation read and whether it found the pair, and one line per false
match (``kind`` ``false``). Run it once with
``--ingested`` (pipeline fields) and once without (annotation fields); this script joins
the two files and gives every pair missed with pipeline fields its first cause:

- ``evidence_class``: the invoice or receipt was not read as one;
- ``statement_class``: the statement was not read as one;
- ``line_not_read``: no extracted line has the printed line's amount (segmentation or amount);
- ``evidence_gross`` / ``evidence_date`` / ``evidence_number`` / ``evidence_names``:
  a field of the document read differently from the annotation;
- ``line_date`` / ``line_counterparty`` / ``line_reference``: a field of the line read
  differently;
- ``reconciler``: both sides read as annotated, still not matched;
- ``annotation_missed:<why>``: the pair is missed with annotation fields too, because the
  printed line is illegible (``line_illegible``), the transfer is a second one for evidence
  already matched (``second_transfer``: a refund or the refund of an overpayment), the
  evidence is in a foreign currency (``foreign_currency``) or has no amount (``no_amount``)
  and no other link was found, the dates are outside the window (``outside_window``),
  another line or evidence took the match (``line_taken``, ``evidence_taken``), or the
  pair scored below the threshold (``below_threshold``).

The pipeline recall that ``mtax reconcile eval`` reports counts only the pairs whose two
sides the pipeline took as evidence and as an aligned line; this script counts every true
pair, so its recall is lower. No model is run.

Usage::

    mtax reconcile eval artifacts/datasets/corpus-v4 --ingested ... --split validation \\
        --details artifacts/s22/val-pipe.jsonl
    mtax reconcile eval artifacts/datasets/corpus-v4 --split validation \\
        --details artifacts/s22/val-annot.jsonl
    .venv/bin/python dev/training/payment_misses.py artifacts/s22/val-pipe.jsonl \\
        artifacts/s22/val-annot.jsonl
"""

from __future__ import annotations

import argparse
import collections
import dataclasses
import json
import pathlib
import sys
import unicodedata
from typing import Any


@dataclasses.dataclass(frozen=True)
class Miss:
    """A true payment pair missed with pipeline fields."""

    evidence: str
    line: str
    statement_family: str
    evidence_family: str
    kind: str
    cause: str
    detail: str


@dataclasses.dataclass(frozen=True)
class Breakdown:
    """The causes of the misses of one pair of details files."""

    pairs: int
    found_pipeline: int
    found_annotation: int
    metric_pairs: int
    false_pipeline: int
    false_annotation: int
    misses: list[Miss]


def read_details(path: pathlib.Path) -> list[dict[str, Any]]:
    """Read the rows of a ``--details`` file."""
    with path.open(encoding="utf-8") as f:
        return [json.loads(line) for line in f if line.strip()]


def _fold(s: str | None) -> str:
    if s is None:
        return ""
    s = unicodedata.normalize("NFKD", s).casefold()
    return "".join(c for c in s if c.isalnum())


def _gross(e: dict[str, Any] | None) -> int | None:
    if e is None or e.get("gross") is None:
        return None
    return abs(int(e["gross"]["minor"]))


def _amount(s: dict[str, Any] | None) -> int | None:
    if s is None or s.get("amount") is None:
        return None
    return abs(int(s["amount"]["minor"]))


def _cause(row: dict[str, Any]) -> tuple[str, str]:
    """Give the first cause of a missed pair, and a short detail."""
    if row["evidence"] is None:
        return "evidence_class", f"read as {row['evidence_class']}"
    if row["statement_class"] != "bank_statement":
        return "statement_class", f"read as {row['statement_class']}"
    if row["line"] is None:
        return (
            "line_not_read",
            f"{row['statement_lines_read']} of {row['statement_lines_printed']} lines read",
        )
    e, te = row["evidence"], row["truth_evidence_fields"]
    s, ts = row["line"], row["truth_line"]
    if _gross(e) != _gross(te):
        return "evidence_gross", f"{_gross(e)} for {_gross(te)}"
    if e.get("date") != te.get("date"):
        return "evidence_date", f"{e.get('date')} for {te.get('date')}"
    if s.get("date") != ts.get("date"):
        return "line_date", f"{s.get('date')} for {ts.get('date')}"
    if _fold(e.get("number")) != _fold(te.get("number")) and _fold(
        te.get("number")
    ) in _fold(ts.get("reference")):
        return "evidence_number", f"{e.get('number')} for {te.get('number')}"
    if _fold(s.get("reference")) != _fold(ts.get("reference")):
        return "line_reference", f"{s.get('reference')!r} for {ts.get('reference')!r}"
    if _fold(s.get("counterparty")) != _fold(ts.get("counterparty")):
        return (
            "line_counterparty",
            f"{s.get('counterparty')!r} for {ts.get('counterparty')!r}",
        )
    if _fold(e.get("issuer_name")) != _fold(te.get("issuer_name")) or _fold(
        e.get("recipient_name")
    ) != _fold(te.get("recipient_name")):
        return (
            "evidence_names",
            (
                f"{e.get('issuer_name')!r}/{e.get('recipient_name')!r}"
                f" for {te.get('issuer_name')!r}/{te.get('recipient_name')!r}"
            ),
        )
    return "reconciler", f"levels {row['levels']} score {row['score']}"


def _annotation_cause(row: dict[str, Any]) -> str:
    """Why a pair is missed even with annotation fields."""
    levels = row["levels"]
    line = row["truth_line"]
    if levels is None:
        return (
            "line_illegible"
            if line is None or line.get("amount") is None
            else "no_line"
        )
    if row.get("event") in ("refund", "overpayment") and row["evidence_matched_lines"]:
        return "second_transfer"
    if not row["candidate"]:
        if levels[0] == "currency":
            return "foreign_currency"
        if levels[0] == "na":
            return "no_amount"
        if levels[1] in ("before", "later"):
            return "outside_window"
        return "not_candidate"
    if row["line_matched_evidence"]:
        return "line_taken"
    if row["evidence_matched_lines"]:
        return "evidence_taken"
    if row["score"] is not None and row["score"] < 0:
        return "below_threshold"
    return "subset_or_assignment"


def breakdown(
    pipe: list[dict[str, Any]],
    annot: list[dict[str, Any]],
    statement_family: str | None = None,
) -> Breakdown:
    """Join the two details files and give each missed pair its cause."""
    if statement_family is not None:
        pipe = [r for r in pipe if r["statement_family"] == statement_family]
        annot = [r for r in annot if r["statement_family"] == statement_family]
    false_pipe = sum(r["kind"] == "false" for r in pipe)
    false_annot = sum(r["kind"] == "false" for r in annot)
    pipe = [r for r in pipe if r["kind"] != "false"]
    annot = [r for r in annot if r["kind"] != "false"]
    by_key = {(r["evidence_id"], r["line_key"]): r for r in annot}
    misses = []
    metric = 0
    for r in pipe:
        if r["evidence"] is not None and r["line"] is not None:
            metric += 1
        if r["found"]:
            continue
        a = by_key.get((r["evidence_id"], r["line_key"]))
        cause, detail = _cause(r)
        if a is not None and not a["found"]:
            cause = f"annotation_missed:{_annotation_cause(a)}"
            detail = f"levels {a['levels']} score {a['score']}"
        misses.append(
            Miss(
                evidence=r["evidence_id"],
                line=r["line_key"],
                statement_family=r["statement_family"],
                evidence_family=r["evidence_family"],
                kind=r["kind"],
                cause=cause,
                detail=detail,
            )
        )
    return Breakdown(
        pairs=len(pipe),
        found_pipeline=sum(r["found"] for r in pipe),
        found_annotation=sum(r["found"] for r in annot),
        metric_pairs=metric,
        false_pipeline=false_pipe,
        false_annotation=false_annot,
        misses=misses,
    )


def main(argv: list[str]) -> int:
    """Print the breakdown of the missed pairs."""
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[1])
    parser.add_argument("pipeline", type=pathlib.Path)
    parser.add_argument("annotation", type=pathlib.Path)
    parser.add_argument("--list", action="store_true", help="list every miss")
    parser.add_argument("--cause", help="list only misses of this cause")
    parser.add_argument(
        "--statement-family", help="only pairs whose line is on this statement family"
    )
    args = parser.parse_args(argv)
    b = breakdown(
        read_details(args.pipeline),
        read_details(args.annotation),
        args.statement_family,
    )
    print(
        f"true pairs {b.pairs}: found with pipeline fields {b.found_pipeline}"
        f" ({100 * b.found_pipeline / max(b.pairs, 1):.2f} %), with annotation fields"
        f" {b.found_annotation} ({100 * b.found_annotation / max(b.pairs, 1):.2f} %);"
        f" pairs in the reported pipeline metric {b.metric_pairs};"
        f" false matched pairs {b.false_pipeline} (pipeline), {b.false_annotation}"
        " (annotations)"
    )
    causes = collections.Counter(m.cause for m in b.misses)
    print("\n| Cause | Pairs | Statement families | Kinds |\n|---|---:|---|---|")
    for cause, n in causes.most_common():
        fams = collections.Counter(
            m.statement_family for m in b.misses if m.cause == cause
        )
        kinds = collections.Counter(m.kind for m in b.misses if m.cause == cause)
        print(
            f"| {cause} | {n} | {', '.join(f'{k} {v}' for k, v in fams.most_common())}"
            f" | {', '.join(f'{k} {v}' for k, v in kinds.most_common())} |"
        )
    if args.list or args.cause:
        print()
        for m in sorted(b.misses, key=lambda m: (m.cause, m.statement_family)):
            if args.cause is None or m.cause == args.cause:
                print(
                    f"{m.cause:28} {m.statement_family:18} {m.evidence_family:20}"
                    f" {m.kind:8} {m.evidence} {m.line} {m.detail}"
                )
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
