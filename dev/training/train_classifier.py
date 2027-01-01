r"""
Train the document classifier (DESIGN.md §7.4) on features exported by C#.

M1: one linear SVM per learned head (class, subtype, purpose) over the TF-IDF features,
``C`` chosen on ``validation`` by macro-F1, exported as ``model.json`` + ``.npy`` weights.
M2 (``--fusion``): LightGBM per head over out-of-fold SVM scores (5 folds grouped by
world) and the dense features, exported to ONNX; a head gets fusion only if it beats its
SVM on ``validation`` (EVALUATION.md, "Baselines").
The out-of-scope detector (§7.4.5) gets its reference vectors from ``train`` and its
threshold from ``train`` scored against the other layout families (D36), lowered per class
to what keeps 95 % of that class's documents (D47); a document with
fewer amounts than ``min_amounts`` (chosen on the in-scope ``train`` documents) is out of
scope as well (D41). The model is accepted only after ``mtax classify check`` reproduces
the scores in C# (§7.1, equivalence test).

Usage::

    mtax features export artifacts/datasets/corpus-v1 --ingested artifacts/ingested/corpus-v1 \\
        --out artifacts/features/corpus-v1
    .venv/bin/python dev/training/train_classifier.py \\
        --features artifacts/features/corpus-v1 --out models/doc-classifier
"""

from __future__ import annotations

import argparse
import hashlib
import json
import pathlib
import shutil
import subprocess
import sys
from typing import Any

import lightgbm
import numpy as np
import numpy.typing as npt
import onnxmltools
import onnxruntime
import scipy.sparse
from onnxmltools.convert.common.data_types import FloatTensorType
from sklearn.metrics import f1_score
from sklearn.model_selection import GroupKFold
from sklearn.svm import LinearSVC

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import features as feat

REPO = pathlib.Path(__file__).resolve().parents[2]
C_GRID = [0.03, 0.1, 0.3, 1.0, 3.0, 10.0]
HEADS = {"class": "class", "subtype": "subtype", "purpose": "purpose"}
OOD_K = 5
OOD_IN_SCOPE_ACCEPT = 0.95
#: A class gets its own threshold only with at least this many in-scope train documents (D47).
CLASS_THRESHOLD_MIN_DOCUMENTS = 20
#: The amount rule (D41) may reject at most this share of the in-scope train documents.
AMOUNT_RULE_MAX_LOSS = 0.005


def amount_counts(split: feat.Split, dense_names: list[str]) -> npt.NDArray[np.int64]:
    """Return the words that read as an amount, per document (``amount_share`` times words, as in C#)."""
    words = np.maximum(
        1,
        np.round(
            np.expm1(split.dense[:, dense_names.index("log_words")].astype(np.float64))
        ),
    )
    share = split.dense[:, dense_names.index("amount_share")].astype(np.float64)
    result: npt.NDArray[np.int64] = np.round(share * words).astype(np.int64)
    return result


def choose_min_amounts(amounts: npt.NDArray[np.int64]) -> int:
    """Return the largest ``m`` such that at most ``AMOUNT_RULE_MAX_LOSS`` of ``amounts`` is below it."""
    m = 0
    while np.mean(amounts < m + 1) <= AMOUNT_RULE_MAX_LOSS:
        m += 1
    return m


def fit_head(
    train: feat.Split, validation: feat.Split, key: str
) -> tuple[LinearSVC, float, dict[str, float]]:
    """Fit one head for every C of the grid; keep the best on validation."""
    rows = [i for i, v in enumerate(train.column(key)) if v is not None]
    y = np.array([train.labels[i][key] for i in rows])
    vrows = [i for i, v in enumerate(validation.column(key)) if v is not None]
    vy = np.array([validation.labels[i][key] for i in vrows])
    scores: dict[str, float] = {}
    best: tuple[float, float, LinearSVC] | None = None
    for c in C_GRID:
        model = LinearSVC(C=c, class_weight="balanced", random_state=0, max_iter=20000)
        model.fit(train.text[rows], y)
        pred = model.predict(validation.text[vrows])
        f1 = float(f1_score(vy, pred, average="macro"))
        scores[str(c)] = round(f1, 5)
        if best is None or f1 > best[0] + 1e-9:
            best = (f1, c, model)
    assert best is not None
    return best[2], best[1], scores


