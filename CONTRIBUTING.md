# Contributing

## Setup

1. Install the .NET 10 SDK (see `global.json`) and Git LFS.
2. Clone, then fetch the binaries (fonts, fixture PDFs, OCR models) from LFS:

   ```sh
   git lfs install
   git lfs pull
   ```

   Tests that load fonts or fixture PDFs fail with "run `git lfs install && git lfs pull`"
   if a file is still an LFS pointer.
3. Restore the tools: `dotnet tool restore` (CSharpier).

Python is needed only for the convenience scripts in `dev/`
(`python3 -m pip install -r dev/requirements.txt`). `dotnet build` and `dotnet test`
work without it.

## Build, test, run

```sh
dotnet build MusicianTax.slnx -warnaserror
dotnet test MusicianTax.slnx
dotnet run --project src/MusicianTax.Cli -- synth generate --config configs/synthesis/smoke.json --out artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth validate artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth report artifacts/datasets/smoke
```

or `python3 dev/build.py build|test|cli -- …`, which turns telemetry off.

Before a commit, run all checks (CSharpier, analyzers, black, ruff, mypy, the offline
guard, the LFS check and the tests):

```sh
python3 dev/continuous_integration/precommit.py           # check
python3 dev/continuous_integration/precommit.py --overwrite  # also reformat
```

## Rules

- No network, telemetry, logging or process APIs in `src/`, and no non-deterministic
  APIs (`System.Random`, `DateTime.Now`, `Guid.NewGuid`) outside the allow-list:
  `dev/continuous_integration/check_offline.py` enforces this.
- Real documents are never committed, uploaded or sent anywhere. Only synthetic data
  goes into the repository.
- Binaries go into Git LFS (`.gitattributes`); `check_lfs.py` enforces this.
  Generated datasets stay in `artifacts/` (ignored).

## Ingestion and OCR

```sh
dotnet run --project src/MusicianTax.Cli -c Release -- ingest file some.pdf --out some.json
dotnet run --project src/MusicianTax.Cli -c Release -- ingest eval artifacts/datasets/corpus-v1 --split validation
```

The OCR models in `models/ppocr-v5-latin/` come from Git LFS. `python3 dev/fetch_models.py`
downloads them again from their source with pinned SHA-256 hashes (and `ppocr-v6-small`,
`tessdata-best` for benchmarks). Evaluate settings on `validation`; the test splits are
for the final numbers of a model version only (EVALUATION.md).

The Tesseract reference (needs a system `tesseract` 5):

```sh
python3 dev/fetch_models.py tessdata-best
mtax ingest pages artifacts/datasets/corpus-v1 --split test_iid --out artifacts/pages/test_iid
python3 dev/ocr_benchmark/run_tesseract.py artifacts/pages/test_iid artifacts/pred/tesseract
mtax ingest eval artifacts/datasets/corpus-v1 --split test_iid --kind raster,mixed \
  --predictions artifacts/pred/tesseract --engine tesseract
```

## Changing the generator

Generation is deterministic: the same configuration gives the same bytes. After an
intended change to the output, refresh the checked-in fixture and the schemas:

```sh
dotnet run --project src/MusicianTax.Cli -- synth fixtures --out tests/fixtures/synthetic
MTAX_UPDATE_SNAPSHOTS=1 dotnet test tests/MusicianTax.UnitTests --filter SchemaSnapshotTests
```

and bump `SynthesisConfig.GeneratorVersion` if datasets made before are no longer
reproducible. To add a character the generator draws, extend `UNICODES` in
`dev/subset_fonts.py` and regenerate the font subsets (see `assets/fonts/README.md`).

Whole-corpus configurations live in `configs/synthesis/`. `corpus-v3.json` (generator 2.1)
is the current one. Its distributions follow `docs/research/german-musician-paperwork.md`
(corpus-v2), with the split `validation_unseen_template` (D30), plus supplier credit notes
and VAT-exempt rehearsal-room rent, both oversampled on purpose (D32). The test splits of
corpus-v2 and corpus-v3 have been used; a model change measured on test needs a new
corpus, or its results must be reported as re-evaluated.

## Unicode tables

The product runs with `InvariantGlobalization`, so `string.Normalize` does nothing. Text is
normalized by `UnicodeNormalizer`. Its data is generated from Python's `unicodedata`:

```sh
python3 dev/generate_unicode_tables.py          # rewrite src/MusicianTax.Schema/UnicodeData.g.cs
python3 dev/generate_unicode_tables.py --check  # fail if it is out of date
```

The Python version decides the Unicode version (the generated file names it). Regenerate
only on purpose: changed tables change features, so every model must be retrained.

## Exchange rates

`mtax fx fetch` is the only command that uses the network (D27). It is never run
implicitly:

```sh
mtax fx fetch --out ~/.mtax/rates.json --period 90d   # today | 90d | all; merges into the file
mtax fx show ~/.mtax/rates.json --currency USD --date 2026-12-24 --amount 99.00
mtax tax draft ... --rates ~/.mtax/rates.json
```

Synthetic datasets carry their own fictional rates (`exchange_rates.json`).

## Training (from Phase 3)

Training dependencies are pinned in `dev/training/requirements.txt` and installed
separately (they are large and not needed for building or testing):

```sh
python3 -m venv .venv
.venv/bin/pip install -r dev/requirements.txt -r dev/training/requirements.txt
```

The classifier is trained on features computed in C# from ingested documents:

```sh
mtax ingest batch artifacts/datasets/corpus-v3 --out artifacts/ingested/corpus-v3   # OCR: 1–2 h
mtax features export artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 \
  --out artifacts/features/corpus-v3
.venv/bin/python dev/training/train_classifier.py --features artifacts/features/corpus-v3 \
  --out models/doc-classifier --fusion
mtax classify eval artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 --split validation
```

The training script runs `mtax classify check` and rejects the model if C# does not
reproduce its scores. Choose settings on `validation` only; the test splits are run once
per shipped model (EVALUATION.md), and their results go into the model card.

`dev/training/requirements.txt` includes PyTorch (CPU build, from the PyTorch package index
it names) for the graph network; it is only needed for `--model graph`.

The field extractor (Phase 4) is trained on word graphs exported by C#:

```sh
mtax extract export artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 \
  --out artifacts/features/extraction-v3
.venv/bin/python dev/training/train_extractor.py --model lightgbm \
  --features artifacts/features/extraction-v3 --out artifacts/models/extractor-v3 \
  --mtax "dotnet src/MusicianTax.Cli/bin/Debug/net10.0/mtax.dll"
mtax extract eval artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3 \
  --split validation --model artifacts/models/extractor-v3 --label val-v3
```

`--model graph` trains the graph network instead. Both scripts check the ONNX export
against Python and run `mtax extract check`.

To judge a feature change on new layouts without the test splits, run the
leave-families-out check on the train split (D33); `--drop` leaves features out:

```sh
.venv/bin/python dev/training/lofo_extractor.py --features artifacts/features/extraction-v3 \
  --dataset artifacts/datasets/corpus-v3 --field issuer_name --field recipient_name
```

The later models need no Python:

```sh
mtax reconcile train artifacts/datasets/corpus-v3 --out models/reconciler --thresholds 0,-1,0
mtax calibrate fit artifacts/datasets/corpus-v3 --ingested artifacts/ingested/corpus-v3   # calibration split
```

Evaluations of the later phases: `mtax check eval`, `mtax template eval`,
`mtax reconcile eval` (add `--ingested` for pipeline fields), `mtax calibrate eval` and
`mtax tax eval`, each with `--split`.
