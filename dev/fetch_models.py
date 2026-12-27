#!/usr/bin/env python3
"""
Download third-party OCR models with pinned SHA-256 hashes (DESIGN.md §2, §7.3.6).

The application never downloads anything. Models are fetched only by this explicit
developer script; every file is checked against its pinned hash before it is moved into
place. A file that is already present with the right hash is left alone.

Sources: the RapidOCR project's model repository on ModelScope, which hosts ONNX
conversions of the official PaddleOCR weights (Apache-2.0), and, for the Tesseract
reference benchmark only, tessdata_best (Apache-2.0) pinned to a commit. Shipped models go
to ``models/`` (Git LFS); benchmark-only data goes to ``artifacts/`` (git-ignored).
"""

import argparse
import hashlib
import pathlib
import sys
import tempfile
import urllib.request
from typing import Dict, List, NamedTuple

RAPIDOCR = "https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/master/"
TESSDATA_BEST = (
    "https://github.com/tesseract-ocr/tessdata_best/raw/"
    "e12c65a915945e4c28e237a9b52bc4a8f39a0cec/"
)


class Asset(NamedTuple):
    """A file to download: its URL, its path relative to the repository, its hash."""

    url: str
    target: str
    sha256: str


#: Model sets by name.
SETS: Dict[str, List[Asset]] = {
    "ppocr-v5-latin": [
        Asset(
            RAPIDOCR + "onnx/PP-OCRv5/det/ch_PP-OCRv5_det_mobile.onnx",
            "models/ppocr-v5-latin/det.onnx",
            "4d97c44a20d30a81aad087d6a396b08f786c4635742afc391f6621f5c6ae78ae",
        ),
        Asset(
            RAPIDOCR + "onnx/PP-OCRv5/rec/latin_PP-OCRv5_rec_mobile.onnx",
            "models/ppocr-v5-latin/rec.onnx",
            "b20bd37c168a570f583afbc8cd7925603890efbcdc000a59e22c269d160b5f5a",
        ),
        Asset(
            RAPIDOCR
            + "paddle/PP-OCRv5/rec/latin_PP-OCRv5_rec_mobile/ppocrv5_latin_dict.txt",
            "models/ppocr-v5-latin/dict.txt",
            "3c0a8a79b612653c25f765271714f71281e4e955962c153e272b7b8c1d2b13ff",
        ),
    ],
    "ppocr-v6-small": [
        Asset(
            RAPIDOCR + "onnx/PP-OCRv6/det/PP-OCRv6_det_small.onnx",
            "artifacts/models/ppocr-v6-small/det.onnx",
            "090f04abcd9d9a7498bc4ebf677e4cb9bdce1fe4197ddb7e529f1ef44e1ff94f",
        ),
        Asset(
            RAPIDOCR + "onnx/PP-OCRv6/rec/PP-OCRv6_rec_small.onnx",
            "artifacts/models/ppocr-v6-small/rec.onnx",
            "6f327246b50388f3c176ae304bd95767ea6dc0c9ae92153ef8cbe210b3c14884",
        ),
        Asset(
            RAPIDOCR + "paddle/PP-OCRv6/rec/PP-OCRv6_rec_small/ppocrv6_dict.txt",
            "artifacts/models/ppocr-v6-small/dict.txt",
            "b5f2bfe2bdd9448429e3e82b51c789775d9b42f2403d082b00662eb77e401c5d",
        ),
    ],
    "tessdata-best": [
        Asset(
            TESSDATA_BEST + "deu.traineddata",
            "artifacts/tessdata/deu.traineddata",
            "8407331d6aa0229dc927685c01a7938fc5a641d1a9524f74838cdac599f0d06e",
        ),
        Asset(
            TESSDATA_BEST + "eng.traineddata",
            "artifacts/tessdata/eng.traineddata",
            "8280aed0782fe27257a68ea10fe7ef324ca0f8d85bd2fd145d1c2b560bcb66ba",
        ),
    ],
}


def sha256_of(path: pathlib.Path) -> str:
    """Compute the SHA-256 of a file."""
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def fetch(asset: Asset, repo_root: pathlib.Path) -> None:
    """Download one asset unless it is already present; verify its hash."""
    target = repo_root / asset.target
    if target.exists() and sha256_of(target) == asset.sha256:
        print(f"ok       {asset.target}")
        return

    target.parent.mkdir(parents=True, exist_ok=True)
    request = urllib.request.Request(
        asset.url, headers={"User-Agent": "fetch-models/1"}
    )
    with tempfile.NamedTemporaryFile(dir=target.parent, delete=False) as tmp:
        tmp_path = pathlib.Path(tmp.name)
        with urllib.request.urlopen(request, timeout=120) as response:
            for chunk in iter(lambda: response.read(1 << 20), b""):
                tmp.write(chunk)

    actual = sha256_of(tmp_path)
    if actual != asset.sha256:
        tmp_path.unlink()
        raise RuntimeError(
            f"{asset.target}: SHA-256 {actual} does not match the pinned {asset.sha256}"
        )

    tmp_path.chmod(0o644)
    tmp_path.replace(target)
    print(f"fetched  {asset.target}")


def main() -> int:
    """Execute the main routine."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "sets",
        nargs="*",
        default=["ppocr-v5-latin"],
        help=f"model sets to fetch (default: ppocr-v5-latin; known: {', '.join(SETS)})",
    )
    args = parser.parse_args()

    repo_root = pathlib.Path(__file__).resolve().parent.parent
    for name in args.sets:
        if name not in SETS:
            print(f"Unknown model set: {name}", file=sys.stderr)
            return 2
        for asset in SETS[name]:
            fetch(asset, repo_root)
    return 0


if __name__ == "__main__":
    sys.exit(main())