def cosine_top_k(
    queries: scipy.sparse.csr_matrix, reference: scipy.sparse.csr_matrix, k: int
) -> npt.NDArray[np.float64]:
    """Mean cosine similarity of every query to its ``k`` nearest reference rows."""
    qn = np.sqrt(np.asarray(queries.multiply(queries).sum(axis=1)).ravel())
    rn = np.sqrt(np.asarray(reference.multiply(reference).sum(axis=1)).ravel())
    sims = (queries @ reference.T).toarray().astype(np.float64)
    sims /= np.maximum(qn[:, None], 1e-12) * np.maximum(rn[None, :], 1e-12)
    top = -np.sort(-sims, axis=1)[:, :k]
    result: npt.NDArray[np.float64] = top.mean(axis=1)
    return result


def leave_family_out_similarity(
    split: feat.Split,
    rows: npt.NDArray[np.int64],
    exclude: npt.NDArray[np.bool_] | None = None,
) -> npt.NDArray[np.float64]:
    """
    Return the out-of-scope score of ``rows`` against the other layout families (D36).

    For each document, the mean cosine similarity to its ``OOD_K`` nearest documents of
    ``split`` from other layout families: how a document of a layout the model has not
    seen would score. E-invoices carry no layout and are left out of the references, and
    so are the documents marked in ``exclude``.
    """
    families = np.array(split.column("family"))
    text = split.text.tocsr().astype(np.float64)
    norms = np.sqrt(np.asarray(text.multiply(text).sum(axis=1)).ravel())
    unit = scipy.sparse.diags(1 / np.maximum(norms, 1e-12)) @ text
    usable = families != "xrechnung_cii"
    if exclude is not None:
        usable &= ~exclude
    result = np.zeros(len(rows), dtype=np.float64)
    for start in range(0, len(rows), 512):
        chunk = rows[start : start + 512]
        sims = (unit[chunk] @ unit.T).toarray()
        sims[:, ~usable] = -1
        sims[families[chunk][:, None] == families[None, :]] = -1
        result[start : start + len(chunk)] = (-np.sort(-sims, axis=1)[:, :OOD_K]).mean(
            axis=1
        )
    return result


def class_thresholds(
    similarity: npt.NDArray[np.float64], classes: npt.NDArray[np.str_], threshold: float
) -> dict[str, float]:
    """
    Return the out-of-scope threshold of every class (D47).

    ``similarity`` holds the leave-family-out scores of the in-scope train documents and
    ``classes`` their classes. A class gets the quantile that keeps ``OOD_IN_SCOPE_ACCEPT``
    of its own documents, but never more than the pooled ``threshold``: the pooled quantile
    keeps 95 % on average, and the classes whose documents are least alike across layouts
    (bank statements, receipts: mostly party names, dates and amounts) paid for it.
    """
    result: dict[str, float] = {}
    for cls in sorted(set(classes.tolist())):
        sim = similarity[classes == cls]
        if len(sim) < CLASS_THRESHOLD_MIN_DOCUMENTS:
            continue
        q = float(np.quantile(sim, 1 - OOD_IN_SCOPE_ACCEPT, method="lower"))
        result[str(cls)] = min(threshold, q)
    return result


