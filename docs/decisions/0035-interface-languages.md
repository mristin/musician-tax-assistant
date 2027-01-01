# D35: Interface languages are JSON catalogues with fixed formats, not resx and cultures

**Context.** The desktop application was English only (D34). Users choose German or
English at the first start and switch at any time; eleven more languages are to follow
(TODO.md S19), written by translators who should not touch code. The product runs with
`InvariantGlobalization`: there is no ICU, `new CultureInfo("de")` throws
`CultureNotFoundException` (checked on .NET 10), satellite resource assemblies would never
be chosen and `CultureInfo.CurrentUICulture` is always invariant.

**Decision.**
- One JSON file per language, `src/MusicianTax.Desktop/Localization/Languages/<code>.json`,
  embedded and found by name (`UiLanguages`): a `language` block (own name, decimal and
  group separator, date pattern, month abbreviations, money and percent patterns) and a
  `texts` block. A text is a string with `{0}` placeholders or an object of CLDR plural
  forms (`one`, `few`, `many`, `other`), chosen by integer rules per language code
  (`PluralRules`). English is the source and the fallback for a missing text.
- The keys are the properties of the typed `Texts`, so C# uses `T.Key` and gets compile
  errors for unknown keys; AXAML uses `{l:Tr Key}`, a markup extension that binds to the
  current language and fails on an unknown key when the view loads. Tests check that every
  language has every key with the same placeholders and its plural forms, and that every
  key is used.
- `Localizer.Current` holds the language; changing it notifies the views (weakly held,
  only on the UI thread) and the view models rebuild their texts from what they keep
  (status messages are kept as functions, so they are re-worded too). Edits in the review
  fields are kept.
- Dates and amounts follow the language through `Display` with the file's patterns, not
  through cultures. The tax draft (heading, positions, VAT table and its numbers) stays
  German in every language because it mirrors the German forms; the texts around it are
  translated, and *not for filing* is shown in the interface language as well.
- The choice is stored in `settings.json` in the user's local application data folder
  (`MusicianTaxAssistant/`), written through a temporary file and a rename, holding only
  the language code. Without a saved choice a chooser covers the window, preselected from
  the Windows UI language or the `LANGUAGE`/`LC_ALL`/`LC_MESSAGES`/`LANG` variables, else
  German. `--settings <file>` overrides the path; tests and screenshots never use the
  user's file.
- No font is bundled. Avalonia falls back per character to system fonts (Skia font
  manager; fontconfig on Linux), which covers Chinese, Japanese, Korean and Devanagari on
  current Windows and macOS and on Linux with Noto CJK / Devanagari installed.
- Right-to-left languages (Arabic, TODO.md S20) set `"direction": "rtl"` in the
  `language` block, so a new one needs no code either. The main window, and with it the
  first-start chooser, binds `FlowDirection` and is mirrored live when the language
  changes; the native file dialogs follow the operating system. What is German or a
  picture stays left to right: the page preview, the review fields (document values), the
  German tax-draft table, the audit details and the logo. Without ICU there is no
  digit substitution: every language writes Western digits. `Display` makes numbers,
  amounts, percentages and dates left-to-right isolates (U+2066 … U+2069), so `-12.00 €`
  keeps its minus sign in front, and `Localizer.Format` puts every inserted value into a
  first-strong isolate (U+2068 … U+2069), so a Latin name or a path cannot reorder the
  sentence. Both only in a right-to-left language; the other languages' strings are
  unchanged. Avalonia lays the isolates out by the Unicode bidirectional algorithm and
  draws no glyph for them. Deriving the direction from the code (a list of RTL codes)
  was rejected: the catalogue already holds everything else about how a language writes.
  Arabic glyphs come from the system as well (Noto Sans/Naskh Arabic or DejaVu Sans on
  Linux).

**Consequences.** Adding a language is one JSON file (plus a plural rule in `PluralRules`
if its code needs one other than English's). resx with `ResourceManager` and per-culture
satellites was rejected: it needs ICU cultures, and its plural support is none. Number
grouping is by thousands in every language (Hindi lakh grouping is not done). Han
characters take the first matching system font, so on Linux Chinese may be drawn with the
Japanese variant of Noto CJK unless the Simplified Chinese one is installed first.
