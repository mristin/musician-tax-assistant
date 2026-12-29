# S25: Unabhängige Prüfung der neuen Texte (Zwecke, Prüfungen, Prüfgründe)

Datum: 2026-12-29. Geprüft wurden die 27 neuen Schlüssel in allen 14 Katalogen
`src/MusicianTax.Desktop/Localization/Languages/*.json`: 22 × `Purpose…`, `CheckCurrency`, `CheckVatRate`,
`CheckStatementBalance`, `ReasonRateFromRow` und `ReasonAmountFromBalance`. Grundlage: CONTRIBUTING.md
(Glossar, Regeln für Klammerbegriffe, RTL), D35, `mappings/de/euer-2026.json`, der Bericht
`s25-purposes.md` und die früheren Prüfberichte (`terms-review.md`, `ar-review.md`, `*-review.md`).
Nichts committet.

## Gesamturteil

Die Übersetzungen sind sachlich richtig und passen zu den Begriffen, die die Kataloge schon verwenden.
Gagen, Vermittlungsprovision, Fremdleistungen, Sozialversicherung, Lizenz- und Urheberrechtsvergütungen
und Finanzamt sind überall richtig wiedergegeben. Kein Begriff aus einem fremden Steuerrecht ersetzt einen
deutschen. Alle neun vorgeschriebenen Klammerbegriffe stehen in allen 13 nicht-deutschen Dateien genau in
der vorgeschriebenen Schreibung (per Skript geprüft), in zh/ja mit Vollbreitenklammern. Zwecke ohne
Klammerpflicht haben keine Klammern. `Finanzamt` heißt in jeder Datei so wie in `DraftNotForFiling`.

Genus im Hinweis `ExcludedNoPosition`: `PurposePrivate`/`Mixed`/`Unknown` richten sich nach dem Wort für
„Zweck“ und stimmen mit `ExcludedMixedPurpose` überein: fr *objet* (m.: privé, mixte, inconnu), it
*finalità* (f.: privata, mista, sconosciuta), es *finalidad* (f.: privada, mixta, desconocida), ru
*назначение* (n.: личное, смешанное, неизвестное), pl *cel* (m.: prywatny, mieszany, nieznany), hbs
*svrha* (f.: privatna, mješovita, nepoznata), ar *غرض* (m.: شخصي, مختلط, غير معروف). `Display.Purpose()`
wird nur in diesem Hinweis verwendet (geprüft). Die Adjektivformen tauchen also nirgends allein auf.

## Übergreifende Änderung: `ReasonRateFromRow` (alle 14 Sprachen)

Der Code (`Decoder.PrintedRowRate`) berechnet den Satz nicht. Er **sucht in der Zeile einen gedruckten
Satz**, dessen USt auf das Netto der Zeile die USt der Zeile ergibt. Die bisherigen Texte sagten
„erschlossen / déduit / deducido / выведена / 推算 / 推定 / 추정 …“. Das klingt, als sei der Satz errechnet
oder geschätzt worden und stehe gar nicht auf dem Beleg. In ja/ko („geschätzt“) war das deutlich irreführend.
Neu heißt es überall: „Satz in der Zeile gefunden, passend zu Netto und USt“.