def write_npy(path: pathlib.Path, array: npt.NDArray[Any]) -> str:
    """Write ``array`` (C order, little endian) and return its SHA-256."""
    np.save(path, np.ascontiguousarray(array))
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main() -> int:
    """Train, export and check M1."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--features", type=pathlib.Path, required=True)
    parser.add_argument("--out", type=pathlib.Path, required=True)
    parser.add_argument(
        "--fusion", action="store_true", help="also train M2 (LightGBM fusion, ONNX)"
    )
    parser.add_argument(
        "--mtax",
        default=None,
        help="command that runs mtax (default: dotnet run --project src/MusicianTax.Cli -c Release --)",
    )
    args = parser.parse_args()

    manifest = feat.load_manifest(args.features)
    dim = int(manifest["text_dimension"])
    train = feat.load_split(args.features, "train", dim)
    validation = feat.load_split(args.features, "validation", dim)
    calibration = feat.load_split(args.features, "calibration", dim)
    args.out.mkdir(parents=True, exist_ok=True)

    heads: dict[str, Any] = {}
    expected: list[npt.NDArray[np.float32]] = []
    svms: dict[
        str, tuple[LinearSVC, float, npt.NDArray[np.float32], npt.NDArray[np.float64]]
    ] = {}
    for head, key in HEADS.items():
        model, c, grid = fit_head(train, validation, key)
        labels = [str(x) for x in model.classes_]
        weights = model.coef_.astype(np.float32)
        bias = model.intercept_.astype(np.float64)
        if len(labels) == 2:  # sklearn keeps one row for two classes
            weights = np.vstack([-weights[0], weights[0]])
            bias = np.array([-bias[0], bias[0]])
        file = f"svm_{head}.npy"
        sha = write_npy(args.out / file, weights)
        heads[head] = {
            "labels": labels,
            "c": c,
            "validation_macro_f1_by_c": grid,
            "weights": file,
            "weights_sha256": sha,
            "bias": [float(b) for b in bias],
        }
        svms[head] = (model, c, weights, bias)
        scores = validation.text @ weights.T.astype(np.float64) + bias[None, :]
        expected.append(scores.astype(np.float32))
        print(f"{head}: C={c}, validation macro-F1 by C {grid}")

    subtypes: dict[str, list[str]] = {}
    for row in train.labels:
        subtypes.setdefault(row["class"], [])
        if row["subtype"] not in subtypes[row["class"]]:
            subtypes[row["class"]].append(row["subtype"])

    # Out of scope (§7.4.5): mean cosine to the 5 nearest train documents. The threshold
    # keeps 95 % of the in-scope train documents scored against the other layout families
    # only (D36); 95 % of the calibration documents, whose layouts are mostly trained on,
    # rejected a third to a half of the documents in unseen layouts.
    reference = train.text.tocsr()
    reference.sort_indices()
    ref_files = {
        "data": write_npy(args.out / "ood_data.npy", reference.data.astype(np.float32)),
        "indices": write_npy(
            args.out / "ood_indices.npy", reference.indices.astype(np.int32)
        ),
        "indptr": write_npy(
            args.out / "ood_indptr.npy", reference.indptr.astype(np.int64)
        ),
    }
    lofo_rows = np.array(
        [
            i
            for i, (c, f) in enumerate(
                zip(train.column("class"), train.column("family"), strict=True)
            )
            if c != "unknown" and f != "xrechnung_cii"
        ]
    )
    lofo_sim = leave_family_out_similarity(train, lofo_rows)
    threshold = float(np.quantile(lofo_sim, 1 - OOD_IN_SCOPE_ACCEPT, method="lower"))
    lofo_classes = np.array(train.column("class"))[lofo_rows]
    per_class = class_thresholds(lofo_sim, lofo_classes, threshold)
    # Amount rule (D41): every in-scope class is about money.
    train_amounts = amount_counts(train, manifest["dense_names"])
    min_amounts = choose_min_amounts(train_amounts[lofo_rows])
    amount_loss = float(np.mean(train_amounts[lofo_rows] < min_amounts))
    cal_rows = [i for i, c in enumerate(calibration.column("class")) if c != "unknown"]
    cal_sim = cosine_top_k(calibration.text[cal_rows], reference, OOD_K)
    cal_threshold = float(np.quantile(cal_sim, 1 - OOD_IN_SCOPE_ACCEPT, method="lower"))
    expected.append(
        cosine_top_k(validation.text, reference, OOD_K).astype(np.float32)[:, None]
    )
    print(
        f"out of scope: threshold {threshold:.4f} (leave-family-out on train, "
        f"{len(lofo_rows)} docs); the calibration rule would give {cal_threshold:.4f}; "
        f"at least {min_amounts} amount(s) ({amount_loss:.2%} of the in-scope train documents have fewer)"
    )
    print(
        "out of scope per class: "
        + ", ".join(f"{c} {t:.4f}" for c, t in per_class.items())
        + f"; in-scope train documents kept {np.mean(lofo_sim >= np.array([per_class.get(c, threshold) for c in lofo_classes])):.2%}"
    )

    fusion: dict[str, Any] = {}
    fusion_report: dict[str, Any] = {}
    if args.fusion:
        fusion, fusion_report, fusion_expected = train_fusion(
            train, validation, svms, args.out
        )
        expected.extend(fusion_expected)
    for stale in args.out.glob("fusion_*.onnx"):
        if stale.name not in {f["onnx"] for f in fusion.values()}:
            stale.unlink()

    shutil.copyfile(args.features / "vocabulary.json", args.out / "vocabulary.json")
    digest = hashlib.sha256()
    for head in heads.values():
        digest.update(head["weights_sha256"].encode())
    for sha in ref_files.values():
        digest.update(sha.encode())
    # The out-of-scope rule changes decisions, so it is part of the version (D41).
    digest.update(f"out_of_scope:{threshold!r}:{min_amounts}".encode())
    # The class thresholds (D47) change decisions as well.
    for cls, cls_threshold in per_class.items():
        digest.update(f"class_threshold:{cls}:{cls_threshold!r}".encode())
    for f in fusion.values():
        digest.update(f["onnx_sha256"].encode())
    model_json = {
        "model_version": ("m2-" if fusion else "m1-") + digest.hexdigest()[:12],
        "kind": "linear_svm",
        "dataset": manifest["dataset"],
        "vocabulary_hash": manifest["vocabulary_hash"],
        "dense_names": manifest["dense_names"],
        "heads": heads,
        "fusion": fusion,
        "subtypes_of_class": subtypes,
        "out_of_scope": {
            "k": OOD_K,
            "in_scope_accept": OOD_IN_SCOPE_ACCEPT,
            "threshold": threshold,
            "class_thresholds": per_class,
            "min_amounts": min_amounts,
            "data": "ood_data.npy",
            "indices": "ood_indices.npy",
            "indptr": "ood_indptr.npy",
            "sha256": ref_files,
        },
        "training": {
            "documents": {
                "train": len(train.labels),
                "validation": len(validation.labels),
                "calibration": len(calibration.labels),
            },
            "commit": git_commit(),
            "out_of_scope_threshold": {
                "rule": "leave_family_out_train",
                "calibration_rule_would_give": cal_threshold,
            },
            "min_amounts_rule": {
                "max_in_scope_loss": AMOUNT_RULE_MAX_LOSS,
                "train_in_scope_below": round(amount_loss, 5),
            },
            "fusion_selection": fusion_report,
        },
    }
    (args.out / "model.json").write_text(
        json.dumps(model_json, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
    )

    # Equivalence test (§7.1): C# must reproduce every score of the validation split.
    check_dir = REPO / "artifacts" / "equivalence"
    check_dir.mkdir(parents=True, exist_ok=True)
    np.save(check_dir / "expected.npy", np.hstack(expected).astype(np.float32))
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
        "classify",
        "check",
        "--model",
        str(args.out),
        "--features",
        str(args.features),
        "--split",
        "validation",
        "--expected",
        str(check_dir / "expected.npy"),
    ]
    result = subprocess.run(cmd, check=False)
    if result.returncode != 0:
        print("Equivalence test FAILED: the model is not accepted.", file=sys.stderr)
        return 1
    print(f"Model {model_json['model_version']} accepted → {args.out}")
    return 0


def svm_scores(
    split: feat.Split,
    svms: dict[
        str, tuple[LinearSVC, float, npt.NDArray[np.float32], npt.NDArray[np.float64]]
    ],
) -> npt.NDArray[np.float32]:
    """SVM scores of every head (``HEADS`` order), as C# computes them."""
    blocks = [
        split.text @ w.T.astype(np.float64) + b[None, :] for _, _, w, b in svms.values()
    ]
    return np.hstack(blocks).astype(np.float32)


