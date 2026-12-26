# D17: Bundle font subsets

**Context.** Skia (as built in SkiaSharp 3.119) embeds whole font files in PDFs. Native
PDFs were about 1 MB each; the fixture was 22 MB and corpus-v1 would have been several
GB. Embedding also dominated the generation time.

**Decision.** `dev/subset_fonts.py` (fontTools) subsets the bundled fonts to Latin-1,
Latin Extended-A and typographic punctuation. Glyphs and advance widths are unchanged.
Drawing a character outside the subset throws, so a gap cannot pass silently. Liberation
subsets are renamed "Mtax L Sans/Serif/Mono" because "Liberation" is an OFL Reserved
Font Name.

**Consequences.** Fonts shrink from 7.4 MB to 0.6 MB, native PDFs to about 50 KB, the
unit tests from 49 s to about 10 s. Text in other scripts (for example Greek or
Cyrillic names) needs the subset extended first. Reversible.
