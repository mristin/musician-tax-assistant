#!/usr/bin/env python3
"""
Check that binaries are stored in Git LFS (see DESIGN.md, section 4.2).

Fails if:

* a tracked file that matches an LFS pattern in ``.gitattributes`` is stored as a normal
  Git blob instead of an LFS pointer;
* a checked-out LFS file is still a pointer, which means ``git lfs pull`` was forgotten;
* a file larger than 1 MB is stored outside LFS.

Files staged for the next commit are checked as well as committed ones.
"""

import pathlib
import subprocess
import sys
from typing import List, Set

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


def tracked_files(repo_root: pathlib.Path) -> List[str]:
    """List the files in the index (committed and staged)."""
    out = git(repo_root, "ls-files", "-z", "--cached")
    return sorted(path for path in out.split("\0") if path)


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


def index_blob_head(repo_root: pathlib.Path, path: str) -> bytes:
    """Return the first bytes of the blob stored in the index for ``path``."""
    proc = subprocess.run(
        ["git", "cat-file", "blob", f":{path}"],
        cwd=str(repo_root),
        check=True,
        capture_output=True,
    )
    return proc.stdout[: len(LFS_POINTER_HEADER)]


def index_blob_size(repo_root: pathlib.Path, path: str) -> int:
    """Return the size of the blob stored in the index for ``path``."""
    return int(git(repo_root, "cat-file", "-s", f":{path}").strip())


def main() -> int:
    """Execute the main routine."""
    repo_root = pathlib.Path(__file__).resolve().parent.parent.parent
    paths = tracked_files(repo_root)
    lfs = lfs_filtered(repo_root, paths)

    problems: List[str] = []
    for path in paths:
        if path in lfs:
            if index_blob_head(repo_root, path) != LFS_POINTER_HEADER:
                problems.append(
                    f"{path}: matches an LFS pattern but is stored as a plain Git blob"
                )
            worktree = repo_root / path
            if worktree.exists():
                with worktree.open("rb") as fid:
                    if fid.read(len(LFS_POINTER_HEADER)) == LFS_POINTER_HEADER:
                        problems.append(
                            f"{path}: is an LFS pointer in the working tree; "
                            "run `git lfs install && git lfs pull`"
                        )
        elif index_blob_size(repo_root, path) > MAX_PLAIN_BLOB_BYTES:
            problems.append(
                f"{path}: is larger than 1 MB and not stored in LFS; "
                "add its pattern to .gitattributes"
            )

    if problems:
        print("Git LFS problems:", file=sys.stderr)
        for problem in problems:
            print(f"  {problem}", file=sys.stderr)
        return 1

    print(f"Git LFS check passed ({len(lfs)} LFS files, {len(paths)} files in total).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
