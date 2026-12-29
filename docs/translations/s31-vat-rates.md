# S31: Übersetzte Satz-Wörter in der USt-Tabelle des Steuerentwurfs

Datum: 2026-12-29. Vier neue Schlüssel in allen 14 Katalogen
(`src/MusicianTax.Desktop/Localization/Languages/*.json`) und ein geänderter arabischer Text,
alle mit `check_lang.py` und `LocalizationTests` geprüft; `ClippedTextTests` legt den
Steuerentwurf in jeder Sprache aus. Noch nicht von einem zweiten Agenten geprüft.

Bisher zeigte die Spalte „Satz“ der Tabelle „Umsatzsteuer / Vorsteuer“ im Reiter
„Steuerentwurf“ in jeder Sprache die internen englischen Wörter „mixed“ und „unknown“, und der
Hinweis über dem Entwurf (`DraftMapping`, „EÜR-Schema … Status {2}“) den internen Status
„unreviewed“. Beides wird jetzt übersetzt (`Display.DraftRate`, `Display.MappingStatus`). Die
übrige Tabelle (Überschriften, „Umsatzsteuer“/„Vorsteuer“, Beträge, Zahlensätze wie „19%“) bleibt
wie der ganze Entwurf in jeder Sprache deutsch. Der Markdown-/JSON-Export des Entwurfs ist
unverändert.

Keine Klammerbegriffe: Die Wörter sind einzelne Adjektive bzw. Statuswörter ohne deutschen
Steuerbegriff. Keine Platzhalter, keine Pluralformen.

## Schlüssel (Bedeutung auf Deutsch)

| Schlüssel | Wo | Deutsch | Englisch |
|---|---|---|---|
| `DraftRateMixed` | Steuerentwurf, USt-Tabelle, Spalte „Satz“ (110 px breit, rechtsbündig): die Beträge passen zu keinem einzelnen Satz | gemischt | mixed |
| `DraftRateUnknown` | Steuerentwurf, USt-Tabelle, Spalte „Satz“: die USt des Belegs ist unbekannt | unbekannt | unknown |
| `DraftMappingReviewed` | Steuerentwurf, Hinweis oben, `{2}` in `DraftMapping` („… Status {2}.“): das EÜR-Schema ist geprüft | geprüft | reviewed |
| `DraftMappingUnreviewed` | ebenda: das EÜR-Schema ist ungeprüft (der Fall des mitgelieferten Schemas) | ungeprüft | unreviewed |

## Übersetzungen

Das Satz-Wort richtet sich im Geschlecht nach dem Wort des Katalogs für „Satz“ (`LineVatRate`),
das Statuswort nach dem schon vorhandenen Wort für „geprüft“ bzw. dem Wort in
`WarningMappingUnreviewed`. Bezug zu den vorhandenen Wörtern für gemischt/unbekannt:
`PurposeMixed`/`PurposeUnknown`.

| Sprache | `DraftRateMixed` | `DraftRateUnknown` | `DraftMappingReviewed` | `DraftMappingUnreviewed` | Anmerkung |
|---|---|---|---|---|---|
| de | gemischt | unbekannt | geprüft | ungeprüft | wie `PurposeMixed`/`PurposeUnknown`, `WarningMappingUnreviewed` („ungeprüft“) |
| en | mixed | unknown | reviewed | unreviewed | Quelle |
| ar | مختلطة | غير معروفة | تمت المراجعة | لم تتم المراجعة | weiblich nach „نسبة“ (`LineVatRate`); Status wie `QueueReviewed` („تمت المراجعة“) |
| es | mixto | desconocido | revisado | sin revisar | männlich nach „tipo“ (`LineVatRate` „Tipo de IVA“); `PurposeMixed` „mixta“ ist weiblich nach „finalidad“ |
| fr | mixte | inconnu | vérifié | non vérifié | männlich nach „taux“; wie `QueueReviewed`/`ExcludedNotReviewed` |
| hbs | mješovita | nepoznata | provjereno | neprovjereno | weiblich nach „stopa“; wie `QueueReviewed` („provjereno“) |
| hi | मिश्रित | अज्ञात | जाँचा गया | जाँचा नहीं गया | wie `PurposeMixed`/`PurposeUnknown`, `QueueReviewed`/`ExcludedNotReviewed` |
| it | mista | sconosciuta | verificato | non verificato | weiblich nach „aliquota“; Status männlich wie „stato“ |
| ja | 混在 | 不明 | 確認済み | 未確認 | wie `PurposeMixed`/`PurposeUnknown`, `QueueReviewed`/`ExcludedNotReviewed` |
| ko | 혼합 | 알 수 없음 | 검토 완료 | 검토되지 않음 | wie `PurposeMixed`/`PurposeUnknown`, `QueueReviewed`/`ExcludedNotReviewed` |
| pl | mieszana | nieznana | sprawdzony | niesprawdzony | weiblich nach „stawka“; Status männlich wie „status“ |
| ru | смешанная | неизвестная | проверено | не проверено | weiblich nach „ставка“; Status wie `QueueReviewed`/`ExcludedNotReviewed` |
| tr | karışık | bilinmiyor | kontrol edildi | kontrol edilmedi | „bilinmiyor“ statt des attributiven „bilinmeyen“ (`PurposeUnknown`), weil das Wort allein in der Zelle steht; Status wie `QueueReviewed`/`ExcludedNotReviewed` |
| zh | 混合 | 未知 | 已审核 | 未审核 | „审核“ wie in `WarningMappingUnreviewed` („尚未经过审核“), nicht „核对“ (Belegprüfung) |

## Geänderter Text

| Schlüssel | Sprache | Wo | alt | neu |
|---|---|---|---|---|
| `RestoreTargetNotEmpty` | ar | Wiederherstellen, Fehler, wenn der gewählte Ordner weder leer noch ein Archiv ist | {0} ليس مجلدًا فارغًا وليس أرشيفًا. اختر مجلدًا جديدًا أو فارغًا، أو أرشيفًا لاستبداله. | {0} ليس مجلدًا فارغًا وليس أرشيفًا. يُرجى اختيار مجلد جديد أو فارغ، أو أرشيف لاستبداله. |

Grund: Der Katalog verwendet sonst die höfliche Form „يُرجى …“ („bitte …“, z. B.
`LineErrorsBlock`, `ProfileMissing`) statt des Imperativs „اختر“ („wähle“).

## Zum Prüfen bitte vor allem

- Geschlecht/Form der Satz-Wörter: Sie stehen allein in der Spalte „Satz“ neben „19%“, also als
  Wert eines (gedachten) „Satzes“ im Wort des Katalogs.
- Die Statuswörter stehen nach „Status“ im Satz von `DraftMapping` (z. B. es „estado sin
  revisar“, ru „статус не проверено“, ar „الحالة لم تتم المراجعة“).
- Länge: Die Spalte „Satz“ ist 110 px breit (längste: ru „неизвестная“, es „desconocido“).
