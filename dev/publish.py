#!/usr/bin/env python3
"""
Publish and package the self-contained desktop application and the command line.

Produces, in the output directory (``artifacts/`` by default):

* ``MusicianTaxAssistant-<version>-win-x64.zip`` (and ``win-arm64``): portable folder,
* ``MusicianTaxAssistant-<version>-osx-arm64.zip`` (and ``osx-x64``): zipped
  ``Musician Tax Assistant.app`` bundle,
* ``MusicianTaxAssistant-<version>-linux-x64.tar.gz``: portable folder, with the icons and
  a script that adds the application to the menu of the user.

Every package holds both executables, ``mtax-desktop`` (the window) and ``mtax`` (the
command line), published self-contained into one folder so that they share the .NET
runtime and the native libraries, next to the shipped models, the tax mapping, the fonts
and the license notices; nothing needs to be downloaded. The icons come
from ``dev/icon`` (rendered at packaging time). With ``--self-test``, the package for this
machine is started headless before it is archived (see ``SelfTest.cs`` of the desktop
application).
"""

import argparse
import contextlib
import dataclasses
import filecmp
import io
import os
import pathlib
import platform
import plistlib
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import zipfile
from typing import Dict, Iterator, List, Optional

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

from dotnet_env import dotnet_env

APP_NAME = "Musician Tax Assistant"
PACKAGE_NAME = "MusicianTaxAssistant"
DESKTOP_EXE = "mtax-desktop"
CLI_EXE = "mtax"
BUNDLE_ID = "ch.ristin.musician-tax-assistant"
ICON_NAME = "musician-tax-assistant"

RIDS = ["win-x64", "win-arm64", "osx-arm64", "osx-x64", "linux-x64"]

#: Files the application needs at run time, relative to the data folder of a package
#: (next to the executables; ``Contents/Resources`` in a macOS bundle).
REQUIRED_DATA = [
    "models/doc-classifier/model.json",
    "models/doc-classifier/svm_class.npy",
    "models/field-extractor/model.json",
    "models/field-extractor/model.onnx",
    "models/calibration/model.json",
    "models/reconciler/model.json",
    "models/ppocr-v5-latin/det.onnx",
    "models/ppocr-v5-latin/rec.onnx",
    "models/ppocr-v5-latin/dict.txt",
    "mappings/de/euer-2026.json",
]


@dataclasses.dataclass(frozen=True)
class Published:
    """The two published executables of one runtime identifier, merged into one folder."""

    #: Folder with mtax-desktop, mtax and the files they carry (e.g., fonts/).
    folder: pathlib.Path
    desktop: pathlib.Path
    cli: pathlib.Path


@dataclasses.dataclass(frozen=True)
class Staged:
    """A package laid out on disk, ready to be self-tested and archived."""

    #: The folder that goes into the archive (the portable folder or the .app bundle).
    root: pathlib.Path
    #: Where the executables are.
    bin_dir: pathlib.Path
    #: Where models/ and mappings/ are.
    data_dir: pathlib.Path


def native_rid() -> str:
    """Guess the runtime identifier of this machine."""
    machine = platform.machine().lower()
    arch = "arm64" if machine in ("arm64", "aarch64") else "x64"
    if sys.platform == "win32":
        return f"win-{arch}"
    if sys.platform == "darwin":
        return f"osx-{arch}"
    return f"linux-{arch}"


def default_version(repo_root: pathlib.Path) -> str:
    """Read the version from Directory.Build.props."""
    text = (repo_root / "Directory.Build.props").read_text(encoding="utf-8")
    match = re.search(r"<Version[^>]*>([^<]+)</Version>", text)
    if match is None:
        raise RuntimeError("Expected a <Version> in Directory.Build.props")
    return match.group(1).strip()


def run(cmd: List[str], cwd: pathlib.Path) -> None:
    """Run the command and fail loudly."""
    print("Executing:", " ".join(cmd), flush=True)
    subprocess.check_call(cmd, cwd=str(cwd), env=dotnet_env())


