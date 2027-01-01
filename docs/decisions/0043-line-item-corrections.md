# D43: Line items are corrected like header fields; a purpose per line splits a document in the tax draft

Date: 2026-12-29 (S29).

**Context.** The review page let the user correct header fields only. Line items
(description, quantity, unit price, VAT rate, line total; DESIGN.md §7.5) were extracted
and stored, shown only as a count, and used by nothing after the constraint checks. Two
gaps followed: a misread line could not be fixed, and a document with lines for different
purposes (strings and a private coffee on one receipt) had the purpose `mixed` and was left
out of the tax draft "to be split by hand", with no place to do that split. The schema has
no net, VAT or gross per line and no purpose per line; a line total is net on most invoices
and gross on receipts.

**Decision.**
- **Stored like header corrections.** `ArchiveService.Correct(id, changes, lines)` takes
  the whole new table as `LineItemInput`s in the new order: each continues a stored line
  (`Source`) or is new; stored lines no input continues are deleted. A text that is null
  keeps the stored value with its evidence, an empty text clears it, anything else is
  parsed by the correction parser (German amounts and numbers; a rate with or without `%`)
  and looked up on the page for evidence. The corrected lines replace the lines of
  `fields_json`; `extraction_json` stays as read. One `corrected` audit entry holds the
  header changes and one object per added, edited (before/after) and deleted line, and the
  doubts at the time of saving. The document becomes reviewed, as with any correction.
- **Errors block saving**: a value that does not parse, a VAT rate other than 0 %, 7 % or
  19 % on a euro document (any rate up to 100 % in another currency; empty = no rate
  printed, e.g. exempt), an unknown purpose, an added or edited line without a total, a
  stored line continued twice. **Doubts are warnings** (`LineItemCorrections.Check`): a
  line without a total; quantity × unit price ≠ line total (more than one cent); the sum of
  the lines matches neither the net nor the gross total (half a cent per line); with net
  or gross lines found that way and a rate on every line, the VAT the lines carry at their
  rates differs from the document's VAT (net + VAT of the lines ≠ gross).
- **A purpose per line** (optional, any purpose but `mixed` and `unknown`; none = the
  document's) is stored in a new column `documents.line_purposes_json` (migration 0002),
  one entry per line. The column is NULL until the user saves lines; it is reset when a new
  class makes the extractor read the lines again.
- **The tax draft uses only corrected lines.** For a document with
  `line_purposes_json`, `DraftItem.Lines` carries the line totals, rates and purposes.
  `LineSplit.Split` shares the document's counted net and VAT (after currency conversion
  and sign) over (purpose, rate) groups in proportion to the lines: net by the lines' net
  amounts (gross lines lose their contained VAT), VAT by the VAT each line carries when
  every line has a rate (each share keeps its printed rate in the VAT table), otherwise by
  the line totals (rate inferred as before). Largest-remainder rounding keeps the shares
  equal to the document's totals to the cent, so a document is never counted with more or
  less than its printed totals. A share whose purpose has no position (private) is left
  out with the warning `line_no_position:<id>:<purpose>`; a share with no purpose of its
  own on a `mixed` document still excludes the document; lines that add up to neither
  total are used as proportions with the warning `lines_mismatch:<id>`.
- **Desktop.** Below the header fields, one card per line (description; quantity and unit
  price; VAT rate as a drop-down of 19 %, 7 %, 0 % and none; line total; purpose), *Add
  line*, *Delete* per card, the doubts and errors under the cards, checked on every edit.
  *Undo edits* restores the stored lines, deleted ones too. *Confirm and next* saves the
  lines with the header corrections and is disabled while a line has an error. Values stay
  left to right in Arabic. **CLI**: `mtax archive lines <dir> <id>` lists the lines and
  their doubts; `--edit <n>:<column>=<value>`, `--add <column>=<value>[;…]` and
  `--delete <n>` correct them.

**Rejected.**
- *Net, VAT and gross columns per line*: the documents print one amount per line; adding
  derived columns to the schema would change every annotation and dataset for values the
  user would have to type in.
- *Using extracted (uncorrected) lines in the draft*: line extraction is the least reliable
  part of the model; the draft would change with every misread line. Lines count only once
  a user has looked at them.
- *Letting the lines replace the document totals*: totals are read more reliably and are
  what the payment matched; the lines only decide the shares.
- *Separate per-line edit commands in the library*: the desktop edits a table; one call
  with the whole table keeps the audit, validation and template learning in one place. The
  CLI builds that table from `--edit`, `--add` and `--delete`.

**Consequences.** Archives move to schema version 2 (older backups are migrated on
restore; a version-1 program refuses version-2 archives and backups, as for any newer
schema). Mixed-purpose documents can now enter the draft once their lines carry purposes;
the VAT table gets printed rates for split documents. Line evidence is not yet marked on
the page preview. A line-item correction is not yet fed back to template learning.
