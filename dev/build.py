#!/usr/bin/env python3
"""
Build, test or run the Musician Tax Assistant with all telemetry turned off.

Use this instead of calling ``dotnet`` directly, so that the opt-outs are never forgotten::

    python dev/build.py build            # build the solution (Debug)
    python dev/build.py test             # run all tests
    python dev/build.py cli -- --help    # run the `mtax` CLI
    python dev/build.py desktop          # run the desktop application
    python dev/build.py screenshots      # render the README screenshots to docs/images
    python dev/build.py publish -- --self-test  # packages in artifacts/ (dev/publish.py)
    python dev/build.py dotnet -- ...    # any other dotnet command
"""

import argparse
import pathlib
import subprocess
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

from dotnet_env import dotnet_env


def main() -> int:
    """Execute the main routine."""
    repo_root = pathlib.Path(__file__).resolve().parent.parent

    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument(
        "command",
        choices=["build", "test", "cli", "desktop", "screenshots", "publish", "dotnet"],
    )
    parser.add_argument(
        "--configuration", default="Debug", choices=["Debug", "Release"]
    )
    parser.epilog = "Arguments after -- are passed on to dotnet."

    argv = sys.argv[1:]
    split = argv.index("--") if "--" in argv else len(argv)
    args = parser.parse_args(argv[:split])
    rest = argv[split + 1 :]
    config = ["--configuration", args.configuration]
    solution = str(repo_root / "MusicianTax.slnx")
    if args.command == "build":
        cmd = ["dotnet", "build", solution, *config, *rest]
    elif args.command == "test":
        cmd = ["dotnet", "test", solution, *config, *rest]
    elif args.command == "cli":
        cli = repo_root / "src" / "MusicianTax.Cli"
        cmd = ["dotnet", "run", "--project", str(cli), *config, "--", *rest]
    elif args.command == "desktop":
        desktop = repo_root / "src" / "MusicianTax.Desktop"
        cmd = ["dotnet", "run", "--project", str(desktop), *config, "--", *rest]
    elif args.command == "screenshots":
        screenshots = repo_root / "dev" / "screenshots"
        cmd = ["dotnet", "run", "--project", str(screenshots), *config, "--", *rest]
    elif args.command == "publish":
        # dev/publish.py always publishes Release and takes its own options.
        cmd = [sys.executable, str(repo_root / "dev" / "publish.py"), *rest]
    else:
        cmd = ["dotnet", *rest]

    return subprocess.call(cmd, cwd=str(repo_root), env=dotnet_env())


if __name__ == "__main__":
    sys.exit(main())