def run_captured(cmd: List[str], cwd: pathlib.Path) -> str:
    """Run the command, echo its output and fail loudly; return the standard output."""
    print("Executing:", " ".join(cmd), flush=True)
    result = subprocess.run(
        cmd,
        cwd=str(cwd),
        env=dotnet_env(),
        check=False,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    print(result.stdout, end="", flush=True)
    print(result.stderr, end="", file=sys.stderr, flush=True)
    if result.returncode != 0:
        raise RuntimeError(
            f"{cmd[0]} failed with exit code {result.returncode}\n"
            f"{result.stdout[-1500:]}\n{result.stderr[-1500:]}"
        )
    return result.stdout


def print_utf8() -> None:
    """
    Print UTF-8 whatever the locale is.

    Python on Windows encodes redirected output with the ANSI code page, which lacks
    characters that the executables print (e.g., arrows).
    """
    for stream in (sys.stdout, sys.stderr):
        if isinstance(stream, io.TextIOWrapper):
            stream.reconfigure(encoding="utf-8", errors="replace")


@contextlib.contextmanager
def lock_files_preserved(repo_root: pathlib.Path) -> Iterator[None]:
    """
    Put the NuGet lock files back as they were after publishing.

    A restore for a runtime identifier adds a section for it to the packages.lock.json of
    every project involved. The lock files of the repository pin the portable graph
    (CI restores in locked mode); the versions of the runtime-specific packages follow
    from the same central versions (Directory.Packages.props), so the added sections are
    noise in the working tree.
    """
    saved: Dict[pathlib.Path, bytes] = {}
    for top in ("src", "tests", "dev"):
        for path in (repo_root / top).rglob("packages.lock.json"):
            if not any(part in ("bin", "obj") for part in path.parts):
                saved[path] = path.read_bytes()
    try:
        yield
    finally:
        for path, content in saved.items():
            if path.read_bytes() != content:
                path.write_bytes(content)


def exe_name(name: str, rid: str) -> str:
    """Add .exe on Windows."""
    return name + (".exe" if rid.startswith("win") else "")


def dotnet_publish_project(
    repo_root: pathlib.Path,
    project: pathlib.Path,
    rid: str,
    version: str,
    target: pathlib.Path,
) -> None:
    """Publish a self-contained executable for the runtime identifier."""
    if target.exists():
        shutil.rmtree(target)
    run(
        [
            "dotnet",
            "publish",
            str(project),
            "--configuration",
            "Release",
            "--runtime",
            rid,
            "--self-contained",
            "true",
            "--output",
            str(target),
            # NOTE (mristin):
            # Not a single file: the two executables share the runtime and the native
            # libraries in one folder, which halves the package, and nothing is extracted
            # to the home directory at start.
            "-p:PublishSingleFile=false",
            "-p:PublishTrimmed=false",
            "-p:DebugType=none",
            "-p:PublishDocumentationFile=false",
            "-p:PublishReferencesDocumentationFiles=false",
            f"-p:Version={version}",
        ],
        cwd=repo_root,
    )
    for pdb in target.rglob("*.pdb"):
        pdb.unlink()


def merge_into(source: pathlib.Path, target: pathlib.Path) -> None:
    """Copy the files of source into target; a file present in both must be identical."""
    for path in sorted(source.rglob("*")):
        if path.is_dir():
            continue
        dest = target / path.relative_to(source)
        if dest.exists():
            if not filecmp.cmp(path, dest, shallow=False):
                raise RuntimeError(
                    f"The desktop application and the command line both publish "
                    f"{dest.relative_to(target)}, but differently"
                )
            continue
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, dest)


