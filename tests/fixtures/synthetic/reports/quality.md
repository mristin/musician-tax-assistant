# Quality gates

| Gate | Status | Checked | Problems | Note |
|---|---|---:|---:|---|
| arithmetic | pass | 99 | 0 |  |
| currency | pass | 70 | 0 |  |
| links | pass | 29 | 0 |  |
| annotation_bounds | pass | 29 | 0 |  |
| source_spans | pass | 974 | 0 |  |
| token_pdf_agreement | pass | 18 | 0 |  |
| renderability | pass | 28 | 0 | PdfPig opens every page; PDFium renders every page at 36 dpi and finds ink |
| split_leakage | pass | 29 | 0 |  |
| coverage | pass | 29 | 0 | fewer than 200 documents: families and per-split classes not required |
| marker_independence | pass | 17 | 0 |  |
| token_overlap | pass | 14 | 0 |  |
| raster_ink | pass | 11 | 0 | checked during generation; see reports/generation.json |
| determinism | skipped | 0 | 0 | checked by `mtax synth compare` and the fixture test |
