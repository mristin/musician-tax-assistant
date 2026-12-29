# Decision log

D1–D15 are in DESIGN.md §10. Later decisions are one file each.

| # | Decision | File |
|---|---|---|
| D16 | Drop PDFsharp; embed CII XML with our own incremental PDF update | [0016-no-pdfsharp.md](0016-no-pdfsharp.md) |
| D17 | Bundle font subsets; rename Liberation subsets | [0017-font-subsets.md](0017-font-subsets.md) |
| D18 | Visibility of degraded tokens is computed from parameters, not pixels | [0018-analytic-visibility.md](0018-analytic-visibility.md) |
| D19 | Direction follows from the subtype; the user profile decides incoming vs. outgoing | [0019-direction-from-subtype.md](0019-direction-from-subtype.md) |
| D20 | Payment status is not a classification head (reconciliation decides it) | [0020-no-payment-status-head.md](0020-no-payment-status-head.md) |
| D21 | Words only the generator prints are removed before features | [0021-generator-only-words.md](0021-generator-only-words.md) |
| D22 | A LightGBM word tagger replaces the CRF baseline; rows are rebuilt from geometry | [0022-tagger-instead-of-crf.md](0022-tagger-instead-of-crf.md) |
| D23 | The constraint checks choose readings by exact enumeration, not with CP-SAT | [0023-enumeration-instead-of-cp-sat.md](0023-enumeration-instead-of-cp-sat.md) |
| D24 | Templates are found with IDF-weighted word sets and single linkage, not MinHash and HDBSCAN | [0024-weighted-jaccard-single-linkage.md](0024-weighted-jaccard-single-linkage.md) |
| D25 | Payments are assigned one-to-one, best score first, without min-cost flow | [0025-greedy-one-to-one-assignment.md](0025-greedy-one-to-one-assignment.md) |
| D26 | XLSX export is written by a small in-house writer, not DocumentFormat.OpenXml or ClosedXML | [0026-minimal-xlsx-writer.md](0026-minimal-xlsx-writer.md) |
| D27 | Exchange rates come from the ECB, fetched only on an explicit command | [0027-ecb-rates-opt-in-fetch.md](0027-ecb-rates-opt-in-fetch.md) |
| D28 | Partial and combined payments are matched by unique subset sums after the 1:1 pass | [0028-subset-sum-payments.md](0028-subset-sum-payments.md) |
| D29 | Unpaid documents and cancellations are decided in the tax draft, not by a model | [0029-payment-status-and-signs.md](0029-payment-status-and-signs.md) |
| D30 | A held-out validation family for choosing settings on unseen layouts | [0030-validation-unseen-template.md](0030-validation-unseen-template.md) |
| D31 | Unreadable values are neutral in reconciliation; an untagged breakdown rate is read from its row | [0031-missing-values-and-row-rates.md](0031-missing-values-and-row-rates.md) |
| D32 | Supplier credit notes are their own subtype; exempt rent is a printed VAT statement | [0032-supplier-credit-notes-and-exempt-rent.md](0032-supplier-credit-notes-and-exempt-rent.md) |
| D33 | Block features for names, chosen with a leave-families-out check on the train split | [0033-block-features-and-lofo-check.md](0033-block-features-and-lofo-check.md) |
| D34 | The desktop application is a thin Avalonia front end on ArchiveService | [0034-desktop-application.md](0034-desktop-application.md) |
| D35 | Interface languages are JSON catalogues with fixed formats, not resx and cultures | [0035-interface-languages.md](0035-interface-languages.md) |
| D36 | Variety worlds for unseen layouts; the out-of-scope threshold from left-out layout families | [0036-variety-worlds-and-ood-threshold.md](0036-variety-worlds-and-ood-threshold.md) |
| D37 | One self-contained folder per platform with both executables and the models | [0037-packages-per-platform.md](0037-packages-per-platform.md) |
| D38 | A found payment is never "missing"; strong links first in sums; the readable copy counts | [0038-found-payments-and-readable-copies.md](0038-found-payments-and-readable-copies.md) |
| D39 | Statement lines read for unseen layouts; evidence without a comparable amount takes its one linked transfer | [0039-statement-rules-and-unpriced-payments.md](0039-statement-rules-and-unpriced-payments.md) |
| D40 | Names next to a party label are read by a decoder rule when the tagger finds none | [0040-party-label-rows.md](0040-party-label-rows.md) |
| D41 | A document without an amount is out of scope; out-of-scope kinds for tuning in calibration | [0041-amount-rule-and-tuning-unknowns.md](0041-amount-rule-and-tuning-unknowns.md) |
| D42 | A restore is verified first, staged next to the target and swapped in by renaming; a replaced archive is kept | [0042-verified-staged-restore.md](0042-verified-staged-restore.md) |
| D43 | Line items are corrected like header fields; a purpose per line splits a document in the tax draft | [0043-line-item-corrections.md](0043-line-item-corrections.md) |
| D44 | The profile is edited through the library; saving it decides unreviewed documents again | [0044-profile-editor.md](0044-profile-editor.md) |
| D45 | A field misread on a copy is no evidence against it; the copy whose amounts agree counts; an impossible VAT is never counted | [0045-misread-copies.md](0045-misread-copies.md) |
| D46 | A combined transfer may pay an invoice up to a year old and is searched before instalments; an undated invoice can be a part of a sum | [0046-combined-payments-of-old-invoices.md](0046-combined-payments-of-old-invoices.md) |
| D47 | The out-of-scope threshold per predicted class, never above the pooled one | [0047-class-thresholds-for-out-of-scope.md](0047-class-thresholds-for-out-of-scope.md) |
| D48 | Goods used privately too are found by their names; only the business share the user enters counts | [0048-mixed-use-business-share.md](0048-mixed-use-business-share.md) |
