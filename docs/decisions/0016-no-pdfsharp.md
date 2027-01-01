# D16: Drop PDFsharp; embed CII XML ourselves

**Context.** ZUGFeRD-like hybrids need the CII XML embedded in the PDF. PDFsharp was
added for this, assuming the MIT license of older versions.

**Finding.** PDFsharp 6.5.1 declares `AGPL-3.0-only` in its NuGet metadata, depends on
`empira.License` and throws `PdfSharpLicenseException` without a loaded license. The
repository is MIT; DESIGN.md D10 avoids AGPL.

**Decision.** Remove PDFsharp. `HybridPdf` appends an incremental update to Skia's PDF:
an `/EmbeddedFile` stream, a `/Filespec` (`/AFRelationship /Alternative`), a new
catalog with `/Names /EmbeddedFiles` and `/AF`, a cross-reference section and a trailer
with `/Prev`. The original bytes are unchanged, so token verification still holds.

**Consequences.** About 130 lines of code we own; tested with PdfPig
(`TryGetEmbeddedFiles`). PDF/A-3 (XMP metadata, output intent) is not produced, and
conformance is not claimed. Reversible.
