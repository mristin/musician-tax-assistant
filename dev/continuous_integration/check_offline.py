#!/usr/bin/env python3
"""
Check that the shipped source code uses no network, telemetry, logging or process APIs.

The application must work fully offline (see DESIGN.md, section 2). This is a cheap
static guard against accidentally introducing network access, telemetry, crash
reporting, logging of private content or spawning processes. It also guards the
determinism of the synthetic data generator: no ``System.Random``, no wall-clock time and
no random GUIDs in ``src/`` (see DESIGN.md, section 5.3), except at the few places listed
in ``ALLOWED``.
"""

import pathlib
import re
import sys
from typing import Dict, List, Set, Tuple

# (pattern, reason)
FORBIDDEN: List[Tuple[str, str]] = [
    (r"\bHttpClient\b", "HTTP client"),
    (r"\bHttpWebRequest\b|\bWebRequest\b|\bWebClient\b", "web request"),
    (r"\bSystem\.Net\.Http\b", "HTTP namespace"),
    (r"\bSystem\.Net\.Sockets\b|\bTcpClient\b|\bUdpClient\b|\bSocket\b", "sockets"),
    (r"\bHttpListener\b|\bKestrel\b|\bWebApplication\b", "local HTTP server"),
    (r"\bWebSocket\b", "web sockets"),
    (r"\bDns\.", "DNS lookups"),
    (r"\bProcess\.Start\b|\bProcessStartInfo\b", "spawning processes"),
    (
        r"\bApplicationInsights\b|\bTelemetryClient\b|\bSentry\b|\bOpenTelemetry\b",
        "telemetry",
    ),
    (r"\bILogger\b|\bLoggerFactory\b|\bSerilog\b|\bNLog\b|\blog4net\b", "logging"),
    (r"\bTrace\.Write|\bDebug\.Write", "trace output"),
    (r"\bLogToTrace\b", "Avalonia trace logging"),
    (r"\bPath\.GetTempFileName\b", "temporary files"),
    (r"\bollama\b|\blocalhost\b|\b127\.0\.0\.1\b", "external inference servers"),
    # Determinism of the generator.
    (r"\bnew\s+Random\s*\(|\bRandom\.Shared\b|\bSystem\.Random\b", "System.Random"),
    (r"\bDateTime(Offset)?\.(Now|UtcNow|Today)\b", "wall-clock time"),
    (r"\bGuid\.NewGuid\b", "random GUIDs"),
    (r"\bEnvironment\.TickCount", "wall-clock time"),
]

# Relative path (POSIX) -> reasons that are allowed in that file.
ALLOWED: Dict[str, Set[str]] = {
    # Unique temporary file names next to the target; never part of any output.
    "src/MusicianTax.Dataset/AtomicFile.cs": {"random GUIDs"},
    # The one network access, on explicit request only: `mtax fx fetch` downloads the ECB
    # reference rates (DESIGN.md D27). It sends no document data.
    "src/MusicianTax.ExchangeRates/EcbClient.cs": {
        "HTTP client",
        "HTTP namespace",
        "wall-clock time",
    },
}

ALLOWED_SUFFIXES = {".cs", ".axaml", ".csproj"}


def main() -> int:
    """Execute the main routine."""
    repo_root = pathlib.Path(__file__).resolve().parent.parent.parent
    src = repo_root / "src"

    compiled = [
        (re.compile(pattern, re.IGNORECASE), reason) for pattern, reason in FORBIDDEN
    ]

    problems: List[str] = []
    for path in sorted(src.rglob("*")):
        if path.suffix not in ALLOWED_SUFFIXES or any(
            part in ("bin", "obj") for part in path.parts
        ):
            continue
        rel = path.relative_to(repo_root).as_posix()
        allowed = ALLOWED.get(rel, set())
        for line_no, line in enumerate(
            path.read_text(encoding="utf-8").splitlines(), start=1
        ):
            for regex, reason in compiled:
                if reason not in allowed and regex.search(line):
                    problems.append(f"{rel}:{line_no}: {reason}: {line.strip()}")

    # Avalonia's build telemetry must stay disabled for every build, even without the
    # AVALONIA_TELEMETRY_OPTOUT environment variable.
    targets = repo_root / "Directory.Build.targets"
    if not targets.exists() or not re.search(
        r'<Target\s+Name="AvaloniaStats"\s*/>', targets.read_text(encoding="utf-8")
    ):
        problems.append(
            "Directory.Build.targets: the empty AvaloniaStats target, which "
            "disables Avalonia's build telemetry, is missing"
        )

    if problems:
        print("Forbidden APIs found in src/:", file=sys.stderr)
        for problem in problems:
            print(f"  {problem}", file=sys.stderr)
        return 1

    print(
        "No network, telemetry, logging, process or non-deterministic APIs found "
        "in src/; Avalonia build telemetry is disabled."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
