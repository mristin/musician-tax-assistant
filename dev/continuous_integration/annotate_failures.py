#!/usr/bin/env python3
"""Print the failed tests of TRX reports as GitHub annotations."""

import argparse
import pathlib
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def escape(text: str) -> str:
    """Escape the text for a GitHub workflow command."""
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def main() -> int:
    """Execute entry_point routine."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("results", help="directory with the .trx files")
    args = parser.parse_args()

    # NOTE (mristin):
    # GitHub shows at most 10 error annotations per step, so there is one per report.
    for path in sorted(pathlib.Path(args.results).rglob("*.trx")):
        failures = []
        for result in ET.parse(path).getroot().iterfind(".//t:UnitTestResult", NS):
            if result.get("outcome") == "Failed":
                message = result.findtext(".//t:Message", "", NS).strip()
                stack = result.findtext(".//t:StackTrace", "", NS).strip()
                name = result.get("testName")
                failures.append(f"{name}\n{message[:600]}\n{stack[:300]}")
        if failures:
            text = f"{len(failures)} failed\n\n" + "\n\n".join(failures)
            print(f"::error title=Failed tests::{escape(text[:30000])}")

    return 0


if __name__ == "__main__":
    sys.exit(main())
