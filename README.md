# musician-tax-assistant

Help musicians in Germany fill out tax reports.

The goal is an offline document-intelligence system for German freelance musicians: it
reads invoices, receipts, bank statements, contracts, royalty statements, insurance and
official letters, extracts what the tax return needs, reconciles documents with
payments, and says how sure it is. It runs on Windows, Linux and macOS (C#, .NET 10),
never sends documents anywhere, and uses no LLM at run time.

**Status: Phases 1–10 implemented as first versions (2026-12-27); no desktop UI yet.**
Real tax documents cannot be shared, so Phase 1 built a generator of realistic, fully
labelled synthetic documents. The pipeline reads files (e-invoices by parsing, PDF text,
offline OCR) and classifies them. It then extracts fields with a LightGBM word tagger
(94.2 micro-F1 on the synthetic test splits), checks amounts against each other, learns
templates from corrected documents, and reconciles invoices with bank statements. It
calibrates confidence to order the review, and stores everything in a local SQLite archive
with readable file names, export, backup and an audit log. It also prepares tax drafts
from an unreviewed mapping, never for filing. All numbers are on synthetic data and are an
upper bound for real documents. The CLI is `mtax`; the Avalonia UI is still open.

- [DESIGN.md](DESIGN.md): the plan and its decisions
- [ARCHITECTURE.md](ARCHITECTURE.md): the code as built
- [DATASET.md](DATASET.md): the dataset format and corpus-v1
- [EVALUATION.md](EVALUATION.md): how models are evaluated on it
- [TAX-REPORT.md](TAX-REPORT.md): research notes on taxes for musicians in Germany
  (not tax advice; items are marked verified, secondary or unverified)
- [CONTRIBUTING.md](CONTRIBUTING.md): setup (`git lfs install && git lfs pull`), checks
- [docs/progress/phase-1.md](docs/progress/phase-1.md),
  [docs/progress/phase-2.md](docs/progress/phase-2.md),
  [docs/progress/phase-3.md](docs/progress/phase-3.md), …,
  [docs/progress/phase-10.md](docs/progress/phase-10.md): progress reports

## Quick start

```sh
git lfs install && git lfs pull
dotnet test MusicianTax.slnx
dotnet run --project src/MusicianTax.Cli -- synth generate --config configs/synthesis/smoke.json --out artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth validate artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -- synth report artifacts/datasets/smoke
dotnet run --project src/MusicianTax.Cli -c Release -- ingest file tests/fixtures/synthetic/pdf/doc_c3vk5h61wtwtqydn135x.pdf
dotnet run --project src/MusicianTax.Cli -c Release -- classify file tests/fixtures/synthetic/pdf/doc_c3vk5h61wtwtqydn135x.pdf
```

Every generated document carries the marker "MUSTER · SYNTHETISCH"; all people,
companies, bank codes and identifiers are fictional (checksum-valid where the real
format has a checksum).

## License

MIT (see [LICENSE](LICENSE)); bundled fonts and dependencies: see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
