"""
Subset the bundled fonts to the characters the synthetic generator draws.

Skia embeds whole font files in PDFs. Subsetting the fonts once, here, keeps every
generated PDF small (about 50 KB instead of 1 MB) without changing any glyph or
advance width, so text measurement and annotation geometry stay the same.

Liberation is licensed under the SIL OFL 1.1 with the Reserved Font Names
"Liberation", "Arimo", "Tinos" and "Cousine": a subset is a Modified Version and must
not use them, so its name table is rewritten to "Mtax L Sans/Serif/Mono". DejaVu and
Noto have no reserved names; their subsets keep their names.

Usage (fontTools is listed in dev/requirements.txt):

    python dev/subset_fonts.py --source /usr/share/fonts/truetype --target assets/fonts
"""

from __future__ import annotations

import argparse
import pathlib
import sys

from fontTools import subset
from fontTools.ttLib import TTFont

# Basic Latin, Latin-1, Latin Extended-A, some typographic punctuation, euro, minus.
UNICODES: list[int] = [
    *range(0x0020, 0x007F),
    *range(0x00A0, 0x0180),
    0x0192,
    0x02C6,
    0x02DC,
    *range(0x2010, 0x2028),
    0x2030,
    0x2039,
    0x203A,
    0x20AC,
    0x2122,
    0x2212,
]

# (source file name, target file name, new family name or None to keep it)
FONTS: list[tuple[str, str, str | None]] = [
    ("DejaVuSans.ttf", "DejaVuSans.ttf", None),
    ("DejaVuSans-Bold.ttf", "DejaVuSans-Bold.ttf", None),
    ("DejaVuSerif.ttf", "DejaVuSerif.ttf", None),
    ("DejaVuSerif-Bold.ttf", "DejaVuSerif-Bold.ttf", None),
    ("DejaVuSerif-Italic.ttf", "DejaVuSerif-Italic.ttf", None),
    ("DejaVuSansMono.ttf", "DejaVuSansMono.ttf", None),
    ("DejaVuSansMono-Bold.ttf", "DejaVuSansMono-Bold.ttf", None),
    ("LiberationSans-Regular.ttf", "MtaxLSans-Regular.ttf", "Mtax L Sans"),
    ("LiberationSans-Bold.ttf", "MtaxLSans-Bold.ttf", "Mtax L Sans"),
    ("LiberationSerif-Regular.ttf", "MtaxLSerif-Regular.ttf", "Mtax L Serif"),
    ("LiberationSerif-Bold.ttf", "MtaxLSerif-Bold.ttf", "Mtax L Serif"),
    ("LiberationMono-Regular.ttf", "MtaxLMono-Regular.ttf", "Mtax L Mono"),
    ("LiberationMono-Bold.ttf", "MtaxLMono-Bold.ttf", "Mtax L Mono"),
    ("NotoSans-Regular.ttf", "NotoSans-Regular.ttf", None),
    ("NotoSans-Bold.ttf", "NotoSans-Bold.ttf", None),
    ("NotoSerif-Regular.ttf", "NotoSerif-Regular.ttf", None),
    ("NotoSerif-Bold.ttf", "NotoSerif-Bold.ttf", None),
]


def find(source: pathlib.Path, name: str) -> pathlib.Path:
    """Find ``name`` anywhere below ``source``."""
    matches = sorted(source.rglob(name))
    if not matches:
        raise FileNotFoundError(f"{name} not found below {source}")
    return matches[0]


def rename(font: TTFont, family: str) -> None:
    """Replace every family, full and PostScript name with ones derived from ``family``."""
    name_table = font["name"]
    style = name_table.getDebugName(2) or "Regular"
    full = f"{family} {style}"
    postscript = f"{family.replace(' ', '')}-{style.replace(' ', '')}"
    for record in list(name_table.names):
        if record.nameID in (1, 16):
            record.string = family
        elif record.nameID in (4, 18):
            record.string = full
        elif record.nameID == 6:
            record.string = postscript
        elif record.nameID == 3:
            record.string = f"{postscript};subset"
        elif record.nameID == 5:
            record.string = f"{record.toUnicode()}; subset for mtax"


def main() -> int:
    """Run the subsetting."""
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument(
        "--source",
        type=pathlib.Path,
        required=True,
        help="directory with the original fonts",
    )
    parser.add_argument(
        "--target",
        type=pathlib.Path,
        required=True,
        help="directory to write the subsets to",
    )
    args = parser.parse_args()

    options = subset.Options()
    options.layout_features = ["kern", "liga"]
    options.hinting = False
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    options.glyph_names = False
    options.recalc_timestamp = False

    for source_name, target_name, family in FONTS:
        source = find(args.source, source_name)
        font = TTFont(source, recalcTimestamp=False)
        subsetter = subset.Subsetter(options)
        subsetter.populate(unicodes=UNICODES)
        subsetter.subset(font)
        if family is not None:
            rename(font, family)
        target = args.target / target_name
        font.save(target)
        print(
            f"{source} → {target}: {source.stat().st_size // 1024} KB → {target.stat().st_size // 1024} KB"
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())
