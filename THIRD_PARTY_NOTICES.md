# Third-party notices

Every dependency is pinned in `Directory.Packages.props` (NuGet) or
`dev/requirements.txt` and `dev/training/requirements.txt` (Python, developer tools and training only). Licenses were taken from each
package's NuGet/PyPI metadata at the pinned version.

## Shipped (NuGet)

| Package | Version | License | Use |
|---|---|---|---|
| SkiaSharp (+ NativeAssets.Linux) | 3.119.4 | MIT (Skia: BSD-3-Clause) | PDF and raster rendering, scan degradation |
| PdfPig | 0.1.16 | Apache-2.0 | token/PDF verification, text layers in ingestion, embedded files |
| bblanchon.PDFium.Linux / .Win32 / .macOS | 161.0.8206 | BSD-3-Clause (PDFium), Apache-2.0 (build scripts) | rendering of scanned pages for OCR, renderability gate (built without V8/JavaScript) |
| Microsoft.ML.OnnxRuntime | 1.23.2 | MIT | OCR, classifier fusion and field-extractor inference on the CPU |
| Microsoft.Data.Sqlite (+ .Core) | 11.0.1 | MIT | the archive store (Phase 9) |
| SQLitePCLRaw.bundle_e_sqlite3, .config.e_sqlite3, .provider.e_sqlite3, .core | 3.0.5 | Apache-2.0 | SQLite native binding (pulled in by Microsoft.Data.Sqlite) |
| SQLite (native e_sqlite3 library) | 3.53.4 | public domain | the database engine |
| Avalonia, Avalonia.Desktop, .Themes.Fluent, .Skia, .HarfBuzz, .Win32, .X11, .Native, .FreeDesktop, .FreeDesktop.AtSpi, .Remote.Protocol | 12.1.6 | MIT | the desktop application (`MusicianTax.Desktop`) |
| Avalonia.Fonts.Inter | 12.1.6 | MIT (bundled Inter font: SIL OFL 1.1) | the desktop application's font |
| Avalonia.Angle.Windows.Natives | 2.1.27548.20260419 | BSD-3-Clause (ANGLE) | OpenGL ES on Windows for Avalonia |
| HarfBuzzSharp (+ NativeAssets.Linux, .Win32, .macOS, .WebAssembly) | 8.3.1.3 | MIT (HarfBuzz: Old MIT) | text shaping in Avalonia |
| SkiaSharp.NativeAssets.Win32, .macOS, .WebAssembly | 3.119.4 | MIT (Skia: BSD-3-Clause) | Skia natives pulled in by Avalonia.Skia |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | MVVM source generators (observable properties, commands) |
| MicroCom.Runtime | 0.11.6 | MIT | COM interop of Avalonia on Windows and macOS |
| Tmds.DBus.Protocol | 0.94.1 | MIT | D-Bus on Linux (Avalonia.FreeDesktop) |

Avalonia also brings `Avalonia.BuildServices` 11.3.2 (MIT), a build-time package that would
send build statistics; its `AvaloniaStats` target is replaced by an empty one in
`Directory.Build.targets`, and nothing of it ships.

PDFsharp was evaluated for embedding the CII XML into PDFs and **removed**: version
6.5.1 is licensed AGPL-3.0-only and requires a license key at run time. The embedding is
done by our own incremental PDF update (`src/MusicianTax.Dataset/HybridPdf.cs`).

## Models (models/, Git LFS)

| Model | Source | License |
|---|---|---|
| `ppocr-v5-latin`: PP-OCRv5 mobile detection, latin PP-OCRv5 mobile recognition, dictionary | PaddleOCR weights (PaddlePaddle), ONNX conversion by the RapidOCR project (ModelScope `RapidAI/RapidOCR`) | Apache-2.0 |

