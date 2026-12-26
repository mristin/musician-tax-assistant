# Third-party notices

Every dependency is pinned in `Directory.Packages.props` (NuGet) or
`dev/requirements.txt` (Python, developer tools only). Licenses were taken from each
package's NuGet/PyPI metadata at the pinned version.

## Shipped with the generator (NuGet)

| Package | Version | License | Use |
|---|---|---|---|
| SkiaSharp (+ NativeAssets.Linux) | 3.119.4 | MIT (Skia: BSD-3-Clause) | PDF and raster rendering, scan degradation |
| PdfPig | 0.1.16 | Apache-2.0 | token/PDF verification, renderability gate, report |

PDFsharp was evaluated for embedding the CII XML into PDFs and **removed**: version
6.5.1 is licensed AGPL-3.0-only and requires a license key at run time. The embedding is
done by our own incremental PDF update (`src/MusicianTax.Dataset/HybridPdf.cs`).

## Tests and tooling (not shipped)

| Package | Version | License |
|---|---|---|
| xunit | 2.9.3 | Apache-2.0 |
| xunit.runner.visualstudio | 3.1.5 | Apache-2.0 |
| Microsoft.NET.Test.Sdk | 18.12.0 | MIT |
| FsCheck.Xunit | 3.3.1 | BSD-3-Clause |
| CSharpier (dotnet tool) | 1.4.0 | MIT |
| black, ruff, mypy (dev/requirements.txt) | see file | MIT |
| fontTools (dev/requirements.txt) | 4.60.1 | MIT |

## Fonts (assets/fonts, subsets)

| Font | Version | License |
|---|---|---|
| DejaVu Sans, Serif, Sans Mono | 2.37 | Bitstream Vera license + public-domain DejaVu changes (`assets/fonts/LICENSE-DejaVu.txt`) |
| Liberation Sans, Serif, Mono (renamed "Mtax L …" because they are subsets) | 2.1.5 | SIL OFL 1.1 (`assets/fonts/LICENSE-Liberation.txt`) |
| Noto Sans, Noto Serif | 2.004 | SIL OFL 1.1 (`assets/fonts/LICENSE-Noto.txt`) |

See `assets/fonts/README.md` for how the subsets are made.
