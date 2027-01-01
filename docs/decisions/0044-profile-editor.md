# D44: The profile is edited through the library; saving it decides unreviewed documents again

Date: 2026-12-29 (S30).

**Context.** The user profile (`profile.json` in the archive: names, IBANs, VAT IDs, tax
numbers; `UserProfile`, schema `profile.schema.json`) is what tells income from expenses:
the classifier compares an e-invoice's seller with it, and its mentions on a page become
features of the subtype head (D19). Without one, an invoice gets the direction `unknown`
and the review reason `no_profile`. Until now the user had to write the JSON by hand; the
desktop app read it only when an archive was opened, and nothing checked it. The common
order of events is to import first and notice the missing profile afterwards, so a profile
that only applied to later imports would leave every document already imported without a
direction.

**Decision.**
- **One library call saves.** `ArchiveService.SaveProfile(profile)` checks the entries
  (`ProfileEditing.Check`), writes `profile.json` (normalized; into a temporary file that is
  renamed over the old one), audits `profile_saved` with the profile before and after and
  the warnings, and uses the new profile from then on (`ArchiveService.Profile`). The
  desktop app and `mtax archive profile` both call it.
- **Errors block saving**: a name without a letter; an IBAN with wrong check digits,
  length or characters; a VAT ID that is not a country code and 2–12 letters or digits
  with at least one digit (a German one must be `DE` and 9 digits with a valid check
  digit); a tax number with anything but digits, spaces, `/` and `-`. **Doubts are
  warnings**: an empty profile, no name, an entry given twice (letters and digits compared
  case-insensitively, as the classifier compares them; saved once), a tax number without
  the 10 to 13 digits of a Steuernummer. Entries are trimmed and NFC-normalized
  (`UnicodeNormalizer`), runs of white space become one space, IBANs are stored in groups
  of four, VAT IDs without spaces in upper case.
- **Unreviewed documents are decided again.** After saving, every unreviewed document that
  is not out of scope is classified again from its stored ingestion with the new profile.
  If the classifier keeps the stored class and decides another subtype, direction or set
  of review reasons, the new classification is stored with the classifier version, the
  direction, the risk and the named copy (Einnahme/Ausgabe) follow, and the change is
  audited per document as `profile_applied` (subtype and direction before and after). The
  fields stay as read. Reviewed documents are never changed: the user confirmed them. A
  document whose class the classifier would no longer choose (the user set it, or the new
  scores disagree) is left for review as it is.
- **Desktop.** A *Profile* tab after the audit log: one card per list (one entry per line,
  values left to right in every language), the error of each list under its card, the
  warnings and *Save profile* / *Undo edits* below; checked on every edit; *Save* is
  disabled while an entry has an error or nothing changed. Without a profile the page says
  so and the same form creates one. After saving, the queue, payments, tax draft and audit
  log are read again. **CLI**: `mtax archive profile <dir>` prints the profile and its
  warnings; `--name`, `--iban`, `--vat-id`, `--tax-number` (each repeatable) replace that
  list, an empty value empties it.

**Rejected.**
- *Applying the profile only to later imports*: the documents imported before the profile
  existed (usually all of them) would keep `unknown` and need a class decision each.
- *Extracting the fields again as well*: the extractor also sees the profile, but a new
  extraction would discard values the user may already have looked at, and a changed
  extraction is a much larger change to an unreviewed document than its direction.
- *Changing reviewed documents*: their direction was confirmed by the user, who can still
  change the class of one in review.
- *More tax facts in the profile* (Kleinunternehmer status, professions, business-use
  shares): nothing in the pipeline or the draft reads them yet (no tax threshold is
  encoded, §7.11), so fields for them would only suggest a precision the draft does not
  have. The schema stays as it is; such fields come with the feature that uses them.

**Consequences.** `profile.json` keeps its schema; backups already include it (D42).
Saving a profile can change the direction, risk and named copy of many unreviewed
documents at once; each change is in the audit log. Classifying every unreviewed document
again costs a few milliseconds per document (no OCR). The profile file and the audit entry
are not one transaction: if the audit fails after the file was written, the new profile is
in use without its `profile_saved` entry.