| Sprache | vorher | nachher |
|---|---|---|
| en | VAT row: rate read by matching net and VAT | VAT row: rate found in the row by matching net and VAT |
| de | USt-Zeile: Satz aus Netto und USt erschlossen | USt-Zeile: Satz in der Zeile anhand von Netto und USt gefunden |
| fr | Ligne de TVA : taux déduit du HT et de la TVA | Ligne de TVA : taux trouvé sur la ligne d'après le HT et la TVA |
| it | Riga IVA: aliquota ricavata da netto e IVA | Riga IVA: aliquota trovata nella riga in base a netto e IVA |
| es | Línea de IVA: tipo deducido del neto y del IVA | Línea de IVA: tipo hallado en la línea a partir del neto y del IVA |
| ru | Строка НДС: ставка выведена из нетто и НДС | Строка НДС: ставка найдена в строке по нетто и НДС |
| pl | Wiersz VAT: stawka ustalona z kwot netto i VAT | Wiersz VAT: stawkę znaleziono w wierszu na podstawie kwot netto i VAT |
| zh | 增值税行：税率由净额和增值税推算 | 增值税行：根据净额和增值税在该行中找到税率 |
| ja | 税率別内訳: 税率を税抜と税額から推定 | 税率別内訳: 税抜と税額に合う税率を行内で特定 |
| ko | 부가가치세 행: 세율을 순액과 부가가치세로 추정 | 부가가치세 행: 순액과 부가가치세에 맞는 세율을 행에서 찾음 |
| hi | VAT पंक्ति: दर शुद्ध राशि और VAT से निकाली गई | VAT पंक्ति: शुद्ध राशि और VAT से मेल खाती दर पंक्ति में मिली |
| tr | KDV satırı: oran, net ve KDV tutarından çıkarıldı | KDV satırı: oran, net ve KDV tutarına göre satırda bulundu |
| hbs | Red PDV-a: stopa izvedena iz neto iznosa i PDV-a | Red PDV-a: stopa pronađena u redu prema neto iznosu i PDV-u |
| ar | سطر ضريبي: النسبة مستنتجة من الصافي والضريبة | سطر ضريبي: عُثر على النسبة في السطر بمطابقة الصافي والضريبة |

Den englischen Kommentar in `Texts.cs` (`/// <summary>` von `ReasonRateFromRow`) habe ich angepasst.
`s25-purposes.md` zeigt noch die alten Texte.

`ReasonAmountFromBalance` stimmt dagegen in allen Sprachen. `RunningBalance` berechnet jeden Betrag als
Differenz zweier Salden, „berechnet“ ist also richtig.

## Je Sprache

### de
- Die Namen passen zu den Zeilenbezeichnungen der EÜR-Zuordnung (Reparaturen und Wartung, Software und
  Lizenzen, Telekommunikation und Bürobedarf, Lizenz- und Urheberrechtsvergütungen). Fahrtkosten und
  Übernachtungskosten weichen bewusst von „Reisekosten (Fahrten/Übernachtung)“ ab. Ein Zweck ist feiner als
  eine Zeile, und Fahrtkosten sind der Begriff der Anlage EÜR. Das ist in Ordnung.
- `CheckVatRate` „USt entspricht weder 7 % noch 19 %“: Der Code prüft die USt-Summe gegen 7 % bzw. 19 % des
  Nettos. Der Text ist kurz, aber verständlich. Unverändert.
- Änderung: nur `ReasonRateFromRow` (siehe oben).

### en
- Fachlich richtig. „licence“ ist britische Schreibung. In en.json gibt es sonst keine Wörter, an denen man
  sich für eine Schreibweise entscheiden müsste. Unverändert.
- Änderung: `ReasonRateFromRow`.

### fr
- cachets, frais de déplacement/d'hébergement, commission d'agence, prestations de tiers: gut.
- Zweifel, unverändert: „sécurité sociale (Sozialversicherung)“ ist auch der Name des französischen
  Systems. Neutraler wäre „assurances sociales“. Wegen des Klammerbegriffs ist das Risiko eines
  Missverständnisses gering.
- Änderung: `ReasonRateFromRow`.

### it
- compensi per le esibizioni, provvigione d'agenzia, prestazioni di terzi: gut. „previdenza sociale“ ist
  im Italienischen als Oberbegriff üblich. Unverändert.
- Änderung: `ReasonRateFromRow`.

### es
- cachés, gastos de desplazamiento, comisión de agencia, servicios de terceros: gut. „oficina tributaria“
  passt zu `DraftNotForFiling`.
- Änderung: `ReasonRateFromRow`.

