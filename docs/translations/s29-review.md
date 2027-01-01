# S29: Prüfung der Texte für „Positionen bearbeiten“

Datum: 2026-12-29. Zweitprüfung der 23 neuen Schlüssel (`LineItemsTitle` … `LineErrorsBlock`,
`WarningLinesMismatch`, `WarningLineNoPosition`) aus `s29-line-items.md` in allen 14 Katalogen
(`src/MusicianTax.Desktop/Localization/Languages/*.json`).

Geprüfte Sprachen: de, en, ar, es, fr, hbs, hi, it, ja, ko, pl, ru, tr, zh.

Geprüft wurden: Bedeutung im Zusammenhang (Positionskarten der Prüfseite, Warnungen und Fehler,
Warnungen im Steuerentwurf; Platzhalter laut `ReviewViewModel` und `Display.Warning`),
Übereinstimmung mit den Begriffen im übrigen Katalog (vor allem `CheckLineProduct`,
`CheckLinesSum`, `TablesLineItems`, `FieldNetTotal`/`FieldGrossTotal`, `TabTaxDraft`,
`ExcludedNoPosition`, `Corrected`, `EditHint`), Klammerbegriffe, Platzhalter, bidirektionale
Isolate im Arabischen, Typografie (geschützte Leerzeichen im Französischen, Doppelpunkte im
Japanischen) und Länge.

Ergebnis: `check_lang.py` meldet für alle 14 Kataloge OK; `dotnet test tests/MusicianTax.Desktop.Tests` (mit `ClippedTextTests` und `LocalizationTests`): 24 bestanden, 0 fehlgeschlagen.

## Änderungen

### Deutsch (`de`) – Quelltext

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `WarningLinesMismatch` | … ergeben nicht seine Summen; der Beleg wurde … | … ergeben nicht die Summen des Belegs; er wurde … | „seine“ bezog sich grammatisch unklar auf „#{0}“. |
| `LineWarningVat` | … Die Positionen tragen {0} USt, der Beleg {1}. | … Die USt der Positionen beträgt {0}, die des Belegs {1}. | „Positionen tragen USt“ ist unidiomatisch. |

### Englisch (`en`) – Quelltext (auch die `<summary>`-Kommentare in `Texts.cs` angepasst)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LinePurposeDocument` | As the document | Same as the document | Idiomatischer Listeneintrag. |
| `LineWarningVat` | Net + VAT of the lines do not give the gross total: the lines carry {0} VAT, the document {1}. | Net + VAT of the lines do not add up to the gross total: the VAT of the lines is {0}, that of the document {1}. | „give“/„carry“ unidiomatisch; wie Deutsch. |
| `WarningLinesMismatch` | …; it was split in proportion to them. | …; the document was split in proportion to the lines. | „it“/„them“ mehrdeutig. |

### Französisch (`fr`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LineTotal` | Montant de la ligne | Total de la ligne | Wie `CheckLineProduct` („total de la ligne“). |
| `LineWarningProduct` | … mais le montant de la ligne est {2}. | … mais le total de la ligne est {2}. | Dito. |
| `LineWarningNoTotal` | Ligne {0} : aucun montant de ligne. | Ligne {0} : aucun total de ligne. | Dito. |
| `LineErrorNoTotal` | Une ligne doit avoir un montant. | Une ligne doit avoir un total. | Dito. |
| `LineWarningVat` | HT + TVA des lignes ne donnent pas le total TTC : les lignes portent {0} de TVA, le justificatif {1}. | Le HT et la TVA des lignes ne donnent pas le total TTC : TVA des lignes {0}, TVA du justificatif {1}. | Satz ohne Artikel holprig; an neuen Quelltext angepasst. Geschützte Leerzeichen (U+00A0) beibehalten. |

### Russisch (`ru`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LineWarningProduct` | количество × цена = {1} … | количество × цена за единицу = {1} … | Wie `LineUnitPrice` und `CheckLineProduct`. |
| `LineWarningSum` | …; итог нетто: {1}, итог брутто: {2}. | …; сумма нетто: {1}, сумма брутто: {2}. | Wie `FieldNetTotal`/`FieldGrossTotal` und `CheckLinesSum` („сумма нетто“). |
| `LineWarningVat` | … не дают итог брутто: … | … не дают сумму брутто: … | Dito. |

### Polnisch (`pl`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LineTotal` | Kwota pozycji | Wartość pozycji | Wie `CheckLineProduct` („wartość pozycji“). |
| `LineWarningProduct` | … ale kwota pozycji to {2}. | … ale wartość pozycji to {2}. | Dito. |
| `LineWarningNoTotal` | Pozycja {0}: brak kwoty. | Pozycja {0}: brak wartości pozycji. | Dito. |
| `LineErrorNoTotal` | Pozycja musi mieć kwotę. | Pozycja musi mieć wartość. | Dito. |

### Bosnisch/Kroatisch/Serbisch (`hbs`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LineItemsHint` | … potvrda ih sprema … | … potvrda ih čuva … | Der Katalog verwendet „sačuvati“ (z. B. `Corrected`), nicht „spremiti“. |
| `LineWarningSum` | Zbroj stavki: … | Zbir stavki: … | Der Katalog verwendet „zbir“ (z. B. „zbirna“). |
| `WarningLinesMismatch` | … njegovim zbrojevima … | … njegovim zbirovima … | Dito. |