Fetched with pinned SHA-256 hashes by `dev/fetch_models.py`; see `models/ppocr-v5-latin/README.md`.
`doc-classifier` is our own, trained on synthetic data only by `dev/training/train_classifier.py` (MIT, like the code); see `models/doc-classifier/README.md`.
`field-extractor` (`dev/training/train_extractor.py`), `reconciler` (`mtax reconcile train`) and `calibration` (`mtax calibrate fit`) are our own too, fitted on synthetic data only (MIT); see their README files. The tax mapping `mappings/de/euer-2026.json` is our own data (MIT) and unreviewed.
`ppocr-v6-small` (same source and license) is fetched into `artifacts/models/` for comparison only; it is not shipped (its detector is three times slower on the CPU).

## Benchmark reference only (not shipped, not in the repository)

| Data | Source | License |
|---|---|---|
| Tesseract `deu`, `eng` (tessdata_best, commit e12c65a) | github.com/tesseract-ocr/tessdata_best | Apache-2.0 |

Tesseract itself is used from the system installation by `dev/ocr_benchmark/run_tesseract.py`.

## Tests and tooling (not shipped)

| Package | Version | License |
|---|---|---|
| xunit | 2.9.3 | Apache-2.0 |
| xunit.runner.visualstudio | 3.1.5 | Apache-2.0 |
| Microsoft.NET.Test.Sdk | 18.12.0 | MIT |
| FsCheck.Xunit | 3.3.1 | BSD-3-Clause |
| Avalonia.Headless (desktop tests, `dev/screenshots`) | 12.1.6 | MIT |
| CSharpier (dotnet tool) | 1.4.0 | MIT |
| black, ruff, mypy (dev/requirements.txt) | see file | MIT |
| fontTools (dev/requirements.txt) | 4.60.1 | MIT |
| numpy (dev/training/requirements.txt) | 2.5.5 | BSD-3-Clause (bundled parts 0BSD, MIT, CC0-1.0) |
| scipy | 1.18.1 | BSD-3-Clause |
| scikit-learn | 1.10.0 | BSD-3-Clause |
| lightgbm | 4.7.0 | MIT |
| onnx | 1.24.0 | Apache-2.0 |
| onnxruntime (Python) | 1.32.0 | MIT |
| onnxmltools | 1.17.0 | Apache-2.0 |
| skl2onnx | 1.21.0 | Apache-2.0 |
| torch (CPU build, graph network M2 only) | 2.16.0+cpu | BSD-3-Clause (bundled parts: Apache-2.0, Apache-2.0 WITH LLVM-exception, BSD-2-Clause, BSL-1.0, ISC, MIT, Zlib) |
| filelock, setuptools (torch dependencies) | 4.7.0, 84.2.1 | MIT |
| fsspec, Jinja2, MarkupSafe, networkx | 2026.9.0, 3.1.6, 3.0.4, 3.7 | BSD-3-Clause |
| mpmath, sympy | 1.3.0, 1.14.0 | BSD |
| typing_extensions | 4.16.0 | PSF-2.0 |

## Fonts (assets/fonts, subsets)

| Font | Version | License |
|---|---|---|
| DejaVu Sans, Serif, Sans Mono | 2.37 | Bitstream Vera license + public-domain DejaVu changes (`assets/fonts/LICENSE-DejaVu.txt`) |
| Liberation Sans, Serif, Mono (renamed "Mtax L …" because they are subsets) | 2.1.5 | SIL OFL 1.1 (`assets/fonts/LICENSE-Liberation.txt`) |
| Noto Sans, Noto Serif | 2.004 | SIL OFL 1.1 (`assets/fonts/LICENSE-Noto.txt`) |

See `assets/fonts/README.md` for how the subsets are made.

## Data

| Data | Where | Terms |
|---|---|---|
| Unicode Character Database 16.0 (via Python `unicodedata`) | `src/MusicianTax.Schema/UnicodeData.g.cs` (generated) | Unicode License v3 |
| ECB euro foreign exchange reference rates | downloaded at run time by `mtax fx fetch` into the user's cache; never shipped | Free reuse with the source named ("Source: ECB"); the rates are for information only. The cache records this source. |