### ru
- гонорары за выступления, агентская комиссия, услуги сторонних исполнителей, социальное страхование,
  налоговая инспекция (wie `DraftNotForFiling`): gut.
- Änderung: `ReasonRateFromRow`.

### pl
- „usługi obce“ ist genau der polnische Buchhaltungsbegriff für Fremdleistungen. „urząd skarbowy“ passt zu
  `DraftNotForFiling`.
- Änderung: `ReasonRateFromRow`.

### zh
- 演出酬金, 经纪佣金, 外包服务, 社会保险, 税务局 (wie `DraftNotForFiling`): gut. Vollbreitenklammern sind
  richtig.
- Änderung: `ReasonRateFromRow` (推算 klang nach Berechnung).

### ja
- 出演料, 外注費, 交通費, 宿泊費, 税務署（Finanzamt）: gut. 外注費 ist ein japanischer Kontenname. Er ist aber
  allgemein und trifft Fremdleistungen. 私用 und 混在 passen zu `ExcludedMixedPurpose`.
- Zweifel, unverändert: 仲介手数料 erinnert auch an Maklergebühren (Immobilien). Wörtlich ist es richtig, und
  der Klammerbegriff macht es eindeutig.
- Änderung: `ReasonRateFromRow` (推定 = geschätzt, irreführend).

### ko
- 출연료, 에이전시 수수료, 외주 용역, 사회보험, 세무서(Finanzamt) 납부, 개인 용도: gut. Die Klammer
  steht mit und ohne Leerzeichen. Beides kommt schon im Katalog vor
  („은행 거래내역서 (Kontoauszug)“, „세무서(Finanzamt)“).
- Zweifel, unverändert: 레슨 사례비 (Honorar) ist richtig, aber etwas förmlich. 레슨비 wäre geläufiger.
- Änderung: `ReasonRateFromRow` (추정 = geschätzt, irreführend).

### hi
- परफ़ॉर्मेंस शुल्क, रॉयल्टी और लाइसेंस शुल्क und परफ़ॉर्मेंस अनुबंध, रॉयल्टी स्टेटमेंट passen zueinander. कर कार्यालय
  (Finanzamt) steht wie in `DraftNotForFiling`. बाहरी सेवाएँ (externe Leistungen) trifft Fremdleistungen.
- Änderung `PurposeAccessories`: „सहायक सामग्री“ → „सहायक उपकरण“. सामग्री heißt Material oder Stoff.
  Gemeint ist Zubehör für Instrumente (Saiten, Ständer, Koffer), und dafür ist उपकरण (Gerät, Ausrüstung)
  das übliche Wort.
- Änderung: `ReasonRateFromRow`.

### tr
- sahne ücretleri, telif ve lisans ücretleri, ajans komisyonu, dışarıdan alınan hizmetler: gut. „vergi
  dairesine (Finanzamt)“ steht wie in `DraftNotForFiling`. „KDV, %7 veya %19 ile uyuşmuyor“ ist natürlich.
- Änderung `PurposePrivate`: „özel“ → „özel kullanım“. Allein steht „özel“ auch für „besonders/speziell“, und
  „…: özel“ ist mehrdeutig. „özel kullanım“ (private Nutzung) ist eindeutig.
- Änderung: `ReasonRateFromRow`.

### hbs
- Die Lautung ist ijekavisch, wie im Rest der Datei. honorari za nastupe/podučavanje passen zu „ugovor o
  nastupu/podučavanju“. „uplata poreznoj upravi (Finanzamt)“ passt zu `DraftNotForFiling`. Das Genus der
  Zweck-Adjektive passt zu „svrha“ und zu `ExcludedMixedPurpose` („mješovita ili nepoznata svrha“).
- Änderung `PurposeSubcontractor`: „usluge podizvođača“ → „usluge trećih osoba“. Das war die vom Übersetzer
  markierte Unsicherheit. Fremdleistungen sind alle von Dritten bezogenen Leistungen, nicht nur
  Unteraufträge. „podizvođač“ wirkt im Kroatischen eher bosnisch-serbisch (HR auch
  „podizvoditelj/podugovaratelj“). „usluge trećih osoba“ ist in allen drei Standards neutral und
  entspricht en/fr/it/es/ar („Leistungen Dritter“).
