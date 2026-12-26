# Progress report: Phase 1 (synthetic data synthesis)

Date: 2026-12-26. State: milestones 1–9 of DESIGN.md §6.16 implemented on Linux; the
CI matrix (Windows, macOS) has not run yet because nothing is committed.

## Milestones

| # | Milestone | State |
|---|---|---|
| 1 | Skeleton, tooling, Schema with tests | done |
| 2 | PRNG streams, worlds, parties, transactions, payments, ledger validator, property tests | done |
| 3 | Document plans, `DocumentSpec`, surface realization | done |
| 4 | Layout engine, Skia PDF/raster, token capture, PdfPig verification, first families | done |
| 5 | Remaining families (≥ 3 per class, incl. unknown) | done: 32 families |
| 6 | Degradation and visibility; raster-only and mixed PDFs; XML fixtures | done; XML conformance unverified |
| 7 | Dataset writer, splits, leakage checks | done |
| 8 | Quality gates, report, contact sheets; fixture set; `smoke` passes | done; PDFium rendering not part of the gate |
| 9 | `corpus-v1` generated and validated; DATASET.md, EVALUATION.md, this report | done (Linux) |

## Results

- `corpus-v1`: 4,097 documents, 4,167 pages, 110 worlds, all hard gates pass; 270 s with
  12 threads. Details in [DATASET.md](../../DATASET.md).
- `smoke`: 287 documents in about 45 s, all gates pass.
- Fixture: 29 documents, 4.9 MB, covering every class, kind, severity tier and both
  languages; regenerated and compared byte for byte by the integration tests.
- Tests: 79 unit tests and 5 integration tests pass (about 25 s together); the build
  has no warnings with `-warnaserror` and analyzers at `latest-recommended`.
- Checks: CSharpier, black, ruff, mypy, the offline guard and the LFS check pass.

## Problems found and fixed on the way

- **PDFsharp is AGPL-3.0-only** (since 6.x) and needs a license key: removed; the CII
  XML is embedded by our own incremental PDF update (docs/decisions/0016).
- **Whole fonts were embedded in every PDF** (~1 MB per native PDF): fonts are now
  subsets (docs/decisions/0017); the fixture shrank from 22 MB to 4.9 MB.
- **A receipt retry reused its random stream** and looped forever on corpus world 12;
  fixed, with a regression test that plans 120 corpus-like worlds under a time limit.
- **Text overflow**: long dates overflowing table columns, long company names on
  thermal receipts, long labels touching their values. The layout engine now shrinks or
  wraps such text; the token/PDF, bounds and overlap gates caught all three.
- **No multi-page documents** in the first corpus run (so no mixed PDFs and no carry-over
  rows): business accounts now carry realistic numbers of private card payments, and a
  quarter of royalty statements list every work per kind of use.
- **Severe scans were 81 % illegible**: severity sampling and the legibility model were
  recalibrated (docs/decisions/0018).

## Not done / open

- CI on Windows and macOS has not run. Native PDFs and JSON are expected to be
  identical; raster bytes may differ between Skia builds, which is why only JSON is
  compared off Linux.
- PDFium (renderability gate, real rasterization in contact sheets) is not integrated.
- XRechnung XSD/Schematron validation: XML is labelled `conformance: unverified`.
- No per-class minimum in test splits; four classes are below the brief's 6.25 %.
- Unverified facts: the fictional bank-code range, the reserved phone-number ranges for
  fiction (DESIGN.md §11), and the tax facts marked [U] in TAX-REPORT.md.
- IBM Plex, Source and Courier Prime fonts are not bundled.

## Next

Phase 2 (ingestion): PdfPig/PDFium text and raster extraction with provenance, and an OCR
benchmark (PaddleOCR ONNX vs. Tesseract as reference) on the degraded splits of
corpus-v1, which also tests the visibility model.