def out_of_fold_scores(
    train: feat.Split,
    svms: dict[
        str, tuple[LinearSVC, float, npt.NDArray[np.float32], npt.NDArray[np.float64]]
    ],
) -> npt.NDArray[np.float32]:
    """SVM scores of the training documents from models that did not see them (5 folds by world)."""
    groups = np.array(train.column("world_id"))
    widths = [w.shape[0] for _, _, w, _ in svms.values()]
    result = np.zeros((train.text.shape[0], sum(widths)), dtype=np.float64)
    for fit_rows, score_rows in GroupKFold(n_splits=5).split(train.text, groups=groups):
        col = 0
        for key, (model, c, weights, _) in zip(
            HEADS.values(), svms.values(), strict=True
        ):
            labels = list(model.classes_)
            rows = [i for i in fit_rows if train.labels[i].get(key) is not None]
            y = np.array([train.labels[i][key] for i in rows])
            fold = LinearSVC(
                C=c, class_weight="balanced", random_state=0, max_iter=20000
            )
            fold.fit(train.text[rows], y)
            raw = fold.decision_function(train.text[score_rows])
            if raw.ndim == 1:
                raw = np.vstack([-raw, raw]).T
            # Labels missing from a fold keep a very low score.
            block = np.full((len(score_rows), len(labels)), -10.0)
            for j, label in enumerate(fold.classes_):
                block[:, labels.index(label)] = raw[:, j]
            result[np.ix_(score_rows, range(col, col + len(labels)))] = block
            col += weights.shape[0]
    return result.astype(np.float32)


