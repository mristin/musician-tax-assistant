# S31: Prüfung der Übersetzungen (Satz-Wörter und Schema-Status im Steuerentwurf)

Datum: 2026-12-29. Zweite, unabhängige Prüfung der Übersetzungen aus
`docs/translations/s31-vat-rates.md`.

## Geprüfte Sprachen

Alle 14 Kataloge: de, en, ar, es, fr, hbs, hi, it, ja, ko, pl, ru, tr, zh.

Geprüft wurden die vier neuen Schlüssel `DraftRateMixed`, `DraftRateUnknown`,
`DraftMappingReviewed`, `DraftMappingUnreviewed` und der geänderte arabische Text
`RestoreTargetNotEmpty`, jeweils im Zusammenhang mit `Display.DraftRate` / `Display.MappingStatus`
(`Services/Display.cs`), dem `TaxDraftViewModel` und den Texten `DraftMapping`, `LineVatRate`,
`PurposeMixed`, `PurposeUnknown`, `WarningMappingUnreviewed` und `QueueReviewed` jedes Katalogs.
Für die Statuswörter wurde jeweils der vollständig eingesetzte Satz von `DraftMapping` beurteilt.

## Änderungen

| Schlüssel | Sprache | alt | neu | Grund |
|---|---|---|---|---|
| `DraftMapping` | ru | … версия {1}, статус {2}. … | … версия {1}, статус: {2}. … | Eingesetzt ergab sich „статус не проверено“: das maskuline „статус“ passt nicht zum neutralen Kurzadjektiv. Mit Doppelpunkt ist „проверено“/„не проверено“ ein Statuswert, wie im Katalog üblich (z. B. `ClassChanged` „… теперь: {1}“). |
| `DraftMapping` | tr | … sürüm {1}, durum {2}. … | … sürüm {1}, durum: {2}. … | „durum kontrol edilmedi“ lässt sich als „der Status wurde nicht geprüft“ lesen (falscher Sinn). Mit Doppelpunkt ist das Verb klar der Wert des Status (geprüft wird das Schema, wie in `WarningMappingUnreviewed`). |
| `DraftMapping` | hi | … संस्करण {1}, स्थिति {2}। … | … संस्करण {1}, स्थिति: {2}। … | „स्थिति जाँचा नहीं गया“: das weibliche „स्थिति“ und das maskuline Partizip stimmen nicht überein, und es kann als „der Status wurde nicht geprüft“ gelesen werden. Mit Doppelpunkt ist es ein Statuswert wie `QueueReviewed`. |
| `DraftMapping` | ar | … الإصدار {1}، الحالة {2}. … | … الإصدار {1}، الحالة: {2}. … | „الحالة لم تتم المراجعة“ ist ohne Trennzeichen ein holpriger Satz aus zwei Satzgliedern; mit Doppelpunkt ist „تمت المراجعة“/„لم تتم المراجعة“ klar der Wert des Status (wie `QueueReviewed`). |

Die vier neuen Schlüssel selbst und der arabische Text `RestoreTargetNotEmpty` bleiben in allen
Sprachen unverändert. Englisch ist unverändert; die `<summary>` in `Texts.cs` und die Erwartungen in
`ViewModelTests.cs` mussten nicht angepasst werden.

## Anmerkungen

- **Satz-Wörter (Geschlecht nach `LineVatRate`):** stimmen überall. Weiblich: ar „نسبة“ →
  مختلطة/غير معروفة, hbs „stopa“ → mješovita/nepoznata, it „aliquota“ → mista/sconosciuta,
  pl „stawka“ → mieszana/nieznana, ru „ставка“ → смешанная/неизвестная. Männlich: es „tipo“ →
  mixto/desconocido, fr „taux“ → mixte/inconnu. Ohne Geschlecht: de, en, hi, ja, ko, tr, zh.
  Die Abweichung von `PurposeMixed`/`PurposeUnknown` (anderes Bezugswort) ist in es, it, pl, ru, ar
  richtig.
- **tr „bilinmiyor“** statt „bilinmeyen“: als allein stehender Zellenwert in Ordnung.
- **Statuswörter ohne Änderung:** de „Status geprüft/ungeprüft“, en, es „estado revisado/sin
  revisar“, fr „statut vérifié/non vérifié“, it „stato verificato/non verificato“, ja, ko, zh lesen
  sich als Satz natürlich. hbs „status provjereno“ (neutral, wie `QueueReviewed`) und pl „status
  sprawdzony/niesprawdzony“ (maskulin nach „status“) sind als Statuswerte üblich und wurden
  belassen; im Polnischen wäre auch das neutrale „sprawdzone“ (nach „Mapowanie“) möglich, ist aber
  nicht nötig.
- **zh „审核“** statt „核对“ (`QueueReviewed`): richtig, passt zu `WarningMappingUnreviewed`.
- **Arabisch:** `RestoreTargetNotEmpty` verwendet jetzt die höfliche Form „يُرجى …“ wie der übrige
  Katalog; nach dem Masdar „اختيار“ stehen die Objekte korrekt im Genitiv (ohne Akkusativ-Tanwin).
  Der Katalog verwendet keine Richtungszeichen (RLM/Isolates); die neuen Texte ebenfalls nicht.
  Der Doppelpunkt vor `{2}` ist im RTL-Text unproblematisch, da `{2}` arabischer Text ist.
- Nichts ist in Englisch geblieben; Platzhalter und Schlüsselreihenfolge sind unverändert
  (`check_lang.py` für alle 14 Sprachen: OK).
