#!/usr/bin/env python3
r"""
Run Tesseract on page images exported by ``mtax ingest pages`` (DESIGN.md §7.3.6).

Tesseract is only a reference for the OCR benchmark: it needs a subprocess, which the
shipped code in ``src/`` may not start. This script writes one prediction file per
document in the format ``mtax ingest eval --predictions`` reads::

    {"document_id": ..., "engine": ..., "pages": [{"page": 1, "words": [
        {"text": ..., "box": {"x0": ..., "y0": ..., "x1": ..., "y1": ...},
         "confidence": ...}]}]}

Boxes are normalized to the page (origin top-left), as in the annotations. Example::

    python3 dev/fetch_models.py tessdata-best
    mtax ingest pages artifacts/datasets/corpus-v1 --split test_iid --out /tmp/pages
    python3 dev/ocr_benchmark/run_tesseract.py /tmp/pages /tmp/pred-tesseract \\
        --tessdata artifacts/tessdata
    mtax ingest eval artifacts/datasets/corpus-v1 --split test_iid \\
        --predictions /tmp/pred-tesseract --engine tesseract
"""

import argparse
import collections
import concurrent.futures
import csv
import io
import json
import os
import pathlib
import subprocess
import sys
from typing import Any, Dict, List, Tuple


def recognize(
    image: pathlib.Path,
    width: int,
    height: int,
    dpi: float,
    tesseract: Tuple[str, str],
) -> List[Dict[str, Any]]:
    """
    Run Tesseract on one image and return its words with normalized boxes.

    ``tesseract`` is (tessdata directory, languages).
    """
    tessdata, languages = tesseract
    env = dict(os.environ)
    # One thread per process: pages run in parallel instead.
    env["OMP_THREAD_LIMIT"] = "1"
    result = subprocess.run(
        [
            "tesseract",
            str(image),
            "stdout",
            "--tessdata-dir",
            tessdata,
            "-l",
            languages,
            "--psm",
            "3",
            "--dpi",
            str(round(dpi)),
            # Not the "tsv" config file: --tessdata-dir has no configs/ directory.
            "-c",
            "tessedit_create_tsv=1",
        ],
        check=True,
        capture_output=True,
        env=env,
    )
    stderr = result.stderr.decode("utf-8", errors="replace")
    # Leptonica prints harmless "Error in ..." lines; only a missing config or language
    # file means the output is wrong (an empty TSV that would score as 100 % CER).
    if "read_params_file" in stderr or "Failed loading language" in stderr:
        raise RuntimeError(f"{image}: tesseract reported: {stderr.strip()}")

    words: List[Dict[str, Any]] = []
    reader = csv.DictReader(
        io.StringIO(result.stdout.decode("utf-8")),
        delimiter="\t",
        quoting=csv.QUOTE_NONE,
    )
    for row in reader:
        text = (row.get("text") or "").strip()
        if row.get("level") != "5" or not text:
            continue
        confidence = float(row["conf"])
        if confidence < 0:
            continue
        left, top = int(row["left"]), int(row["top"])
        right, bottom = left + int(row["width"]), top + int(row["height"])
        words.append(
            {
                "text": text,
                "box": {
                    "x0": round(left / width, 6),
                    "y0": round(top / height, 6),
                    "x1": round(right / width, 6),
                    "y1": round(bottom / height, 6),
                },
                "confidence": round(confidence / 100, 4),
            }
        )
    return words


def main() -> int:
    """Execute the main routine."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pages", help="directory written by mtax ingest pages")
    parser.add_argument("out", help="directory for the prediction files")
    parser.add_argument("--tessdata", default="artifacts/tessdata")
    parser.add_argument("--languages", default="deu+eng")
    parser.add_argument("--jobs", type=int, default=os.cpu_count() or 1)
    args = parser.parse_args()

    pages_dir = pathlib.Path(args.pages)
    out_dir = pathlib.Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    rows = [
        json.loads(line)
        for line in (pages_dir / "index.jsonl").read_text(encoding="utf-8").splitlines()
        if line
    ]

    results: Dict[str, List[Tuple[int, List[Dict[str, Any]]]]] = (
        collections.defaultdict(list)
    )
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.jobs) as pool:
        futures = {
            pool.submit(
                recognize,
                pages_dir / row["file"],
                row["width_px"],
                row["height_px"],
                row["dpi"],
                (args.tessdata, args.languages),
            ): row
            for row in rows
        }
        for done, future in enumerate(concurrent.futures.as_completed(futures), 1):
            row = futures[future]
            results[row["document_id"]].append((row["page"], future.result()))
            print(f"\r{done}/{len(rows)} pages", end="", file=sys.stderr)
    print(file=sys.stderr)

    for document_id, pages in results.items():
        prediction = {
            "document_id": document_id,
            "engine": "tesseract-" + args.languages,
            "pages": [{"page": page, "words": words} for page, words in sorted(pages)],
        }
        (out_dir / f"{document_id}.json").write_text(
            json.dumps(prediction, ensure_ascii=False) + "\n", encoding="utf-8"
        )
    print(f"{len(rows)} pages of {len(results)} documents -> {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