def dotnet_publish(
    repo_root: pathlib.Path, rid: str, version: str, out: pathlib.Path
) -> Published:
    """
    Publish both executables of the runtime identifier and merge them into one folder.

    The files they share (the runtime, the libraries of this repository, the NuGet
    packages and their native libraries) must be identical; the merge fails otherwise,
    e.g., if the two projects ever resolve different versions of a package.
    """
    base = out / "publish" / rid
    desktop_dir = base / "desktop"
    cli_dir = base / "cli"
    dotnet_publish_project(
        repo_root,
        repo_root / "src" / "MusicianTax.Desktop" / "MusicianTax.Desktop.csproj",
        rid,
        version,
        desktop_dir,
    )
    dotnet_publish_project(
        repo_root,
        repo_root / "src" / "MusicianTax.Cli" / "MusicianTax.Cli.csproj",
        rid,
        version,
        cli_dir,
    )

    merged = base / "merged"
    if merged.exists():
        shutil.rmtree(merged)
    merged.mkdir(parents=True)
    merge_into(desktop_dir, merged)
    merge_into(cli_dir, merged)
    # Privacy: the runtime's crash-dump writer is never needed (and a dump could hold
    # document text); see also the crash handlers of both executables.
    for dump_tool in ("createdump", "createdump.exe"):
        (merged / dump_tool).unlink(missing_ok=True)

    desktop = merged / exe_name(DESKTOP_EXE, rid)
    cli = merged / exe_name(CLI_EXE, rid)
    for exe in (desktop, cli):
        if not exe.exists():
            raise RuntimeError(f"Expected the published executable {exe}")
    return Published(folder=merged, desktop=desktop, cli=cli)


def render_icons(repo_root: pathlib.Path, out: pathlib.Path) -> pathlib.Path:
    """Render the icons with dev/icon (SVG, PNG sizes, ICO and ICNS)."""
    icons = out / "icon"
    if icons.exists():
        shutil.rmtree(icons)
    run(
        [
            "dotnet",
            "run",
            "--project",
            str(repo_root / "dev" / "icon"),
            "--configuration",
            "Release",
            "--",
            str(icons),
            "--package",
        ],
        cwd=repo_root,
    )
    icns = icons / "icon.icns"
    if not icns.exists() or icns.read_bytes()[:4] != b"icns":
        raise RuntimeError(f"Expected an ICNS file at {icns}")
    return icons


def is_lfs_pointer(path: pathlib.Path) -> bool:
    """Check whether the file is a Git LFS pointer instead of the content."""
    with path.open("rb") as fid:
        return fid.read(40).startswith(b"version https://git-lfs")


def add_data(
    repo_root: pathlib.Path, data_dir: pathlib.Path, bin_dir: pathlib.Path
) -> None:
    """Add the models, the tax mapping and the license notices."""
    shutil.copytree(repo_root / "models", data_dir / "models")
    shutil.copytree(repo_root / "mappings", data_dir / "mappings")
    for relative in REQUIRED_DATA:
        path = data_dir / relative
        if not path.exists():
            raise RuntimeError(f"Expected {relative} in the package")
    for path in (data_dir / "models").rglob("*"):
        if path.is_file() and is_lfs_pointer(path):
            raise RuntimeError(
                f"{path.relative_to(data_dir)} is a Git LFS pointer; "
                "run git lfs install && git lfs pull"
            )
    shutil.copy(repo_root / "LICENSE", data_dir / "LICENSE.txt")
    shutil.copy(
        repo_root / "THIRD_PARTY_NOTICES.md", data_dir / "THIRD_PARTY_NOTICES.md"
    )
    # The fonts (of the command line's document generator) keep their licenses next to
    # them.
    fonts = bin_dir / "fonts"
    if not fonts.is_dir():
        raise RuntimeError(f"Expected the published fonts in {fonts}")
    for license_file in sorted((repo_root / "assets" / "fonts").glob("LICENSE-*.txt")):
        shutil.copy(license_file, fonts / license_file.name)


def zip_folder(source: pathlib.Path, archive: pathlib.Path) -> None:
    """Zip the folder (including the folder itself), preserving executable bits."""
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as zf:
        for path in sorted(source.rglob("*")):
            arcname = path.relative_to(source.parent).as_posix()
            if path.is_dir():
                continue
            info = zipfile.ZipInfo.from_file(path, arcname)
            info.compress_type = zipfile.ZIP_DEFLATED
            with path.open("rb") as fid:
                zf.writestr(info, fid.read())


