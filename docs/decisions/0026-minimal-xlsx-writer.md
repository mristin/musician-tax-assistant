# D26: XLSX export is written by a small in-house writer, not DocumentFormat.OpenXml or ClosedXML

**Context.** DESIGN.md §3 named DocumentFormat.OpenXml or ClosedXML for the XLSX export.
The export is one sheet of plain values: text, numbers and empty cells. Both packages are
large and bring more dependencies to every platform package.

**Decision.** `Exporter.Xlsx` writes the five SpreadsheetML parts a one-sheet workbook needs,
with inline strings, into a zip with fixed entry timestamps, using only the .NET base
library. Text cells pass through the same formula-injection escape as CSV, then XML
escaping.

**Consequences.** Deterministic bytes, no new dependency. No styles, dates are written as
ISO text, and there is one sheet. Moving to OpenXml later only changes `Exporter`.
Reversible.
