# D37: One self-contained folder per platform with both executables and the models

**Context.** The application ran only from a checkout (`dotnet run`), and the CLI found
its models through the repository root (`MusicianTax.slnx`). TODO.md S17 asked for
packages per platform like the sibling project hajde-ano: `dev/publish.py` with `--rid`
and `--self-test`, a release workflow with a build matrix, Git LFS caching and macOS
signing and notarization. hajde-ano ships one GUI executable as a single file; this
project has two front ends (`mtax-desktop` and `mtax`) on the same libraries and ships
about 53 MB of models.

**Decision.**
- `dev/publish.py` publishes both projects self-contained per runtime identifier
  (linux-x64; win-x64, win-arm64; osx-arm64, osx-x64) and merges them into one folder.
  Not single files: the two executables share the .NET runtime and the native libraries
  (ONNX Runtime, PDFium, SQLite, Skia, HarfBuzz), which takes the Linux archive from
  138 MB (two single files) to 90 MB, and nothing is extracted to the home directory at
  start. A file both publish outputs contain must be byte-identical, else the merge fails
  (e.g., if the projects ever resolve different package versions). A restore for a
  runtime identifier adds a section to every `packages.lock.json`; the script puts the
  lock files back afterwards (the lock files pin the portable graph for CI's locked
  restore; the runtime-specific packages follow from the same central versions).
- The package holds `models/` (all shipped models with their READMEs), `mappings/`, the
  fonts with their licenses, `LICENSE.txt` and `THIRD_PARTY_NOTICES.md`. Windows: zip of
  the folder. Linux: tar.gz with the icon theme sizes and `install-desktop-entry.sh`
  (writes a menu entry and icons under `~/.local/share` only). macOS: zipped
  `Musician Tax Assistant.app`, executables and runtime in `Contents/MacOS`, models,
  mapping and notices in `Contents/Resources`.
- Both executables look for models next to themselves, then in `../Resources` (macOS
  bundle), then above the working directory (a checkout):
  `ModelPaths.ApplicationSearchDirs`. The CLI no longer needs a checkout for the model
  defaults; the tax mapping is found next to the models (`ModelPaths.MappingNextTo`).
- The icons come from `dev/icon`, which with `--package` also writes `icon.icns` (PNG
  entries, written directly, no external tool or network) and `icon-<n>.png` for the
  hicolor sizes 16–512. They are rendered at packaging time and not kept in Git.
- `--self-test` starts the package of the current machine before archiving it, from a
  temporary working directory outside the checkout: `mtax-desktop --self-test` (new; no
  window: reads every catalogue, finds models and mapping next to itself, loads the
  models, draws a synthetic PDF with PDFium, reads it with OCR, adds it to a temporary
  archive, loads Skia and HarfBuzz), `mtax --version` (new; prints the models directory)
  and `mtax classify file` on a fixture PDF. Both executables must report the package's
  own `models/`.
- `.github/workflows/release.yml` mirrors hajde-ano: packaging matrix on ubuntu-latest,
  windows-latest and macos-15-intel (the arm64 runners are often out of capacity; the
  osx-arm64 bundle is cross-published there and not self-tested), Git LFS cache, packages
  attached to the release, then a job that signs with the Developer ID, notarizes and
  staples the macOS apps. All the files in `Contents/MacOS` are signed with the Developer
  ID, not only the native ones, as Gatekeeper otherwise rejects the app although Apple
  notarized it. Unlike hajde-ano, the notarization job is skipped with a warning
  while the signing secrets are not set. CI runs the publish self-test on all three
  operating systems.

**Consequences.** The packages work offline and need no installer or administrator
rights. They are large (the runtime, Avalonia and ONNX Runtime dominate; trimming is off
because Avalonia and the JSON serialization use reflection). Windows packages are not
Authenticode-signed (SmartScreen warns); the macOS packages built outside of the release
workflow are only ad-hoc signed (on macOS) or unsigned (cross-built on Linux) and must be
notarized before Gatekeeper accepts them. The ingestion worker process for untrusted
files (§7.3.7) is still open.