def stage_portable(
    repo_root: pathlib.Path,
    published: Published,
    rid: str,
    icons: pathlib.Path,
    out: pathlib.Path,
) -> Staged:
    """Lay out the portable folder of Windows or Linux."""
    staging = out / "staging" / rid / PACKAGE_NAME
    if staging.parent.exists():
        shutil.rmtree(staging.parent)
    shutil.copytree(published.folder, staging)
    add_data(repo_root, staging, staging)

    if rid.startswith("linux"):
        for exe in (DESKTOP_EXE, CLI_EXE):
            (staging / exe).chmod(0o755)
        # Linux shows window icons through a menu entry; the script installs one.
        icon_dir = staging / "icons"
        icon_dir.mkdir()
        for png in sorted(icons.glob("icon-*.png")):
            shutil.copy(png, icon_dir / png.name)
        shutil.copy(icons / "icon.svg", icon_dir / "icon.svg")
        script = staging / "install-desktop-entry.sh"
        shutil.copy(
            repo_root / "dev" / "packaging" / "linux" / "install-desktop-entry.sh",
            script,
        )
        script.chmod(0o755)
    return Staged(root=staging, bin_dir=staging, data_dir=staging)


def stage_macos(
    repo_root: pathlib.Path,
    published: Published,
    version: str,
    icons: pathlib.Path,
    staging: pathlib.Path,
) -> Staged:
    """Lay out the .app bundle in the staging folder and ad-hoc sign it on macOS."""
    if staging.exists():
        shutil.rmtree(staging)
    bundle = staging / f"{APP_NAME}.app"
    contents = bundle / "Contents"
    macos = contents / "MacOS"
    resources = contents / "Resources"
    resources.mkdir(parents=True)

    # The executables with the runtime and the libraries (and the fonts of the command
    # line, which it looks up next to itself) live in MacOS/. The models and the mapping are data and go to Resources/,
    # where both executables look for them as well (ModelPaths.ApplicationSearchDirs).
    shutil.copytree(published.folder, macos)
    for exe in (DESKTOP_EXE, CLI_EXE):
        (macos / exe).chmod(0o755)
    add_data(repo_root, resources, macos)
    shutil.copy(icons / "icon.icns", resources / f"{ICON_NAME}.icns")

    short_version = version.split("-", maxsplit=1)[0].split("+", maxsplit=1)[0]
    info = {
        "CFBundleName": APP_NAME,
        "CFBundleDisplayName": APP_NAME,
        "CFBundleIdentifier": BUNDLE_ID,
        "CFBundleExecutable": DESKTOP_EXE,
        "CFBundleIconFile": f"{ICON_NAME}.icns",
        "CFBundlePackageType": "APPL",
        "CFBundleShortVersionString": short_version,
        "CFBundleVersion": short_version,
        "LSMinimumSystemVersion": "12.0",
        "NSHighResolutionCapable": True,
        "LSApplicationCategoryType": "public.app-category.finance",
    }
    with (contents / "Info.plist").open("wb") as fid:
        plistlib.dump(info, fid)

    if sys.platform == "darwin":
        # Apple Silicon refuses to run unsigned code; an ad-hoc signature is the minimum.
        # Proper distribution requires a Developer ID signature and notarization (see the
        # job "notarize" in .github/workflows/release.yml).
        identity = os.environ.get("MACOS_SIGN_IDENTITY", "-")
        run(
            [
                "codesign",
                "--force",
                "--deep",
                "--options",
                "runtime",
                "--sign",
                identity,
                str(bundle),
            ],
            cwd=staging,
        )
    else:
        print(
            "Warning: not on macOS; the bundle is not signed and will not start on "
            "Apple Silicon without signing.",
            file=sys.stderr,
        )
    return Staged(root=bundle, bin_dir=macos, data_dir=resources)


def archive_staged(
    staged: Staged, rid: str, version: str, out: pathlib.Path
) -> pathlib.Path:
    """Archive the staged package: zip on Windows and macOS, tar.gz on Linux."""
    if rid.startswith("linux"):
        archive = out / f"{PACKAGE_NAME}-{version}-{rid}.tar.gz"
        with tarfile.open(archive, "w:gz") as tf:
            tf.add(staged.root, arcname=staged.root.name)
        return archive

    archive = out / f"{PACKAGE_NAME}-{version}-{rid}.zip"
    if rid.startswith("osx") and sys.platform == "darwin":
        # ditto keeps the extended attributes and the signature of the bundle.
        run(
            ["ditto", "-c", "-k", "--keepParent", staged.root.name, str(archive)],
            cwd=staged.root.parent,
        )
    else:
        zip_folder(staged.root, archive)
    return archive


