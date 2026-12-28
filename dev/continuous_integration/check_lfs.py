#!/usr/bin/env python3
"""
Check that binaries are stored in Git LFS (see DESIGN.md, section 4.2).

Fails if:

* a tracked file that matches an LFS pattern in ``.gitattributes`` is stored as a normal
  Git blob instead of an LFS pointer;
* a checked-out LFS file is still a pointer, which means ``git lfs pull`` was forgotten
  (except for paths in ``lfs.fetchexclude``, such as the corpora in ``datasets/``);
* a file larger than 1 MB is stored outside LFS.

Files staged for the next commit are checked as well as committed ones.
"""

import dataclasses
import fnmatch
import pathlib
import subprocess
import sys
from typing import Dict, List, Set

LFS_POINTER_HEADER = b"version https://git-lfs.github.com/spec/v1"
MAX_PLAIN_BLOB_BYTES = 1024 * 1024


def git(repo_root: pathlib.Path, *args: str) -> str:
    """Run git and return its standard output."""
    return subprocess.run(
        ["git", *args],
        cwd=str(repo_root),
        check=True,
        capture_output=True,
        text=True,
        encoding="utf-8",
    ).stdout


def lfs_filtered(repo_root: pathlib.Path, paths: List[str]) -> Set[str]:
    """Return the paths whose ``filter`` attribute is ``lfs``."""
    result: Set[str] = set()
    if not paths:
        return result
    proc = subprocess.run(
        ["git", "check-attr", "-z", "--stdin", "filter"],
        cwd=str(repo_root),
        input="\0".join(paths) + "\0",
        check=True,
        capture_output=True,
        text=True,
        encoding="utf-8",
    )
    parts = proc.stdout.split("\0")
    for i in range(0, len(parts) - 2, 3):
        path, _attr, value = parts[i], parts[i + 1], parts[i + 2]
        if value == "lfs":
            result.add(path)
    return result


@dataclasses.dataclass(frozen=True)
class IndexEntry:
    """A file in the index with its blob."""

    path: str
    blob: str


def index_entries(repo_root: pathlib.Path) -> List[IndexEntry]:
    """List the files in the index (committed and staged) with their blob ids."""
    out = git(repo_root, "ls-files", "-z", "--cached", "--stage")
    entries: List[IndexEntry] = []
    for record in out.split("\0"):
        if not record:
            continue
        meta, path = record.split("\t", 1)
        mode, blob, _stage = meta.split(" ")
        if mode == "160000":
            continue  # submodule
        entries.append(IndexEntry(path=path, blob=blob))
    return sorted(entries, key=lambda entry: entry.path)


def blob_sizes(repo_root: pathlib.Path, blobs: Set[str]) -> Dict[str, int]:
    """Return the size of every blob, asked from one ``git cat-file`` process."""
    if not blobs:
        return {}
    out = subprocess.run(
        ["git", "cat-file", "--batch-check=%(objectname) %(objectsize)"],
        cwd=str(repo_root),
        input="\n".join(sorted(blobs)) + "\n",
        check=True,
        capture_output=True,
        text=True,
        encoding="utf-8",
    ).stdout
    sizes: Dict[str, int] = {}
    for line in out.splitlines():
        name, size = line.split(" ")
        sizes[name] = int(size)
    return sizes


def blob_heads(repo_root: pathlib.Path, blobs: Set[str]) -> Dict[str, bytes]:
    """Return the first bytes of every blob, read from one ``git cat-file`` process."""
    if not blobs:
        return {}
    ordered = sorted(blobs)
    out = subprocess.run(
        ["git", "cat-file", "--batch"],
        cwd=str(repo_root),
        input=("\n".join(ordered) + "\n").encode("utf-8"),
        check=True,
        capture_output=True,
    ).stdout
    heads: Dict[str, bytes] = {}
    pos = 0
    for _ in ordered:
        newline = out.index(b"\n", pos)
        name, _kind, size = out[pos:newline].decode("ascii").split(" ")
        start = newline + 1
        heads[name] = out[start : start + min(int(size), len(LFS_POINTER_HEADER))]
        pos = start + int(size) + 1
    return heads


def fetch_excluded(repo_root: pathlib.Path) -> List[str]:
    """
    Return the ``lfs.fetchexclude`` patterns.

    Files matching them are not downloaded by default (``.lfsconfig``), so a pointer in
    the working tree is expected there.
    """
    proc = subprocess.run(
        ["git", "config", "--get", "lfs.fetchexclude"],
        check=False,
        cwd=str(repo_root),
        capture_output=True,
        text=True,
        encoding="utf-8",
    )
    value = proc.stdout.strip()
    if proc.returncode != 0 or not value:
        lfsconfig = repo_root / ".lfsconfig"
        if not lfsconfig.exists():
            return []
        proc = subprocess.run(
            ["git", "config", "--file", str(lfsconfig), "--get", "lfs.fetchexclude"],
            check=False,
            cwd=str(repo_root),
            capture_output=True,
            text=True,
            encoding="utf-8",
        )
        value = proc.stdout.strip()
    return [pattern.strip() for pattern in value.split(",") if pattern.strip()]


def is_excluded(path: str, patterns: List[str]) -> bool:
    """Check whether ``path`` matches one of the ``lfs.fetchexclude`` patterns."""
    for pattern in patterns:
        if pattern.endswith("/**"):
            if path.startswith(pattern[: -len("**")]):
                return True
        elif fnmatch.fnmatchcase(path, pattern):
            return True
    return False


def main() -> int:
    """Execute the main routine."""
    repo_root = pathlib.Path(__file__).resolve().parent.parent.parent
    entries = index_entries(repo_root)
    lfs = lfs_filtered(repo_root, [entry.path for entry in entries])
    excluded = fetch_excluded(repo_root)

    sizes = blob_sizes(repo_root, {entry.blob for entry in entries})
    small_lfs_blobs = {
        entry.blob
        for entry in entries
        if entry.path in lfs and sizes[entry.blob] < 1024
    }
    heads = blob_heads(repo_root, small_lfs_blobs)

    problems: List[str] = []
    for entry in entries:
        path = entry.path
        if path in lfs:
            if heads.get(entry.blob, b"") != LFS_POINTER_HEADER:
                problems.append(
                    f"{path}: matches an LFS pattern but is stored as a plain Git blob"
                )
            worktree = repo_root / path
            if worktree.exists() and not is_excluded(path, excluded):
                with worktree.open("rb") as fid:
                    if fid.read(len(LFS_POINTER_HEADER)) == LFS_POINTER_HEADER:
                        problems.append(
                            f"{path}: is an LFS pointer in the working tree; "
                            "run `git lfs install && git lfs pull`"
                        )
        elif sizes[entry.blob] > MAX_PLAIN_BLOB_BYTES:
            problems.append(
                f"{path}: is larger than 1 MB and not stored in LFS; "
                "add its pattern to .gitattributes"
            )

    if problems:
        print("Git LFS problems:", file=sys.stderr)
        for problem in problems:
            print(f"  {problem}", file=sys.stderr)
        return 1

    print(
        f"Git LFS check passed ({len(lfs)} LFS files, {len(entries)} files in total)."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
