r"""
Train the field extractor (DESIGN.md §7.5) on word graphs exported by C#.

M1 (``--model lightgbm``): LightGBM over the node features (own and neighbours'),
early stopping on ``validation``, exported to ONNX with ``onnxmltools``.
M2 (``--model graph``): word and shape embeddings plus the node features, three
attention message-passing layers over the edges (plain ``index_add``), a node head (tag)
and an edge head (same entity, same row); PyTorch, exported to ONNX (opset 17). The epoch
with the best tag F1 on ``validation`` is kept.

The model is accepted only after ``mtax extract check`` reproduces the outputs in C#
(§7.1, equivalence test). Which model ships is decided by ``mtax extract eval`` on
``validation`` (§7.5.4).

Usage::

    mtax extract export artifacts/datasets/corpus-v1 --ingested artifacts/ingested/corpus-v1 \\
        --out artifacts/features/extraction-v1
    .venv/bin/python dev/training/train_extractor.py --model lightgbm \\
        --features artifacts/features/extraction-v1 --out artifacts/models/extractor-m1
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import pathlib
import shutil
import subprocess
import sys
import time
from typing import Any

import lightgbm
import numpy as np
import numpy.typing as npt
import onnxmltools
import onnxruntime
import torch
from onnxmltools.convert.common.data_types import FloatTensorType

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import graphs
from train_classifier import git_commit

REPO = pathlib.Path(__file__).resolve().parents[2]
SEED = 20261227


def tag_f1(truth: npt.NDArray[Any], pred: npt.NDArray[Any]) -> float:
    """Micro F1 over words whose true or predicted tag is not O."""
    tp = int(((truth == pred) & (truth != 0)).sum())
    fp = int(((pred != 0) & (truth != pred)).sum())
    fn = int(((truth != 0) & (truth != pred)).sum())
    return 0.0 if tp == 0 else 2 * tp / (2 * tp + fp + fn)


# ---------------------------------------------------------------- M1: LightGBM


def train_lightgbm(
    train: graphs.GraphSplit, validation: graphs.GraphSplit, out: pathlib.Path
) -> tuple[str, list[int], dict[str, Any], npt.NDArray[np.float32], None]:
    """Fit the tagger; return the ONNX file, output tags, report and expected outputs."""
    present = sorted({int(t) for t in np.unique(train.tags)})
    compact = {t: i for i, t in enumerate(present)}
    y = np.array([compact[int(t)] for t in train.tags])
    vmask = np.isin(validation.tags, present)
    vy = np.array([compact[int(t)] for t in validation.tags[vmask]])
    model = lightgbm.LGBMClassifier(
        objective="multiclass",
        n_estimators=600,
        learning_rate=0.05,
        num_leaves=31,
        min_child_samples=20,
        # Without these, multiclass boosting diverged after ~16 trees (validation tag F1
        # 0.96 → 0.15): leaves of rare tags have near-zero hessians.
        min_child_weight=1.0,
        reg_lambda=1.0,
        max_delta_step=2.0,
        colsample_bytree=0.8,
        random_state=SEED,
        deterministic=True,
        force_row_wise=True,
        n_jobs=8,
        verbose=-1,
    )
    model.fit(
        train.dense,
        y,
        eval_set=[(validation.dense[vmask], vy)],
        callbacks=[lightgbm.early_stopping(30, verbose=False)],
    )
    proba = np.asarray(model.predict_proba(validation.dense), dtype=np.float64)
    pred = np.array(present)[proba.argmax(axis=1)]
    f1 = tag_f1(validation.tags, pred)
    print(f"M1: {model.best_iteration_} trees, validation tag F1 {f1:.5f}")
    onnx_model = onnxmltools.convert_lightgbm(
        model.booster_,
        initial_types=[("input", FloatTensorType([None, train.dense.shape[1]]))],
        zipmap=False,
        target_opset=15,
    )
    file = "model.onnx"
    (out / file).write_bytes(onnx_model.SerializeToString())
    session = onnxruntime.InferenceSession(
        str(out / file), providers=["CPUExecutionProvider"]
    )
    onnx_proba = session.run(None, {"input": validation.dense})[-1]
    worst = float(np.abs(onnx_proba - proba).max())
    assert worst < 1e-4, f"ONNX export differs from LightGBM by {worst}"
    report = {
        "trees": int(model.best_iteration_),
        "validation_tag_f1": round(f1, 5),
        "params": {
            "learning_rate": 0.05,
            "num_leaves": 31,
            "min_child_samples": 20,
            "min_child_weight": 1.0,
            "reg_lambda": 1.0,
            "max_delta_step": 2.0,
            "colsample_bytree": 0.8,
            "early_stopping": 30,
        },
    }
    return file, present, report, onnx_proba.astype(np.float32), None


# ---------------------------------------------------------------- M2: graph network


class AttentionLayer(torch.nn.Module):  # type: ignore[misc, unused-ignore]
    """
    Multi-head attention over incoming edges, written with ``index_add`` (§7.1).

    The ONNX exporter turns ``index_add`` with repeated indices into a ScatterND that
    does not accumulate; for export, ``dense_aggregation`` sums with a one-hot incidence
    matrix instead (same weights, same result).
    """

    def __init__(self, hidden: int, heads: int) -> None:
        """Create the projections for ``heads`` heads of width ``hidden / heads``."""
        super().__init__()
        self.dense_aggregation = False
        self.heads = heads
        self.dim = hidden // heads
        self.q = torch.nn.Linear(hidden, hidden)
        self.k = torch.nn.Linear(hidden, hidden)
        self.v = torch.nn.Linear(hidden, hidden)
        self.ke = torch.nn.Linear(hidden, hidden)
        self.ve = torch.nn.Linear(hidden, hidden)
        self.ff = torch.nn.Sequential(
            torch.nn.Linear(2 * hidden, hidden),
            torch.nn.ReLU(),
            torch.nn.Linear(hidden, hidden),
        )
        self.norm = torch.nn.LayerNorm(hidden)

    def forward(
        self, h: torch.Tensor, e: torch.Tensor, src: torch.Tensor, dst: torch.Tensor
    ) -> torch.Tensor:
        """One round of message passing."""
        heads, dim = self.heads, self.dim
        q = self.q(h)[dst].reshape(-1, heads, dim)
        k = (self.k(h)[src] + self.ke(e)).reshape(-1, heads, dim)
        v = (self.v(h)[src] + self.ve(e)).reshape(-1, heads, dim)
        score = torch.clamp((q * k).sum(-1) / math.sqrt(dim), -30.0, 30.0)
        w = torch.exp(score)
        if self.dense_aggregation:
            nodes = torch.arange(h.shape[0], dtype=dst.dtype).unsqueeze(1)
            incidence = (dst.unsqueeze(0) == nodes).to(h.dtype)
            denom = incidence @ w
        else:
            denom = torch.zeros_like(h[:, :heads]).index_add(0, dst, w)
        alpha = w / (denom[dst] + 1e-9)
        msg = (alpha.unsqueeze(-1) * v).reshape(-1, heads * dim)
        if self.dense_aggregation:
            agg = incidence @ msg
        else:
            agg = torch.zeros_like(h).index_add(0, dst, msg)
        out: torch.Tensor = self.norm(h + self.ff(torch.cat([h, agg], dim=-1)))
        return out


class GraphNet(torch.nn.Module):  # type: ignore[misc, unused-ignore]
    """Node and edge heads over attention message passing (DESIGN.md §7.5.4)."""

    def __init__(  # noqa: PLR0913, PLR0917 (model dimensions)
        self,
        dense_dim: int,
        edge_dim: int,
        words: int,
        shapes: int,
        tags: int,
        mean: npt.NDArray[np.float32],
        std: npt.NDArray[np.float32],
        hidden: int = 96,
        heads: int = 4,
        layers: int = 3,
    ) -> None:
        """Create the embeddings, ``layers`` attention layers and the two heads."""
        super().__init__()
        self.register_buffer("mean", torch.tensor(mean))
        self.register_buffer("std", torch.tensor(std))
        self.inp = torch.nn.Linear(dense_dim, hidden)
        self.word = torch.nn.Embedding(words, hidden)
        self.shape = torch.nn.Embedding(shapes, hidden)
        self.edge_inp = torch.nn.Linear(edge_dim, hidden)
        self.layers = torch.nn.ModuleList(
            [AttentionLayer(hidden, heads) for _ in range(layers)]
        )
        self.node_head = torch.nn.Sequential(
            torch.nn.Linear(hidden, hidden),
            torch.nn.ReLU(),
            torch.nn.Linear(hidden, tags),
        )
        self.edge_head = torch.nn.Sequential(
            torch.nn.Linear(3 * hidden, hidden),
            torch.nn.ReLU(),
            torch.nn.Linear(hidden, 2),
        )

    def logits(
        self,
        node_dense: torch.Tensor,
        word_ids: torch.Tensor,
        shape_ids: torch.Tensor,
        edge_index: torch.Tensor,
        edge_attr: torch.Tensor,
    ) -> tuple[torch.Tensor, torch.Tensor]:
        """Node logits [N, tags] and edge logits [E, 2]."""
        mean: torch.Tensor = self.mean  # type: ignore[assignment, unused-ignore]
        std: torch.Tensor = self.std  # type: ignore[assignment, unused-ignore]
        x = (node_dense - mean) / std
        h = torch.relu(self.inp(x) + self.word(word_ids) + self.shape(shape_ids))
        e = torch.relu(self.edge_inp(edge_attr))
        src, dst = edge_index[0], edge_index[1]
        for layer in self.layers:
            h = layer(h, e, src, dst)
        return self.node_head(h), self.edge_head(torch.cat([h[src], h[dst], e], dim=-1))

    def forward(
        self,
        node_dense: torch.Tensor,
        word_ids: torch.Tensor,
        shape_ids: torch.Tensor,
        edge_index: torch.Tensor,
        edge_attr: torch.Tensor,
    ) -> tuple[torch.Tensor, torch.Tensor]:
        """Node probabilities and edge probabilities (same entity, same row)."""
        n, e = self.logits(node_dense, word_ids, shape_ids, edge_index, edge_attr)
        return torch.softmax(n, dim=-1), torch.sigmoid(e)


def batch(split: graphs.GraphSplit, docs: list[int]) -> dict[str, torch.Tensor]:
    """Concatenate the graphs of some documents into one disconnected graph."""
    nodes: list[npt.NDArray[np.int64]] = []
    edges: list[npt.NDArray[np.int64]] = []
    src: list[npt.NDArray[np.int64]] = []
    dst: list[npt.NDArray[np.int64]] = []
    offset = 0
    for d in docs:
        n0, n1 = int(split.node_ptr[d]), int(split.node_ptr[d + 1])
        e0, e1 = int(split.edge_ptr[d]), int(split.edge_ptr[d + 1])
        nodes.append(np.arange(n0, n1))
        edges.append(np.arange(e0, e1))
        src.append(split.edge_from[e0:e1] + offset)
        dst.append(split.edge_to[e0:e1] + offset)
        offset += n1 - n0
    ni = np.concatenate(nodes)
    ei = np.concatenate(edges)
    return {
        "node_dense": torch.from_numpy(split.dense[ni]),
        "word_ids": torch.from_numpy(split.word_ids[ni]),
        "shape_ids": torch.from_numpy(split.shape_ids[ni]),
        "edge_index": torch.from_numpy(
            np.stack([np.concatenate(src), np.concatenate(dst)])
        ),
        "edge_attr": torch.from_numpy(split.edge_attr[ei]),
        "tags": torch.from_numpy(split.tags[ni].astype(np.int64)),
        "entity": torch.from_numpy(split.edge_entity[ei].astype(np.float32)),
        "row": torch.from_numpy(split.edge_row[ei].astype(np.float32)),
    }


INPUTS = ["node_dense", "word_ids", "shape_ids", "edge_index", "edge_attr"]


def predict(
    model: GraphNet, split: graphs.GraphSplit
) -> tuple[npt.NDArray[Any], npt.NDArray[Any]]:
    """Node and edge probabilities, document by document (as in C#)."""
    model.eval()
    nodes: list[npt.NDArray[Any]] = []
    edges: list[npt.NDArray[Any]] = []
    with torch.no_grad():
        for d in range(split.count):
            if split.node_ptr[d + 1] == split.node_ptr[d]:
                continue
            b = batch(split, [d])
            n, e = model(*(b[k] for k in INPUTS))
            nodes.append(n.numpy())
            edges.append(e.numpy())
    return np.concatenate(nodes), np.concatenate(edges)


def train_graph(
    train: graphs.GraphSplit,
    validation: graphs.GraphSplit,
    manifest: dict[str, Any],
    out: pathlib.Path,
    epochs: int,
) -> tuple[
    str, list[int], dict[str, Any], npt.NDArray[np.float32], npt.NDArray[np.float32]
]:
    """Fit the graph network; return the ONNX file, output tags, report and expected outputs."""
    torch.manual_seed(SEED)
    torch.use_deterministic_algorithms(True)
    torch.set_num_threads(8)
    tags = len(manifest["tags"])
    mean = train.dense.mean(axis=0).astype(np.float32)
    std = (train.dense.std(axis=0) + 1e-3).astype(np.float32)
    model = GraphNet(
        train.dense.shape[1],
        train.edge_attr.shape[1],
        manifest["word_vocabulary"] + 2,
        manifest["shape_vocabulary"] + 2,
        tags,
        mean,
        std,
    )
    optimizer = torch.optim.AdamW(model.parameters(), lr=2e-3, weight_decay=1e-4)
    rng = np.random.default_rng(SEED)
    docs = [d for d in range(train.count) if train.node_ptr[d + 1] > train.node_ptr[d]]
    best_f1, best_state, best_epoch, patience = -1.0, None, 0, 0
    history = []
    for epoch in range(1, epochs + 1):
        model.train()
        start = time.time()
        order = rng.permutation(len(docs))
        total = 0.0
        for i in range(0, len(order), 16):
            b = batch(train, [docs[j] for j in order[i : i + 16]])
            node_logits, edge_logits = model.logits(*(b[k] for k in INPUTS))
            loss = (
                torch.nn.functional.cross_entropy(node_logits, b["tags"])
                + 0.5
                * torch.nn.functional.binary_cross_entropy_with_logits(
                    edge_logits[:, 0], b["entity"]
                )
                + 0.5
                * torch.nn.functional.binary_cross_entropy_with_logits(
                    edge_logits[:, 1], b["row"]
                )
            )
            optimizer.zero_grad()
            loss.backward()  # type: ignore[no-untyped-call, unused-ignore]
            torch.nn.utils.clip_grad_norm_(model.parameters(), 1.0)
            optimizer.step()
            total += float(loss)
        nodes, _ = predict(model, validation)
        f1 = tag_f1(validation.tags, nodes.argmax(axis=1))
        history.append(
            {"epoch": epoch, "loss": round(total, 3), "validation_tag_f1": round(f1, 5)}
        )
        print(
            f"epoch {epoch}: loss {total:.2f}, validation tag F1 {f1:.5f} ({time.time() - start:.0f} s)",
            flush=True,
        )
        if f1 > best_f1:
            best_f1, best_epoch, patience = f1, epoch, 0
            best_state = {k: v.clone() for k, v in model.state_dict().items()}
        else:
            patience += 1
            if patience >= 8:
                break
    assert best_state is not None
    torch.save(
        {"state": best_state, "epoch": best_epoch, "f1": best_f1}, out / "state.pt"
    )
    model.load_state_dict(best_state)
    model.eval()
    sparse_nodes, sparse_edges = predict(model, validation)
    for layer in model.layers:
        assert isinstance(layer, AttentionLayer)
        layer.dense_aggregation = True
    file = "model.onnx"
    example = batch(validation, [0, 1])
    torch.onnx.export(
        model,
        tuple(example[k] for k in INPUTS),
        str(out / file),
        input_names=INPUTS,
        output_names=["node_probs", "edge_probs"],
        dynamic_axes={
            "node_dense": {0: "nodes"},
            "word_ids": {0: "nodes"},
            "shape_ids": {0: "nodes"},
            "edge_index": {1: "edges"},
            "edge_attr": {0: "edges"},
            "node_probs": {0: "nodes"},
            "edge_probs": {0: "edges"},
        },
        opset_version=17,
        dynamo=False,
    )
    nodes, edges = predict(model, validation)
    dense_diff = max(
        float(np.abs(nodes - sparse_nodes).max()),
        float(np.abs(edges - sparse_edges).max()),
    )
    assert (
        dense_diff < 1e-4
    ), f"dense aggregation differs from index_add by {dense_diff}"
    session = onnxruntime.InferenceSession(
        str(out / file), providers=["CPUExecutionProvider"]
    )
    onnx_nodes: list[npt.NDArray[Any]] = []
    onnx_edges: list[npt.NDArray[Any]] = []
    for d in range(validation.count):
        if validation.node_ptr[d + 1] == validation.node_ptr[d]:
            continue
        b = batch(validation, [d])
        n, e = session.run(None, {k: b[k].numpy() for k in INPUTS})
        onnx_nodes.append(n)
        onnx_edges.append(e)
    on, oe = np.concatenate(onnx_nodes), np.concatenate(onnx_edges)
    worst = max(float(np.abs(on - nodes).max()), float(np.abs(oe - edges).max()))
    assert worst < 1e-4, f"ONNX export differs from PyTorch by {worst}"
    report = {
        "best_epoch": best_epoch,
        "validation_tag_f1": round(best_f1, 5),
        "history": history,
        "params": {
            "hidden": 96,
            "heads": 4,
            "layers": 3,
            "lr": 2e-3,
            "batch_documents": 16,
        },
    }
    return file, list(range(tags)), report, on.astype(np.float32), oe.astype(np.float32)


# ---------------------------------------------------------------- main


def main() -> int:
    """Train, export, check equivalence in C#."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--features", type=pathlib.Path, required=True)
    parser.add_argument("--out", type=pathlib.Path, required=True)
    parser.add_argument("--model", choices=["lightgbm", "graph"], required=True)
    parser.add_argument("--epochs", type=int, default=40)
    parser.add_argument(
        "--exclude-family",
        action="append",
        default=[],
        help=(
            "leave the train documents of this layout family out (repeatable; M1 only,"
            " needs --dataset); for leave-family-out checks, never for a shipped model"
        ),
    )
    parser.add_argument(
        "--dataset",
        type=pathlib.Path,
        default=None,
        help="the dataset of the features (for --exclude-family)",
    )
    parser.add_argument(
        "--mtax",
        default=None,
        help="command that runs mtax (default: dotnet run --project src/MusicianTax.Cli -c Release --)",
    )
    args = parser.parse_args()
    manifest = graphs.load_manifest(args.features)
    train = graphs.load_split(args.features, "train")
    validation = graphs.load_split(args.features, "validation")
    if args.exclude_family:
        if args.model != "lightgbm" or args.dataset is None:
            parser.error("--exclude-family needs --model lightgbm and --dataset")
        family = {}
        for line in (
            (args.dataset / "documents.jsonl").read_text(encoding="utf-8").splitlines()
        ):
            if line:
                d = json.loads(line)
                family[d["id"]] = d["family"]
        excluded = set(args.exclude_family)
        train = graphs.node_subset(
            train,
            [family[d["document_id"]] not in excluded for d in train.documents],
        )
        print(f"train without {sorted(excluded)}: {train.count} documents", flush=True)
    if args.out.exists():
        shutil.rmtree(args.out)
    args.out.mkdir(parents=True)
    expected_edges: npt.NDArray[np.float32] | None
    if args.model == "lightgbm":
        onnx_file, output_tags, report, expected, expected_edges = train_lightgbm(
            train, validation, args.out
        )
        kind = "lightgbm_tagger"
    else:
        onnx_file, output_tags, report, expected, expected_edges = train_graph(
            train, validation, manifest, args.out, args.epochs
        )
        kind = "graph_network"
    shutil.copyfile(args.features / "vocabulary.json", args.out / "vocabulary.json")
    onnx_sha = hashlib.sha256((args.out / onnx_file).read_bytes()).hexdigest()
    model_json = {
        "model_version": ("m1-" if kind == "lightgbm_tagger" else "m2-")
        + onnx_sha[:12],
        "kind": kind,
        "dataset": manifest["dataset"],
        "tags": manifest["tags"],
        "output_tags": output_tags,
        "node_names": manifest["node_names"],
        "edge_names": manifest["edge_names"],
        "vocabulary": "vocabulary.json",
        "vocabulary_hash": manifest["vocabulary_hash"],
        "onnx": onnx_file,
        "onnx_sha256": onnx_sha,
        "applicable": manifest["applicable"],
        "training": {
            "documents": {"train": train.count, "validation": validation.count},
            "words": {"train": len(train.tags), "validation": len(validation.tags)},
            "classifier": manifest["classifier_version"],
            **(
                {"excluded_families": sorted(args.exclude_family)}
                if args.exclude_family
                else {}
            ),
            "commit": git_commit(),
            **report,
        },
    }
    (args.out / "model.json").write_text(
        json.dumps(model_json, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
    )

    check_dir = REPO / "artifacts" / "equivalence"
    check_dir.mkdir(parents=True, exist_ok=True)
    np.save(check_dir / "extractor_nodes.npy", expected)
    mtax = (
        args.mtax.split()
        if args.mtax
        else [
            "dotnet",
            "run",
            "--project",
            str(REPO / "src/MusicianTax.Cli"),
            "-c",
            "Release",
            "--",
        ]
    )
    cmd = [
        *mtax,
        "extract",
        "check",
        "--model",
        str(args.out),
        "--features",
        str(args.features),
        "--split",
        "validation",
        "--expected",
        str(check_dir / "extractor_nodes.npy"),
    ]
    if expected_edges is not None:
        np.save(check_dir / "extractor_edges.npy", expected_edges)
        cmd += ["--expected-edges", str(check_dir / "extractor_edges.npy")]
    if subprocess.run(cmd, check=False).returncode != 0:
        print("Equivalence test FAILED: the model is not accepted.", file=sys.stderr)
        return 1
    print(f"Model {model_json['model_version']} accepted → {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