def models_line(output: str) -> Optional[pathlib.Path]:
    """Find the line ``models: <dir>`` that both executables print in their smoke tests."""
    for line in output.splitlines():
        if line.startswith("models: "):
            return pathlib.Path(line[len("models: ") :].strip())
    return None


def check_models_inside(output: str, staged: Staged, what: str) -> None:
    """Fail if the executable used models from outside the package (e.g., the checkout)."""
    models = models_line(output)
    if models is None:
        # A Windows GUI executable may have no standard output to capture.
        print(f"Note: {what} did not report its models directory.", file=sys.stderr)
        return
    expected = (staged.data_dir / "models").resolve()
    if models.resolve() != expected:
        raise RuntimeError(f"{what} used the models in {models}, expected {expected}")


def self_test(repo_root: pathlib.Path, staged: Staged, rid: str) -> None:
    """Start the packaged executables headless, outside of the repository."""
    desktop = staged.bin_dir / exe_name(DESKTOP_EXE, rid)
    cli = staged.bin_dir / exe_name(CLI_EXE, rid)
    sample = sorted(
        (repo_root / "tests" / "fixtures" / "synthetic" / "pdf").glob("*.pdf")
    )[0]
    with tempfile.TemporaryDirectory(prefix="mtax-publish-") as tmp:
        cwd = pathlib.Path(tmp)
        output = run_captured([str(desktop), "--self-test"], cwd=cwd)
        check_models_inside(output, staged, DESKTOP_EXE)

        output = run_captured([str(cli), "--version"], cwd=cwd)
        check_models_inside(output, staged, CLI_EXE)

        # The command line with ingestion (PdfPig, PDFium), features and the classifier.
        run_captured(
            [
                str(cli),
                "classify",
                "file",
                str(sample),
                "--out",
                str(cwd / "class.json"),
            ],
            cwd=cwd,
        )
        if not (cwd / "class.json").exists():
            raise RuntimeError("mtax classify file wrote no result")
    print(f"Self-test of the {rid} package passed.", flush=True)


def main() -> int:
    """Execute the main routine."""
    repo_root = pathlib.Path(__file__).resolve().parent.parent

    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument(
        "--rid",
        nargs="+",
        choices=RIDS,
        default=[native_rid()],
        help="Runtime identifiers to publish (default: this machine)",
    )
    parser.add_argument(
        "--version",
        default=default_version(repo_root),
        help="Version to stamp (default: from Directory.Build.props)",
    )
    parser.add_argument(
        "--output",
        type=pathlib.Path,
        default=repo_root / "artifacts",
        help="Output directory",
    )
    parser.add_argument(
        "--self-test",
        action="store_true",
        help=(
            "Before archiving the package for this machine, start its executables "
            "headless to verify the bundled models and native libraries"
        ),
    )
    args = parser.parse_args()

    version = str(args.version).removeprefix("v")
    out: pathlib.Path = args.output.resolve()
    out.mkdir(parents=True, exist_ok=True)

    icons = render_icons(repo_root, out)
    for rid in args.rid:
        with lock_files_preserved(repo_root):
            published = dotnet_publish(repo_root, rid, version, out)

        if rid.startswith("osx"):
            staged = stage_macos(
                repo_root, published, version, icons, out / "staging" / rid
            )
        else:
            staged = stage_portable(repo_root, published, rid, icons, out)

        if args.self_test and rid == native_rid():
            self_test(repo_root, staged, rid)
        elif args.self_test:
            print(f"Note: {rid} is not this machine ({native_rid()}); not self-tested.")

        archive = archive_staged(staged, rid, version, out)
        print(f"Packaged {archive} ({archive.stat().st_size / 1e6:.1f} MB)", flush=True)

    shutil.rmtree(out / "staging", ignore_errors=True)
    return 0


if __name__ == "__main__":
    print_utf8()
    try:
        sys.exit(main())
    except Exception as error:
        if os.environ.get("GITHUB_ACTIONS") == "true":
            # Show the reason in the summary of the run, not only in the log.
            message = f"{type(error).__name__}: {error}".replace("%", "%25")
            message = message.replace("\r", "%0D").replace("\n", "%0A")
            print(f"::error title=Packaging failed::{message}", flush=True)
        raise
