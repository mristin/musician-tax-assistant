# TODO

Follow-ups to the open items of DESIGN.md §11 and docs/progress/phase-10.md, as decided
by the user on 2026-12-27. Numbers refer to the original list. Steps are done in the order
below; all data changes go into one new corpus (`corpus-v2`) so every model is retrained
only once.

## Decisions

| # | Item | Decision |
|---|---|---|
| 1 | `string.Normalize` is a no-op under `InvariantGlobalization` | Fix; retrain every model |
| 3 | Desktop UI (Avalonia), per-platform packages | Later, after the models are finished |
| 4 | Template policy for unseen layouts | More training data for edge cases: +500 train, +500 test documents |
| 5 | Tax drafts: output VAT +393 %, input VAT +49 %, `income.services` +43 % | Fix; make the data resemble real German musician paperwork; literature survey first |
| 6 | Credit notes/cancellations added instead of subtracted; no foreign currency | Fix sign handling; add an exchange-rate client (at least today's rates) |
| 7 | VAT breakdown rows only 54 % exact | Label the columns in the generator; +200 train, +200 test documents |
| 8 | Constraint conflicts catch only 10 % of real inconsistencies | More training data; fix |
| 9 | Purpose conformal sets cover 94.8 % (target 95 %) | More training data; fix |
| 10 | Partial payments not modelled | Model them (generator, reconciliation, evaluation) |
| 11 | XML e-invoices scored against printed values; XRechnung conformance unverified | Accepted as is |

## Steps

- [x] **S1. Literature survey** (#5): German musicians' invoices, expenses, VAT categories,
      royalties, credit notes, partial payments, foreign currency, EÜR lines →
      `docs/research/german-musician-paperwork.md`.
- [x] **S2. Unicode normalization** (#1): replace `string.Normalize` with a self-contained
      NFC/NFKC implementation (or turn off `InvariantGlobalization` where acceptable);
      tests with ligatures and decomposed accents; drop the `LatinComposition` workaround
      if it becomes redundant.
- [x] **S3. Analyse the tax-draft errors on validation** (#5): where do the excess
      `income.services` and the VAT errors come from (no test data used for decisions).
- [x] **S4. Generator realism** (#5): adjust the world generator to the survey's
      distribution (VAT categories of outgoing invoices, expense categories and rates,
      royalty statements, amounts).
- [x] **S5. VAT breakdown labels** (#7): annotate rate, net, VAT and gross columns of
      VAT breakdown rows; extractor labels and evaluation.
- [x] **S6. Credit notes and cancellations** (#6): generate them with references to the
      original document; subtract them in tax drafts; evaluation rows.
- [x] **S7. Partial payments** (#10): deposits, instalments, final invoices in the
      generator; reconciliation of one document to several payments; evaluation.
- [x] **S8. Foreign currency** (#6): exchange-rate client (ECB reference rates) as an
      explicit, opt-in command outside the offline core; local rate cache; conversion in
      tax drafts at the payment-date rate; documents still excluded when no rate is known.
- [x] **S9. "No VAT" constraint** (#5, #8): conflict when a VAT amount appears on a
      document whose printed statement says no VAT is charged; more inconsistency kinds
      in the generator so the conflict detector has data to learn from.

  Notes on S1–S9:
  - Decisions D27–D30 record the main choices.
  - Template policy (#4): the new `adaptive` policy has no parameter. On corpus-v1
    validation (known layouts) with the old models it scores F1 97.67, against
    `resolve` 97.70 and `override` 95.04. It is judged on `validation_unseen_template`
    after retraining.
  - Skipped on purpose: incoming supplier credit notes, and the §4 Nr. 12 exemption
    for rehearsal-room rent (done later as S14).
- [x] **S10. Corpus v2** (#4, #7, #8, #9): extra edge cases for unseen layouts
      (+500 train, +500 test), VAT breakdowns (+200/+200), inconsistencies, purpose
      variety; generate, validate, ingest (OCR), export features.
- [x] **S11. Retrain everything** (#1 and all data changes): classifier, extractor,
      reconciler, calibration; template policy rule chosen on validation only.
- [x] **S12. Evaluate once on test**; update model cards, progress reports, DESIGN §11,
      EVALUATION.md; remove finished items here.

  Results: docs/progress/followups-2026-12-27.md. Decisions D27–D31.
- [x] **S14. Supplier credit notes, exempt rent** (asked on 2026-12-28): generator 2.1
      (`credit_note_incoming`, `exempt_rent`), corpus-v3, classifier and tax-draft rules.
- [x] **S15. Issuer names on new layouts** (asked on 2026-12-28): block features and a
      leave-families-out check for the extractor; everything retrained on corpus-v3 and
      evaluated once on its test splits.

  Results: docs/progress/followups-2026-12-28.md. Decisions D32–D33.
- [x] **S13. Desktop UI and README** (#3, asked on 2026-12-28): write the Avalonia GUI on
      top of the existing core (import, review queue with confidence, corrections,
      reconciliation, tax drafts, export/backup); make screenshots (rendered headless from
      the real app on synthetic data), diagrams and illustrations (pipeline, architecture,
      data flow); rewrite README.md around them. Self-contained packages per platform stay
      for later.

  Results: docs/progress/followups-2026-12-28-desktop.md. Decision D34. App icon added
  on 2026-12-28 (rendered by `dev/icon` into `src/MusicianTax.Desktop/Assets`, SVG in
  `docs/images/icon.svg`). Regenerate the screenshots
  (`dotnet run --project dev/screenshots -- --out docs/images`) after S16 retrains the
  models. Still open beyond S17/S18: restore from backup in the app, editing line items,
  a profile editor.
- [x] **S16. Unseen layouts** (asked on 2026-12-28): corpus-v3 results show
      - closed-set classification on test 93.9 % (v2: 99.5 %), mostly hotel folios
        (`receipt_folio`) read as invoices;
      - the compact bank statement (`statement_compact`) often rejected as out of scope;
      - payment matching 61–65 % on unseen layouts against 88 % on known ones;
      - output VAT error on test 25.5 % (v2: 6.4 %; validation 2.4 %), on a small base of
        about 3,370 EUR over 41 archives, three documents causing most of it;
      - the fixture classification test now applies 90 % only to trained layout families
        and 80 % over all families.

      Plan: generate +1000 training documents (more layout variety, not the held-out
      families), retrain, measure; then add +500 training documents per round until
      closed-set classification on unseen layouts is above 95 % (decided on validation /
      leave-families-out, not test; stop and report if it plateaus). Look into the
      compact-statement rejection, payment matching on unseen layouts and the three
      output-VAT documents. Evaluate once on a fresh test split at the end.
      Result: generator 2.2 adds variety worlds with five train-only receipt and statement
      layouts, and the out-of-scope threshold comes from left-out layout families (D36).
      The first +1000 round reached the target (leave-families-out class accuracy 79.3 %
      → 97.2 %), so no +500 round was needed. On a fresh corpus-v4 test (same held-out
      families, run once): class 99.10 % (93.93 %), compact statements rejected 6 % (66 %),
      payment recall with pipeline fields 84.3 % (75.4 %), output VAT error 2.0 % (25.5 %),
      unknowns rejected 81.4 % (84.0 %). The fixture test holds 90 % over all families
      again. Details: docs/progress/followups-2026-12-28-unseen-layouts.md.
- [x] **S17. Packages per platform** (asked on 2026-12-28): publish like ../hajde-ano
      (`dev/publish.py` with `--self-test`, `.github/workflows/release.yml`, Windows
      zip, macOS `.app` bundle with `.icns` and notarization, Linux tar.gz with desktop
      entry); icon from `dev/icon`.
      Result: one self-contained folder with `mtax-desktop`, `mtax`, models, mapping,
      fonts and notices per RID (D37); `dev/icon --package` adds the ICNS and hicolor
      PNGs; new `mtax-desktop --self-test` and `mtax --version`. linux-x64 packaged and
      self-tested locally (tar.gz 89.5 MB); win-x64 (90.1 MB) and osx-arm64 (91.8 MB,
      unsigned) cross-published from Linux. Release workflow with notarization; CI runs
      the publish self-test on Linux, Windows and macOS. Not yet run on GitHub.
- [x] **S18. Interface languages** (asked on 2026-12-28): choose the language at the first
      start, store the choice in local per-user settings, and a globe icon with a combo
      box in the toolbar to switch the language while the app runs; translate every UI
      text (German and English).
      Result: German and English JSON catalogues with plural forms (D35), switched live
      from the toolbar, chosen at the first start, saved in `settings.json`; tests and
      German screenshots done.
- [x] **S19. More interface languages** (asked on 2026-12-28): French, Italian, Spanish,
      Russian, Polish, Chinese (Simplified), Japanese, Korean, Hindi, Turkish,
      Bosnian/Croatian/Serbian (one entry, Latin script), on the S18 mechanism. Per
      language one translator agent and a separate reviewer agent; their reports are in
      German.
      Done: 11 languages translated and reviewed; source cleanup (Gutschrift = self-billing,
      payment counts in documents, EÜR line, mapping ≠ match, German terms in brackets)
      applied to all 13 files (docs/translations/cleanup-report.md).
- [x] **S20. Arabic interface language** (asked on 2026-12-28): Arabic catalogue with the
      six CLDR plural forms, right-to-left layout switched live, system font fallback for
      Arabic script; one translator agent and a separate reviewer agent, reports in German.
      Result: `ar.json` (Modern Standard Arabic, Western digits, `"direction": "rtl"`),
      Arabic plural rule and Windows LCID 0x01; the window mirrors live, values are
      bidi isolates, page preview, review fields and German tax table stay left to right
      (D35); tests and Arabic screenshots checked; translator report in
      docs/translations/ar-translation.md.

The items below follow once S20 is done, committed and pushed (asked on 2026-12-28).
Each task is committed and pushed when it is done.

Known model weaknesses (from S16, corpus-v4 test):

- [x] **S21. Input VAT error**: the input VAT still deviates by 19.4 %.
      Result: 6,817 of the 7,750 EUR came from six paid invoices left out as unpaid
      (two instrument purchases: 6,758 EUR). Fixed (D38): wrapped statement dates are read,
      a matched payment without a readable date no longer means "unpaid", the subset
      search tries strong links first (instalments were hidden behind a namesake), a
      missing gross is net + VAT for matching, and the readable copy of a group counts
      (this also corrects the truth of the measure). Reconciler retrained, no other model.
      Input VAT error: `validation` 1.08 % (unchanged), `validation_unseen_template`
      4.87 → 1.36 %, train 0.50 → 0.19 %; corpus-v4 test re-evaluated (test already used)
      19.31 → 2.30 %, output VAT 2.01 → 0.73 %. Left: two purpose errors (mixed-use goods,
      634 EUR on test) and receipts whose amount or date is not read
      (docs/progress/followups-2026-12-29-input-vat.md).
- [x] **S22. Payment matching on unseen layouts**: only 72.9 % of the payments are found
      on test_unseen_template (89.2 % with annotation fields; the compact statement has no
      reference column).
      Result: decided on a new leave-family-out check over the four train statement
      families (extractor and reconciler trained without each). Most misses were reading
      the lines of an unseen statement: booking and value date in one entity, a running
      balance taken for the amount, the number read into the counterparty, lost minus
      signs; with annotation fields, foreign-currency and amountless evidence that nothing
      links without a reference column. Fixed (D39): decoder rules for repeated dates,
      running balances and OCR specks, sign-free line grouping, name/purpose split
      tolerated in comparisons, one last pass for evidence without a comparable amount.
      Reconciler retrained, no other model. True pairs found, pipeline fields: check
      83.9 → 90.4 % (`statement_export` 33.7 → 81.1 %), `validation` and
      `validation_unseen_template` unchanged (96.75 / 94.34 %), train 90.86 → 91.57 %;
      corpus-v4 test_unseen_template re-evaluated (test already used) 83.1 → 89.0 %
      (annotation fields 89.0 → 96.0 %), reported recall 74.2 → 79.0 %; all test splits
      F1 92.01 → 93.27. Left: refunds as second transfers, statements read as invoices,
      folio dates (docs/progress/followups-2026-12-29-payments-unseen.md).
- [x] **S23. Contract issuer**: the issuer of contracts (family `contract_form`) is never
      found (0 of 36).
      Result: the tagger gave every word of the issuer O: no train layout labels its
      parties (both train contract families name them in a "zwischen … und …" paragraph),
      so it never learned that the name next to "Veranstalter"/"Auftraggeber" is the
      issuer; the OCR had the name and the issuer definition is consistent. Fixed (D40): a
      decoder rule reads the name next to a party label when the tagger finds none (value
      listed for review); no model retrained, generator unchanged (a train-only labelled
      contract layout was piloted and withdrawn: without role keyword features it confused
      the parties). No field
      changes on `validation`, `validation_unseen_template`, calibration, train or a
      leave-families-out run without the contract families; corpus-v4 test re-evaluated
      (test already used): `contract_form` issuers 0 → 35 of 36, issuer recall 90.63 →
      92.73 %, all values F1 96.40 → 96.44; reconciliation and tax draft unchanged. Left:
      service start on the form 0 of 36, document date 19 of 36
      (docs/progress/followups-2026-12-29-contract-issuer.md).
- [x] **S24. Rejecting unknown documents**: only 81.4 % of the out-of-scope documents are
      rejected (corpus-v3: 84.0 %), the price of the cross-family threshold (D36).
      Result: every lost document was a set list (29 of 29 accepted as royalty statements:
      it prints the same work titles); no similarity threshold separates it without giving
      back the unseen layouts. Generator 2.3 puts five other out-of-scope kinds into the
      calibration split (`test_unknown` never uses them; three print amounts), and on them
      a second rule was chosen (D41): a document with no amount is out of scope. Tuning
      unknowns rejected 86.9 → 99.7 %, in-scope acceptance on the validation splits and
      calibration unchanged, held-out train families rejected 4.71 → 4.76 %; corpus-v4 test
      re-evaluated (test already used) 81.4 → 100 %, in-scope 97.26 → 97.20 %. A fresh
      corpus-v5 (same held-out families, every model retrained on its train split) tested
      S21–S24 once: unknowns rejected 100 % (similarity alone 82.1 %), in-scope accepted
      97.56 %, class 99.32 %, extraction F1 97.40, payment F1 95.76, output / input VAT
      error 8.7 / 8.4 % on small bases. Left: unknowns that print amounts still pass; a
      misread copy with VAT above its gross on corpus-v5 validation; combined payments on
      unseen layouts (docs/progress/followups-2026-12-29-unknown-and-v5.md).

Translation details:

- [x] **S25. EÜR purposes untranslated**: the 16 EÜR purposes in the hint text
      `ExcludedNoPosition` are not translated.
      Result: `Display.Purpose` only replaced `_` by a space; it now maps all 22 purposes
      of the schema to new `Purpose…` texts in all 14 languages (German names as in the
      EÜR mapping, key terms such as Gagen, Fahrtkosten, Fremdleistungen in brackets).
      The same sweep found three checks (`currency`, `vat_rate`, `statement_balance`) and
      two review reasons (`rate_from_row`, `amount_from_balance`) still shown raw; they got
      texts too. A test checks every purpose in every language and that no check or reason
      reads like a key in German. Terms per language: docs/translations/s25-purposes.md.
- [x] **S26. Cut-off texts**: long texts with German terms in brackets may be cut off in
      the document-type drop-down; check in the real window, in every language.
      Result: a new headless test (`ClippedTextTests`) lays out every page, all eleven
      fixture documents, the first-start chooser and the opened class and language
      drop-downs in all 14 languages at 1440×900 and at the smallest size 1000×640, and
      reports every text wider or taller than its box or a box around it. It found: the
      class drop-down running out of the fields pane (it, "Rendiconto diritti d'autore
      (Tantiemenabrechnung)"), the chooser's 104-px cells cutting "Bosanski/Hrvatski/
      Srpski" (every language), the toolbar running out of the window at 1000 px (es, fr,
      pl, ru, ja: Backup and the language picker; the picker in every language), the audit
      action column (es, fr, pl) and shortened names and lines without a tooltip. Now the
      class drop-down takes the pane's width and wraps, the chooser has two columns, the
      toolbar actions wrap to a second row, the audit action column is wider and wraps,
      and every shortened text has a tooltip with the full text. The drop-down lists size
      to their content. No translation needed shortening. Layout rules for translators:
      CONTRIBUTING.md.
- [x] **S27. German screenshots**: regenerate them
      (`--language de --shots review,tax-draft`).
      Result: `review-de.png` and `tax-draft-de.png` rendered again with the current code
      and models (same fixture, 1600×1000). They now match the English ones: the same
      queue order and risks (Leon Vogel 6 %, no more "Rückblick auf" entry), the class
      drop-down at full pane width, the same tax draft totals (7 documents counted, 6 left
      out, Vorsteuer 23,87 + 6,14) and the translated status line. No German text is cut
      off; the README captions still fit. Still open: the rate column of the VAT table
      shows the raw values "mixed" and "unknown" in every language.

Missing app features (noted as still open under S13):

- [x] **S28. Restore from a backup** in the desktop app.
      Result: *Restore…* in the toolbar (also without an open archive): choose the backup,
      which is verified at once (only the archive's files, SQLite integrity, a known schema
      version, every original's SHA-256, read from the zip without unpacking); choose a new
      or empty folder or an archive; an archive is replaced only after a confirmation that
      names the folder and both document counts. The library stages the backup next to the
      target, checks it again, audits `restored` and swaps by renaming; the replaced
      archive is kept unchanged as `<name>.before-restore-<time>`; a folder with other
      files is never used; on failure nothing changes (D42). The open archive is closed
      before it is replaced and the restored one opened. `mtax archive restore <zip>
      <dir> [--replace]`. Backups now include `profile.json`. 21 new texts in all 14
      languages (docs/translations/s28-restore.md, reviewed in s28-review.md); tests: RestoreTests
      (round trip, foreign, damaged, newer version, safety copy, failure after unpacking),
      RestoreFlowTests (desktop), the confirmation in ClippedTextTests.
- [x] **S29. Edit line items** (invoice positions) in the desktop app.
      Result: below the fields of the review page one card per line (description,
      quantity, unit price, VAT rate 19/7/0 %/none, line total, purpose), *Add line*,
      *Delete*, warnings while editing (quantity × unit price ≠ line total, the lines match
      neither net nor gross total, their VAT ≠ the document's) and errors that block
      *Confirm* (unreadable value, a line without a total); *Undo edits* restores the
      stored lines. Saved with the other corrections: the extraction stays as read, one
      audit entry lists every added, edited (before/after) and deleted line; a purpose per
      line in `documents.line_purposes_json` (migration 0002). The tax draft splits a
      document with corrected lines by purpose and VAT rate, shares rounded to the
      document's totals (a mixed receipt is no longer left out once its lines have
      purposes; private lines are left out with a warning) (D43). `mtax archive lines <dir>
      <id> [--edit n:col=value] [--add col=value;…] [--delete n]`. 23 new texts in all 14
      languages (docs/translations/s29-line-items.md, reviewed in s29-review.md); tests:
      LineItemTests (unit), the archive integration test, LineItemFlowTests (desktop), the
      line section in ClippedTextTests.
- [x] **S30. Profile editor** in the desktop app.
      Result: a *Profile* tab: one card per list of `profile.json` (names, IBANs, VAT IDs,
      tax numbers; one entry per line), checked on every edit: errors block *Save profile*
      (a name without a letter, an IBAN with wrong check digits, a VAT ID that is not one,
      a German one with a wrong check digit, a tax number with letters), warnings do not
      (empty profile, no name, an entry twice, a tax number without 10–13 digits); *Undo
      edits*; without a profile the page says so and creates one. `ArchiveService.SaveProfile`
      normalizes and writes the file (renamed over the old one), audits `profile_saved`
      (before/after), uses the new profile at once and classifies every unreviewed, in-scope
      document again: where the class stays and subtype, direction or review reasons change,
      classification, direction, risk and named copy follow (`profile_applied`); fields and
      reviewed documents stay (D44). Every page is refreshed after saving. `mtax archive
      profile <dir> [--name …] [--iban …] [--vat-id …] [--tax-number …]`. The profile model
      itself is unchanged (no Kleinunternehmer status or business shares: nothing reads them
      yet). 25 new texts in all 14 languages (docs/translations/s30-profile.md, reviewed
      in s30-review.md); tests: ProfileTests (unit), the archive integration test, ProfileFlowTests
      (desktop), the profile page in ClippedTextTests; README screenshots rendered again
      (the new tab) with a new `profile.png`.

Found while doing S24–S27 (asked on 2026-12-29; each committed and pushed when done):

- [x] **S31. VAT rate values untranslated**: the "Satz" column of the tax draft's VAT table
      shows the raw words "mixed" and "unknown" in every language (`VatLineRow` in
      `TaxDraftViewModel.cs`); translate them in all 14 catalogues, with a review agent.
      Result: `Display.DraftRate` maps "mixed"/"unknown" to `DraftRateMixed`/`DraftRateUnknown`
      (numeric rates such as "19%" stay as in the German draft); the search for other raw
      values found one more, the mapping status ("unreviewed") in the draft's note, now
      `Display.MappingStatus` (`DraftMappingReviewed`/`DraftMappingUnreviewed`). 4 new texts in
      all 14 languages and the Arabic `RestoreTargetNotEmpty` in the polite form
      (docs/translations/s31-vat-rates.md, reviewed in s31-review.md); test in ViewModelTests; tax-draft-de.png rendered
      again (tax-draft.png unchanged: same English words).
- [x] **S32. Desktop tests that may test nothing**: in `WorkflowTests` and
      `MainWindowTests.A_missing_archive_folder_choice_changes_nothing`,
      `session.Dispatch(async () => {...})` returns no value, binds to `Dispatch<Task>` and
      stops at the first await, so the assertions after it probably never run; check the
      `session.Dispatch` uses in `LocalizationTests` too. Make the lambdas return a value and
      fix whatever failures then show.
      Result: confirmed (an `Assert.Fail` after the await passed); three tests were affected:
      `WorkflowTests`, `MainWindowTests.A_missing_archive_folder_choice_changes_nothing` and
      `LocalizationTests.Switching_the_language_with_an_open_archive_keeps_the_edits`. Once they
      really ran, two failed on stale expectations, not app bugs: the import status ("4 added,
      0 already" instead of the app's "Added: 4, already in the archive: 0, failed: 0.") and a
      German warning that never existed ("Die Steuerzuordnung…" instead of "Das EÜR-Schema ist
      ungeprüft…"). All 10 scenarios now go through `session.Run` (`Scenario` in
      `TestSupport.cs`), which waits for the whole scenario; `TestSourceTests` fails on any
      other `Dispatch` call in the desktop tests. No app changes.
- [x] **S33. Copies counted instead of the original**: a degraded copy is still counted
      instead of its clean parent (v5 validation: VAT read as 7,846 EUR on a 9.33 EUR gross,
      input VAT error 95.3 %; v5 test: 529 EUR of the input VAT error; S22: a "6,50." copy
      counted next to its original).
      Result: the copy was never grouped with its original. The evidence pair weights are
      counted on annotation fields, where a copy never differs, so one field misread by OCR
      ("49,33" read as 9.33; "26/603" for "26/693" in S22; "G5" for "GS") vetoed the pair;
      the lone copy then took the transfer by its number, the original became "no payment
      found", and the draft counted the copy's VAT unchecked. Fixed (D45): a number or gross
      one OCR misread off (dropped, added or confusable character; not consecutive numbers,
      not a cancellation's sign) is no evidence when the rest of the pair agrees, nor an
      issuer when number, gross and date are equal; the copy whose amounts agree counts
      first; a VAT above 30 % of the net or negative is never counted (gross with VAT
      unknown, flagged by the existing warning; no new UI text). No model retrained (refitted
      reconciler identical). corpus-v5 input VAT error: `validation` 95.34 → 0.22 %,
      `validation_unseen_template` 0.30 → 0.30 %, `calibration` 0.26 → 0.12 %, train
      0.40 → 0.12 %; `validation` output VAT 3.79 → 0.00 %, gross 2.09 → 1.75 %; grouping
      misses (all draft classes) 6 → 2 / 5 → 4 / 6 → 1 / 88 → 63, no false pair. corpus-v5
      test re-evaluated (test already used): input VAT 8.38 → 4.97 % (copies 529 → 56 EUR),
      output VAT 8.73 → 7.58 %, gross 6.09 % unchanged. The VAT check also applies to the
      truth draft (generator hard cases printing an impossible VAT). Left: copies with two
      misread characters or a misread year, partly read issuer names without a number.
- [x] **S34. Combined payments on unseen layouts**: on the corpus-v5 test, combined payments
      are found only 55.6 % (pipeline) / 66.7 % (annotation fields), against about 95 % on
      corpus-v4; 28 of the 31 missed pairs are on test_unseen_template.
      Result: the sum search (D28), not reading. A combined transfer pays a new invoice with
      an old one (generator: up to 286 days apart), but parts were linked only within 180
      days; with a reference the new invoice still took the transfer by its number, on the
      held-out compact statement (no reference column) both parts were lost. Also:
      instalments of another invoice of the customer took a part (searched first), and an
      undated invoice was never a part. Shown on `calibration` (68.2 %), `train`, a new
      `reconcile eval --without-references` proxy and a fresh 1,230-document proxy corpus
      with compact statements (`artifacts/s34/proxy`, shipped models). Fixed (D46): parts
      of a combined transfer up to 366 days old, combined searched before instalments,
      undated evidence in sums; no model retrained, no new UI text. Combined payments,
      annotation / pipeline fields: `calibration` 68.18 / 68.18 → 100 / 100 %, train
      90.98 / 86.33 → 97.54 / 94.87 %, `validation` and `validation_unseen_template` 100 %
      unchanged; without references calibration 54.55 → 100 %, train 83.61 / 79.49 →
      97.54 / 96.58 %; corpus-v4 leave-family-out 91.63 / 88.79 → 98.68 / 95.52 %; compact
      proxy 85.71 → 100 % (false pairs 17 / 18 → 1 / 2); no false pair added elsewhere. Tax
      draft output VAT calibration 1.30 → 0.00 %, train 1.77 → 0.00 %. corpus-v5 test
      re-evaluated (test already used): combined 66.67 → 98.93 % (annotation), 55.56 →
      61.11 % (pipeline; test_unseen_template 39.13 → 45.65 %), payment recall 92.14 →
      92.43 % (pipeline), output VAT 7.58 → 1.16 %, gross 6.09 → 5.79 %. Left: the pipeline
      gap on test_unseen_template, which no non-test split or proxy reproduces (needs a new
      proxy or corpus); anchors whose amount is not read.
- [x] **S35. Compact statements rejected**: on the corpus-v5 test, 18.3 % of the compact
      bank statements (`statement_compact`) are rejected as out of scope by the similarity
      (corpus-v4: 6.4 %).
      Result: the pooled threshold, not the similarity. D36 keeps 95 % of all in-scope
      train documents scored against other layout families, but bank statements are the
      least alike class (half of their word weight is party names; a statement in a known
      layout from another world scores about 0.37), so statements and receipts took most of
      the 5 % (held-out `statement_boxed` 8.6 %, `receipt_quittung` 15.0 %); the compact
      layout (no reference column, few label words) sits at the statements' lower edge.
      Shown on the S34 compact proxy (8 of 91 rejected, shipped models), leave-family-out on
      corpus-v5 train and its tuning unknowns. Fixed (D47): a threshold per predicted class,
      the 95 % quantile of the class's own leave-family-out scores, never above the pooled
      one (bank statements 0.2807, receipts 0.2727). Classifier retrained
      (`train_classifier.py --fusion`, weights byte-identical; `m2-684ba254e987`),
      calibration refitted; no new UI text. Compact proxy rejected 8.79 → 5.49 %, proxy
      in-scope accepted 96.68 → 97.68 %; held-out train families 4.69 → 3.11 %; held-out
      classes 92.97 % and tuning unknowns 99.68 % (similarity alone 90.38 %) unchanged;
      in-scope accepted `calibration` 98.37 → 98.86 %, `validation` 97.45 % and
      `validation_unseen_template` 97.76 % unchanged. corpus-v5 test re-evaluated (test
      already used): compact statements rejected 18.27 → 7.69 %, in-scope accepted
      97.56 → 98.37 %, unknowns rejected 100 % (similarity alone 82.05 %) unchanged, open
      set 97.29 → 98.02 %, tax draft gross 5.79 → 5.68 %. Left: compact statements whose
      similarity is below even the statement threshold (5 of 91 on the proxy).
- [x] **S36. Mixed-use purchases**: goods used partly for business and partly privately are
      read as a single purpose (corpus-v5 test: 1,664 EUR of the input VAT error; v4: 634 EUR).
      Result: the purpose head, not the draft. The generator gives every electronics
      purchase the purpose `mixed` (a private share of 20–50 % in the transaction only, never
      on the document); both drafts leave `mixed` out "to split by hand", but the head learns
      purposes from issuers and layouts and read a laptop in a hotel receipt layout as
      accommodation, so the pipeline counted it in full. Shown on the S34 proxy (29 of 76
      `mixed` invoices and receipts misread, 3,680 EUR of input VAT); the corpus-v5 non-test
      splits know their issuers and show no error. Nor could a user count only a business
      share. Fixed (D48): `MixedUseGoods` sets the purpose `mixed` on purchases that name
      goods used privately too (laptop, PC, phone, monitor, hard disk, printer, camera, audio
      interface …) with the review reason `mixed_use`; a per-document business share in whole
      percent, entered in review or with `mtax archive correct --business-share` (migration
      0003, audited), makes the draft count only that share of net and VAT (below 10 % no
      Vorsteuer, § 15 Abs. 1 Satz 2 UStG, the share of the gross as cost; 0 % private); a
      `mixed` document still needs line purposes, without a share it stays out, flagged. No
      model retrained. Proxy: mixed read 47 → 75 of 76, wrongly mixed 3 → 3, input VAT error
      46.67 → 34.45 % (mixed-use part 3,680 → 0 EUR); corpus-v5 `validation`,
      `validation_unseen_template`, `calibration`, train unchanged (no document wrongly
      mixed). corpus-v5 test re-evaluated (test already used): mixed-use part 1,664 → 2 EUR,
      input VAT 4.94 → 0.27 %, gross 5.68 → 3.29 %, purpose accuracy 96.57 → 97.67 %. 7 new
      texts in all 14 languages (docs/translations/s36-mixed-use.md, reviewed in s36-review.md);
      tests: MixedUseTests (unit), archive and classification integration tests,
      BusinessShareFlowTests (desktop), the business share in ClippedTextTests; screenshots
      unchanged (no screenshotted view shows the field). Left: a share per line, a document
      purpose next to the share; the proxy's remaining input VAT error (copies left in two
      groups 5,559 EUR, two payments not found 3,622 EUR).

Found while doing S28–S36 (asked on 2026-12-29; each committed and pushed when done):

- [ ] **S37. Combined payments on unseen layouts with pipeline fields**: on the corpus-v5 test
      (re-evaluated), combined payments on test_unseen_template are found only 45.65 % with
      pipeline fields, against 100 % with annotation fields. Neither the non-test splits nor
      the S34 compact proxy reproduce it, so the cause needs a new corpus (corpus-v6, whose
      test split is still unused) or another proxy; never tune on a used test split.
- [ ] **S38. Remaining errors on the S34 proxy** (`artifacts/s34/proxy`): after S36 the
      input VAT error there is 34.45 %, mostly copies still left in two groups (5,559 EUR)
      and two payments not found (3,622 EUR). Find out why S33's misread-copy rules and the
      payment search miss them (e.g. two misread characters, a misread year, partly read
      issuer names, policy numbers differing by 2/3) and fix it without false pairs.
- [ ] **S39. A clear error for a VAT rate that is not allowed**: a readable rate other than
      0/7/19 % on a euro document (e.g. 5 %) gets only the generic `LineErrorInvalid` text;
      say that only 0 %, 7 % or 19 % are allowed. New text in all 14 catalogues, with a
      review agent.
- [ ] **S40. README screenshots of the restore flow**: the screenshots don't show the
      *Restore* button (S28); render them again (EN and DE) so the backup/restore part of the
      README shows it.