### Chinesisch (`zh`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `CheckLineProduct` (bestehender Schlüssel) | 数量 × 单价 ≠ 行金额 | 数量 × 单价 ≠ 明细金额 | Ein Begriff für den Positionsbetrag: Die neue Feldbeschriftung `LineTotal` und vier Warnungen/Fehler sagen „明细金额“ (wie im Japanischen „明細金額“). |

### Japanisch (`ja`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LineItemsHint` | … 他の訂正と一緒に … | … 他の修正と一緒に … | Der Katalog verwendet „修正“ für Korrekturen (`Corrected`, `EditHint`, `ActionCorrected`). |
| `LineErrorsBlock` | … 明細を訂正してください。 | … 明細を修正してください。 | Dito. |
| `WarningLinesMismatch` | #{0} の訂正済み明細 … | #{0} の修正済み明細 … | Dito. |
| `LineWarningProduct`, `LineWarningVat`, `LineWarningNoTotal`, `LineErrorInvalid`, `WarningLineNoPosition` | Doppelpunkt „：“ (volle Breite) | „: “ (ASCII mit Leerzeichen) | Der Katalog setzt sonst durchgehend „: “ (z. B. `ExcludedNoPosition`, `Corrected`); volle Breite nur bei Klammern. |

### Koreanisch (`ko`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LineItemsTitle` | 품목(Rechnungspositionen) | 품목 (Rechnungspositionen) | Klammerbegriffe stehen im Katalog mit Leerzeichen (z. B. `FieldVatTotal`, `ClassInvoice`). |
| `LineItemsHint` | … 다른 수정 사항과 함께 … | … 다른 정정 내용과 함께 … | „Korrekturen“ heißen im Katalog „정정“ (`Corrected`, `BusySavingCorrections`); „수정“ bleibt für „bearbeiten“. |
| `WarningLinesMismatch` | #{0}의 수정된 품목 … | #{0}의 정정된 품목 … | Dito. |

### Arabisch (`ar`)

| Schlüssel | Alt | Neu | Grund |
|---|---|---|---|
| `LineTotal` | مبلغ البند | إجمالي البند | Wie `CheckLineProduct` („إجمالي البند“). |
| `LineWarningProduct` | … لكن مبلغ البند {2}. | … لكن إجمالي البند {2}. | Dito. |
| `LineWarningNoTotal` | البند {0}: لا يوجد مبلغ للبند. | البند {0}: لا يوجد إجمالي للبند. | Dito. |
| `LineErrorNoTotal` | يحتاج كل بند إلى مبلغ. | يحتاج كل بند إلى إجمالي. | Dito. |
| `LineItemsHint` | عدّل البنود أو أضفها أو احذفها؛ … | يمكن تعديل البنود أو إضافتها أو حذفها؛ … | Der Katalog vermeidet die Befehlsform (vgl. `EditHint` „يمكن تعديل …“). |
| `LineErrorsBlock` | صحّح البنود المميَّزة قبل التأكيد. | يُرجى تصحيح البنود المميَّزة قبل التأكيد. | Dito (höfliche Form wie `BackupNewerVersion`). |
| `WarningLineNoPosition` | … حُذفت بنود … | … استُبعدت بنود … | „حُذفت“ = „gelöscht“ wäre mit dem Löschen einer Position verwechselbar; gemeint ist „ausgelassen“. |

`#{0}` steht in beiden Steuerentwurf-Warnungen weiterhin in `\u2066 … \u2069`; die übrigen
Platzhalter isoliert `Localizer` bei rechts-nach-links-Sprachen selbst.

## Ohne Änderung

Spanisch, Italienisch, Hindi und Türkisch: Bedeutung, Begriffe (`partida`/`voce`/`मद`/`kalem`,
„importe de la partida“/„importo della voce“/„मद राशि“/„kalem tutarı“ wie `CheckLineProduct`),
Netto/Brutto, Steuerentwurf und Anrede passen zum jeweiligen Katalog.

Alle Kataloge: Platzhalter identisch mit `en`; keine Pluralformen unter den neuen Schlüsseln;
keine englischen Reste; Klammerbegriff „(Rechnungspositionen)“ nur in `LineItemsTitle`
(nicht im Deutschen), in zh/ja mit Klammern voller Breite.

## Hinweise

- `s29-line-items.md` zeigt den Stand vor dieser Prüfung; maßgeblich sind die Kataloge.
- `LineErrorInvalid` („{0}: kein gültiger Wert: {1}“) erscheint auch für einen USt-Satz, der
  zwar lesbar, aber nicht erlaubt ist (z. B. 5 % auf einem Euro-Beleg). Das ist verständlich,
  aber ein eigener Text („nur 0 %, 7 % oder 19 %“) wäre hilfreicher – Vorschlag für später.
- `LineVatNone` („keiner“ / „none“ …) steht allein in der Auswahlliste; in allen Sprachen als
  „kein Satz“ verständlich, z. B. ar „لا شيء“.
