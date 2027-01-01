"""Read the features that ``mtax features export`` wrote (DESIGN.md §7.4.3)."""

from __future__ import annotations

import json
import pathlib
from dataclasses import dataclass
from typing import Any

import numpy as np
import numpy.typing as npt
import scipy.sparse


@dataclass(frozen=True)
class Split:
    """The features and labels of one split."""

    name: str
    text: scipy.sparse.csr_matrix
    dense: npt.NDArray[np.float32]
    labels: list[dict[str, Any]]

    def column(self, key: str) -> list[str | None]:
        """Return the label ``key`` of every document (``None`` where not applicable)."""
        return [row.get(key) for row in self.labels]


def load_split(features_dir: pathlib.Path, name: str, text_dimension: int) -> Split:
    """Load one split as a CSR matrix, a dense matrix and its label rows."""
    d = features_dir / name
    data = np.load(d / "text_data.npy")
    indices = np.load(d / "text_indices.npy")
    indptr = np.load(d / "text_indptr.npy")
    n = len(indptr) - 1
    text = scipy.sparse.csr_matrix(
        (data, indices, indptr), shape=(n, text_dimension), dtype=np.float32
    )
    dense = np.load(d / "dense.npy")
    labels = [
        json.loads(line)
        for line in (d / "labels.jsonl").read_text(encoding="utf-8").splitlines()
        if line
    ]
    assert dense.shape[0] == n == len(labels), name
    return Split(name=name, text=text, dense=dense, labels=labels)


def load_manifest(features_dir: pathlib.Path) -> dict[str, Any]:
    """Load ``features.json``."""
    result: dict[str, Any] = json.loads(
        (features_dir / "features.json").read_text(encoding="utf-8")
    )
    return result
