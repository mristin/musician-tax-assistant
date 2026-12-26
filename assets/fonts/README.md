# Bundled fonts

The generator draws text only with these fonts, never with system fonts, so text
measurements (and therefore all annotation geometry) are identical on every platform
(DESIGN.md §6.7). The `.ttf` files are stored in Git LFS.

The files are **subsets** made by `dev/subset_fonts.py`: Basic Latin, Latin-1,
Latin Extended-A, typographic punctuation, the euro sign and the minus sign. Skia embeds
whole font files in PDFs, so subsetting cuts a native PDF from about 1 MB to about
50 KB. Glyph outlines and advance widths are unchanged. Drawing a character that is not
in the subset raises an error (`FontRegistry.Measure`); extend `UNICODES` in the script
and regenerate the fonts to add one.

| Key | Files | Origin | License |
|---|---|---|---|
| `dejavu_sans` | DejaVuSans.ttf, DejaVuSans-Bold.ttf | DejaVu 2.37 | Bitstream Vera / DejaVu (LICENSE-DejaVu.txt) |
| `dejavu_serif` | DejaVuSerif.ttf, DejaVuSerif-Bold.ttf, DejaVuSerif-Italic.ttf | DejaVu 2.37 | Bitstream Vera / DejaVu |
| `dejavu_mono` | DejaVuSansMono.ttf, DejaVuSansMono-Bold.ttf | DejaVu 2.37 | Bitstream Vera / DejaVu |
| `liberation_sans`, `liberation_serif`, `liberation_mono` | MtaxLSans/MtaxLSerif/MtaxLMono-Regular/Bold.ttf | Liberation 2.1.5 | SIL OFL 1.1 (LICENSE-Liberation.txt) |
| `noto_sans`, `noto_serif` | NotoSans/NotoSerif-Regular/Bold.ttf | Noto 2.004 | SIL OFL 1.1 (LICENSE-Noto.txt) |

"Liberation", "Arimo", "Tinos" and "Cousine" are Reserved Font Names under the OFL, and
a subset is a Modified Version, so the Liberation subsets are renamed to
"Mtax L Sans/Serif/Mono" (files and name table). The internal keys `liberation_*` only
record where the fonts come from. DejaVu and Noto have no reserved names.

The originals came from the Ubuntu packages `fonts-dejavu-core`, `fonts-liberation` and
`fonts-noto-core`. IBM Plex, Source Sans/Serif and Courier Prime (listed in DESIGN.md)
are not bundled yet.
