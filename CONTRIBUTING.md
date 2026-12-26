# Contributing

## Setup

1. Install the .NET 10 SDK (see `global.json`) and Git LFS.
2. Clone, then fetch the binaries (fonts, fixture PDFs) from LFS:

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

## Training dependencies (from Phase 3)

Heavy training dependencies (PyTorch, LightGBM, skl2onnx) are installed separately and
are not part of `dev/requirements.txt`; this section will list them when Phase 3 starts.