def train_fusion(
    train: feat.Split,
    validation: feat.Split,
    svms: dict[
        str, tuple[LinearSVC, float, npt.NDArray[np.float32], npt.NDArray[np.float64]]
    ],
    out: pathlib.Path,
) -> tuple[dict[str, Any], dict[str, Any], list[npt.NDArray[np.float32]]]:
    """M2: LightGBM per head; keep a head only if it beats its SVM on validation."""
    x_train = np.hstack([out_of_fold_scores(train, svms), train.dense]).astype(
        np.float32
    )
    x_val = np.hstack([svm_scores(validation, svms), validation.dense]).astype(
        np.float32
    )
    fusion: dict[str, Any] = {}
    report: dict[str, Any] = {}
    expected: list[npt.NDArray[np.float32]] = []
    for head, key in HEADS.items():
        model_svm = svms[head][0]
        labels = [str(x) for x in model_svm.classes_]
        rows = [i for i, v in enumerate(train.column(key)) if v is not None]
        vrows = [i for i, v in enumerate(validation.column(key)) if v is not None]
        y = np.array([labels.index(train.labels[i][key]) for i in rows])
        vy_text = np.array([validation.labels[i][key] for i in vrows])
        params: dict[str, Any] = {
            "objective": "multiclass",
            "num_class": len(labels),
            "learning_rate": 0.05,
            "num_leaves": 15,
            "min_child_samples": 10,
            "feature_fraction": 0.8,
            "bagging_fraction": 0.8,
            "bagging_freq": 1,
            "lambda_l2": 1.0,
            "class_weight": "balanced",
            "deterministic": True,
            "num_threads": 1,
            "seed": 0,
            "verbose": -1,
        }
        model = lightgbm.LGBMClassifier(n_estimators=300, **params)
        model.fit(x_train[rows], y)
        proba = np.asarray(model.predict_proba(x_val))
        pred = [labels[int(j)] for j in proba[vrows].argmax(axis=1)]
        f1_fusion = float(f1_score(vy_text, pred, average="macro"))
        svm_pred = model_svm.predict(validation.text[vrows])
        f1_svm = float(f1_score(vy_text, svm_pred, average="macro"))
        keep = f1_fusion > f1_svm + 1e-9
        report[head] = {
            "validation_macro_f1_svm": round(f1_svm, 5),
            "validation_macro_f1_fusion": round(f1_fusion, 5),
            "shipped": keep,
        }
        print(
            f"fusion {head}: validation macro-F1 {f1_fusion:.5f} vs SVM {f1_svm:.5f} → {'ship' if keep else 'drop'}"
        )
        if not keep:
            continue
        onnx_model = onnxmltools.convert_lightgbm(
            model.booster_,
            initial_types=[("input", FloatTensorType([None, x_train.shape[1]]))],
            zipmap=False,
            target_opset=15,
        )
        file = f"fusion_{head}.onnx"
        (out / file).write_bytes(onnx_model.SerializeToString())
        session = onnxruntime.InferenceSession(
            str(out / file), providers=["CPUExecutionProvider"]
        )
        onnx_proba = session.run(None, {"input": x_val})[-1]
        worst = float(np.abs(onnx_proba - proba).max())
        assert worst < 1e-4, f"ONNX export of {head} differs from LightGBM by {worst}"
        fusion[head] = {
            "labels": labels,
            "onnx": file,
            "onnx_sha256": hashlib.sha256((out / file).read_bytes()).hexdigest(),
        }
        expected.append(proba.astype(np.float32))
    return fusion, report, expected


def git_commit() -> str:
    """Return the current commit (with a mark if the tree is dirty)."""
    try:
        commit = subprocess.run(
            ["git", "rev-parse", "HEAD"],
            cwd=REPO,
            capture_output=True,
            text=True,
            check=True,
        ).stdout.strip()
        dirty = subprocess.run(
            ["git", "status", "--porcelain"],
            cwd=REPO,
            capture_output=True,
            text=True,
            check=True,
        ).stdout.strip()
        return commit + ("-dirty" if dirty else "")
    except (OSError, subprocess.CalledProcessError):
        return "unknown"


if __name__ == "__main__":
    raise SystemExit(main())
