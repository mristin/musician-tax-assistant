"""Read the word graphs written by ``mtax extract export`` (DESIGN.md §7.5.3)."""

from __future__ import annotations

import dataclasses
import json
import pathlib
from typing import Any

import numpy as np
import numpy.typing as npt


@dataclasses.dataclass
class GraphSplit:
    """All graphs of one split, concatenated; ``*_ptr`` give each document's range."""

    name: str
    dense: npt.NDArray[np.float32]
    word_ids: npt.NDArray[np.int64]
    shape_ids: npt.NDArray[np.int64]
    tags: npt.NDArray[np.int32]
    node_ptr: npt.NDArray[np.int64]
    edge_from: npt.NDArray[np.int64]
    edge_to: npt.NDArray[np.int64]
    edge_attr: npt.NDArray[np.float32]
    edge_entity: npt.NDArray[np.int32]
    edge_row: npt.NDArray[np.int32]
    edge_ptr: npt.NDArray[np.int64]
    documents: list[dict[str, Any]]

    @property
    def count(self) -> int:
        """Number of documents."""
        return len(self.node_ptr) - 1

    def world_of_nodes(self) -> npt.NDArray[np.int64]:
        """Return a group ID per node: the index of its document's world."""
        worlds = {
            w: i for i, w in enumerate(sorted({d["world"] for d in self.documents}))
        }
        out = np.zeros(len(self.tags), dtype=np.int64)
        for k, d in enumerate(self.documents):
            out[self.node_ptr[k] : self.node_ptr[k + 1]] = worlds[d["world"]]
        return out


def load_split(features: pathlib.Path, name: str) -> GraphSplit:
    """Load one split."""
    d = features / name

    def npy(file: str) -> Any:
        return np.load(d / file)

    return GraphSplit(
        name=name,
        dense=npy("node_dense.npy"),
        word_ids=npy("word_ids.npy"),
        shape_ids=npy("shape_ids.npy"),
        tags=npy("node_tags.npy"),
        node_ptr=npy("node_ptr.npy"),
        edge_from=npy("edge_from.npy"),
        edge_to=npy("edge_to.npy"),
        edge_attr=npy("edge_attr.npy"),
        edge_entity=npy("edge_entity.npy"),
        edge_row=npy("edge_row.npy"),
        edge_ptr=npy("edge_ptr.npy"),
        documents=[
            json.loads(line)
            for line in (d / "documents.jsonl").read_text(encoding="utf-8").splitlines()
            if line
        ],
    )


def node_subset(split: GraphSplit, keep: list[bool]) -> GraphSplit:
    """
    Select the documents of ``split`` where ``keep`` is true, node arrays only.

    Edges are dropped (empty arrays), so the result serves models over node features
    (M1), not the graph network.
    """
    if len(keep) != split.count:
        raise ValueError(f"expected {split.count} flags, got {len(keep)}")
    mask = np.zeros(len(split.tags), dtype=bool)
    sizes = []
    for k, flag in enumerate(keep):
        if flag:
            a, b = int(split.node_ptr[k]), int(split.node_ptr[k + 1])
            mask[a:b] = True
            sizes.append(b - a)
    return GraphSplit(
        name=split.name,
        dense=split.dense[mask],
        word_ids=split.word_ids[mask],
        shape_ids=split.shape_ids[mask],
        tags=split.tags[mask],
        node_ptr=np.concatenate([[0], np.cumsum(sizes, dtype=np.int64)]).astype(
            np.int64
        ),
        edge_from=np.zeros(0, dtype=np.int64),
        edge_to=np.zeros(0, dtype=np.int64),
        edge_attr=np.zeros((0, split.edge_attr.shape[1]), dtype=np.float32),
        edge_entity=np.zeros(0, dtype=np.int32),
        edge_row=np.zeros(0, dtype=np.int32),
        edge_ptr=np.zeros(len(sizes) + 1, dtype=np.int64),
        documents=[d for d, flag in zip(split.documents, keep, strict=True) if flag],
    )


def load_manifest(features: pathlib.Path) -> dict[str, Any]:
    """Load ``extraction.json``."""
    result: dict[str, Any] = json.loads(
        (features / "extraction.json").read_text(encoding="utf-8")
    )
    return result