- Am Rande, unverändert: „uredski materijal“ ist HR/BA, RS sagt eher „kancelarijski“. Das folgt der
  Mehrheitsregel aus `hbs-translation.md`.
- Änderung: `ReasonRateFromRow`.

### ar
- „شخصي“ für *private* (die Rückfrage des Übersetzers): bleibt. „خاص“ hieße auch „besonders/speziell“.
  „شخصي“ (persönlich) trifft die private Nutzung und stimmt im Maskulinum mit „الغرض“ überein.
- أجور الأداء الفني und عقد أداء فني passen zueinander, ebenso عوائد حقوق المؤلف und `ClassRoyaltyStatement`.
  مكتب الضرائب steht wie in `DraftNotForFiling`. „الضمان الاجتماعي“ ist als Oberbegriff üblich. Für
  „Golf-Begriffe“ gibt es keinen Anlass.
- Bidi: Klammerbegriffe in lateinischer Schrift in normalen Klammern. Jeder endet auf einen Buchstaben,
  daher ist kein LRM nötig. Der eingesetzte Zweck wird von `Localizer.Format` als FSI isoliert. Die
  Prozentangaben in `CheckVatRate` sind LRI…PDI.
- Änderung `CheckVatRate`: „الضريبة لا تساوي ⁦7%⁩ ولا ⁦19%⁩“ → „الضريبة لا تطابق نسبة ⁦7%⁩ ولا ⁦19%⁩“.
  Ein Steuerbetrag kann keinem Prozentsatz „gleich sein“. Gemeint ist „entspricht nicht dem Satz von 7 %/19 %“.
  Die Isolate bleiben erhalten.
- Zweifel, unverändert: „تكاليف الإقامة“ lässt sich auch als Aufenthalt lesen. „تكاليف المبيت“ wäre
  genauer, „الإقامة“ ist für Hotelkosten aber üblich.
- Änderung: `ReasonRateFromRow`.

## Hinweise zu bestehenden Texten

Ich habe keinen Widerspruch zwischen den neuen und den bestehenden Schlüsseln gefunden. Bestehende Texte
habe ich nicht geändert.

## Offene Punkte

- Die Sprachkenntnis dieser Prüfung ist maschinell. Am ehesten sollten Muttersprachler ko (레슨 사례비),
  ja (仲介手数料), fr (sécurité sociale) und ar ansehen.
- Lange Zwecke (z. B. `PurposeRoyalties` mit dem langen Klammerbegriff) sind nicht im echten Fenster
  geprüft. Sie stehen in einer Listenzeile des Steuerentwurfs. Das ist der bekannte TODO-Punkt zu langen
  Texten.

## Prüfungen

- Skript: Klammerbegriffe aller 9 Pflicht-Zwecke in allen 13 Dateien genau vorhanden (zh/ja `（…）`), keine
  Klammern bei den übrigen Zwecken → OK.
- `python3 check_lang.py <code>` für en, de, fr, it, es, ru, pl, zh, ja, ko, hi, tr, hbs, ar → alle **OK**.
- `dotnet test tests/MusicianTax.Desktop.Tests` → **21 bestanden, 0 fehlgeschlagen, 0 übersprungen**.

## Geänderte Dateien

- `src/MusicianTax.Desktop/Localization/Languages/*.json` (alle 14: `ReasonRateFromRow`; zusätzlich hi
  `PurposeAccessories`, tr `PurposePrivate`, hbs `PurposeSubcontractor`, ar `CheckVatRate`)
- `src/MusicianTax.Desktop/Localization/Texts.cs` (nur der englische Kommentar von `ReasonRateFromRow`)
- `docs/translations/s25-review.md` (dieser Bericht)
