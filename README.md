# musician-tax-assistant

Help musicians in Germany fill out tax reports.

The goal is an offline document-intelligence system for German freelance musicians: it
reads invoices, receipts, bank statements, contracts, royalty statements, insurance and
official letters, extracts what the tax return needs, reconciles documents with
payments, and says how sure it is. It runs on Windows, Linux and macOS (C#, .NET 10),
never sends documents anywhere, and uses no LLM at run time.

**Status: Phase 2, ingestion.** Real tax documents cannot be shared, so Phase 1 built a
generator of realistic, fully labelled synthetic documents. Phase 2 reads files: XRechnung
and ZUGFeRD e-invoices (CII and UBL) by plain parsing, PDF text layers, and scans with
offline OCR (PaddleOCR through ONNX Runtime), each scored against the synthetic ground
truth. No classification or field extraction model exists yet.

- [DESIGN.md](DESIGN.md): the plan and its decisions
- [ARCHITECTURE.md](ARCHITECTURE.md): the code as built
- [DATASET.md](DATASET.md): the dataset format and corpus-v1
- [EVALUATION.md](EVALUATION.md): how models will be evaluated on it
- [TAX-REPORT.md](TAX-REPORT.md): research notes on taxes for musicians in Germany
  (not tax advice; items are marked verified, secondary or unverified)
- [CONTRIBUTING.md](CONTRIBUTING.md): setup (`git lfs install && git lfs pull`), checks
- [docs/progress/phase-1.md](docs/progress/phase-1.md),
  [docs/progress/phase-2.md](docs/progress/phase-2.md): progress reports

## Quick start

```sh
git lfs install && git lfs pull
dotnet test MusicianTax.slnx
dotnet run --project src/MusicianTax.Cli -- synth generate --config configs/synthesis/smoke.json --out artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth validate artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth report artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -c Release -- ingest file tests/fixtures/synthetic/pdf/doc_c3vk5h61wtwtqydn135x.pdf
```

Every generated document carries the marker "MUSTER · SYNTHETISCH"; all people,
companies, bank codes and identifiers are fictional (checksum-valid where the real
format has a checksum).

## License

MIT (see [LICENSE](LICENSE)); bundled fonts and dependencies: see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
