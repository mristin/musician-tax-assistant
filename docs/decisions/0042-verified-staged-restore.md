# D42: A restore is verified first, staged next to the target and swapped in by renaming; a replaced archive is kept

Date: 2026-12-29 (S28).

**Context.** The archive library could restore a backup only into an empty folder, and it
checked the database and the originals only after it had unpacked them there: a damaged
or foreign backup left a half-filled folder behind. The desktop application had no
restore at all (open under S13). A user restores when something has gone wrong, often
over the archive they work in, so the restore must not make things worse: it must not
replace a good archive with a bad backup, must not leave a mix of both, and must not lose
the archive it replaces. Backups also lacked `profile.json`, so a restored archive could
no longer tell income from expenses.

**Decision.**
- **Verify before touching anything** (`ArchiveStore.VerifyBackup`). The zip holds only
  `archive.db`, `profile.json`, `originals/<file>` and `named/<file>` (anything else, a
  path with `..`, or a file that is not a zip: *not a backup*). The database is extracted
  to a temporary folder and opened read-only as immutable: `PRAGMA integrity_check`, the
  archive's tables, `PRAGMA user_version` between 1 and the newest migration (newer:
  refused with both versions; older: migrated after unpacking, as `Open` does). Every
  original is hashed from the zip stream and compared with the database. The desktop
  checks the backup right after it is chosen, before asking for a folder.
- **Targets.** A new or empty folder is used directly. An archive (`archive.db` present)
  is replaced only on request (`--replace`; in the desktop after a confirmation that names
  the folder, both document counts and the safety copy). A folder with other files is
  never used, with or without the request.
- **Stage, then swap.** The backup is unpacked into `.<name>.restoring-<time>` next to the
  target (same parent, so the same file system and renames are cheap), opened, checked
  again on disk, and the restore is written to *its* audit log (`restored` with the
  backup's file name, the document count, the schema version and the safety copy's
  name). The current archive is then renamed to `<name>.before-restore-<yyyyMMdd-HHmmss>`
  (local time; `-2`, `-3` … if taken), the staging folder renamed to the target, and on a
  failure of that last rename the safety copy is renamed back. On any earlier failure the
  staging folder is deleted and the target was never touched.
- **The safety copy is the old folder itself**, unchanged, not a zip: nothing is copied
  (fast for large archives), nothing is lost (files outside the archive's folders too),
  and it can be opened as an archive at once. The user deletes it when satisfied.
- **Errors in the interface language.** Refusals are a `BackupException` with a
  `BackupProblem` (not a backup, newer version, damaged database, damaged original with
  its document ID, target not empty, target is an archive); the desktop maps them to
  texts. The CLI prints the message and exits with 1.
- **Desktop.** *Restore…* next to *Back up…*, usable without an open archive. If the
  target is the open archive, its session is closed before the restore (the folder cannot
  be renamed on Windows while SQLite holds it) and opened again if the restore fails.
  Afterwards the restored archive is opened and the status line names the safety copy.

**Rejected.**
- *Restore in place, file by file*: a failure halfway leaves a mix of old and new.
- *Copy the current archive into a zip before replacing it*: slow and doubles the disk
  space for large archives, and a failure while writing that zip is one more way to fail.
- *Delete the old archive after a successful restore*: a backup that is valid but older
  than expected would silently lose the newer work.
- *Verify only after unpacking* (the old behaviour): needs the disk space first and leaves
  a folder behind on failure.
- *A manifest file with hashes in the zip*: the database already records every original's
  SHA-256; the named copies are derived and can be made again. Old backups keep working.

**Consequences.** A restore needs free space for one unpacked archive next to the target.
The two renames are not one atomic operation: between them the target folder briefly does
not exist, and a crash exactly then leaves the old archive in the safety copy and the
restored one in the hidden staging folder (both complete). Safety copies accumulate until
the user deletes them. Backups now include `profile.json`; backups without it restore as
before, without a profile.
