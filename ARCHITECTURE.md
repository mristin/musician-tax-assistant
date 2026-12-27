# Architecture (as built)

This file describes the code as it is. `DESIGN.md` describes intent and decisions;
deviations from it are listed at the end and in `docs/decisions/`.

Phase 1 (synthetic data synthesis) and Phase 2 (ingestion, DESIGN.md §7.3) are
implemented.

## Projects

```text
MusicianTax.Schema        records and JSON: Money, field states, geometry, IDs, checksums,
                          parties, transactions, payments, documents, annotations, manifests
MusicianTax.Synthesis     PRNG, configuration, supplier pool, world generator, ledger
                          validator, document specs, surface realization (formats, labels)
MusicianTax.Rendering     fonts, draw ops, layout engine (Composer), 32 layout families,
                          Skia PDF/raster renderer, token capture, PdfPig verification
MusicianTax.Degradation   scan simulation: sampling per severity, homography, pixel effects,
                          visibility of tokens
MusicianTax.Dataset       generator (planning, parallel rendering, writing), variants, raster
                          ink checks, CII XML, hybrid PDF embedding, quality gates, report,
                          comparer, atomic files
MusicianTax.Ingestion     file sniffing and limits, PdfPig text layers, layout (words, lines,
                          blocks, reading order), CII and UBL e-invoice readers, embedded
                          files, discrepancy check, PDFium renderer, PaddleOCR via ONNX Runtime
MusicianTax.Evaluation    matching of words to tokens, CER/WER, box recall, field accuracy,
                          strata, reports
MusicianTax.Cli           `mtax synth generate|validate|report|fixtures|compare`,
                          `mtax ingest file|pages|eval`, `mtax schema export`
```

Dependencies point downwards: Schema ← Synthesis ← Rendering ← Degradation ←
Dataset ← Cli, and Schema ← Ingestion ← Evaluation ← Cli; Dataset uses Ingestion's PDFium
renderer for the renderability gate. Schema and Synthesis are fully managed.

## Pipeline

1. **Plan** (`DatasetGenerator.Plan`): build the supplier pool and choose the held-out
   suppliers and families from the seed. For each split in a fixed order, generate
   worlds (`WorldGenerator.Generate(index, split)`) until the split's document target is
   reached. A world is one musician-year: parties, transactions, payments, document
   specs and variant specs. World indices are global, so every world has its own PRNG
   stream (`Rng.For(seed, "world/<index>")`).
2. **Render** (parallel over worlds, one font registry per thread): every clean spec is
   composed by its layout family into draw ops, the synthetic marker is added, tokens
   are measured from font metrics, and Skia writes the PDF. PdfPig re-reads it and every
   token must match the extracted letters (`PdfVerifier`). Invoices may become XML-only
   (CII) or hybrid (CII embedded in the PDF).
3. **Variants**: degraded, clean raster and mixed versions of clean documents. Pages are
   rasterized, raster ink is checked against the tokens, the degradation is applied,
   token boxes are transformed by the homography into quads and their visibility is
   computed from the parameters.
4. **Write**: `documents.jsonl`, `annotations/`, `pdf/`, `xml/`, the ledger tables,
   `splits.jsonl`, `worlds.json`, `dataset.json`, `reports/generation.json` and
   `reports/run.json` (timing, commit; the only non-deterministic file).
5. **Validate** (`DatasetValidator`): the hard gates of DESIGN.md §6.14 →
   `reports/quality.{json,md}`.
6. **Report** (`DatasetReport`): distributions, field states, visibility, hard cases,
   contact sheets per class and overlay pages.

## Ingestion (`Ingestor.Ingest`)

1. Sniff (PDF or XML), check the size limit, hash the bytes.
2. XML: CII or UBL → `EInvoice`. PDF: open with PdfPig (lenient); an embedded `*.xml`
   that is CII or UBL becomes the `EInvoice` (`embedded_xml`).
3. Per page: glyphs of the text layer; a page with fewer than 8 letters and an image is a
   scan → PDFium renders it at 200 dpi → `PaddleOcrEngine` (DB detection, CTC
   recognition, word quads from CTC time steps) → words as layout elements.
4. `TextLayout` (adapted from hajde-ano's `PdfText`) builds words, lines, blocks and the
   reading order for both sources.
5. Hybrids: XML values not shown in the PDF text become `discrepancies`.

`mtax ingest eval` runs this over a dataset and scores it (`PageMatcher`: overlap groups
for CER/WER, one-to-one IoU ≥ 0.5 for box recall; `FieldComparer` for e-invoices).
Evaluations switch off the page time limit, which would make scores depend on machine
load.

## Determinism

- Own PCG64 with hierarchical streams seeded from SHA-256 of seed and path; DetMath for
  sin/cos/exp/log, so no result depends on the platform's math library.
- Geometry comes only from font metrics of bundled fonts (linear metrics, no hinting).
- Output order is sorted by ID; parallel rendering cannot change any file.
- PDFs carry fixed timestamps; the hybrid embedding is an incremental update that adds
  no IDs or dates.
- JSON: snake_case, LF, no timing (except `reports/run.json`).
- Visibility is computed analytically from the degradation parameters, so labels are the
  same even where Skia's pixels differ between platforms. Binaries are therefore compared
  only on Linux; JSON on every platform (ignoring the binaries' SHA-256).

## Deviations from DESIGN.md

- **System.Text.Json uses reflection**, not source generation: simpler while the schema
  changes; switch when trimming or AOT is needed.
- **No Bogus**: names, streets and companies come from our own pools in `Pools.cs`, so the
  output does not depend on a package's data.
- **Fonts are subsets** (`dev/subset_fonts.py`); Liberation subsets are renamed (OFL
  reserved names). IBM Plex, Source and Courier Prime are not bundled.
- **Token/PDF agreement** accepts IoU ≥ 0.9 *or* every edge within 0.6 pt, because PDF
  widths are stored in integer 1/1000 em and single-character tokens drift by ~0.2 pt.
- **PDFsharp was dropped** (AGPL-3.0-only from 6.x, license key required); the hybrid
  PDF is written by `HybridPdf` (incremental update).
- **PDFium** renders every page in the renderability gate (36 dpi, ink check) and scans for
  OCR; the report's contact sheets still redraw native pages from annotations.
- **XML conformance is unverified**: the CII follows EN 16931 / XRechnung 3.0 structure,
  but has not been validated against the official XSD and Schematron.
- **Reading order** uses hajde-ano's XY-cut, which prefers column cuts: table columns
  are read column by column, not row by row. The geometry of every word is kept, so later
  phases do not depend on the order.
- **OCR speed**: about 15–20 s per A4 page on one core (detection at full page size is
  about half). Sessions use one thread for determinism; parallelism is across pages.
- **No worker process** yet for untrusted files (postponed to Phase 9, DESIGN.md §7.3.7).
- Coverage of every family and of every class per split is required only for datasets
  with ≥ 200 documents (not for the ~30-document fixture).
