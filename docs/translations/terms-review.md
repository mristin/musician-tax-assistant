# Unabhängige Prüfung der Begriffe aus der Bereinigung (Gutschrift, Steuer-Mapping, USt-IdNr.)

Datum: 2026-12-28. Geprüft: `src/MusicianTax.Desktop/Localization/Languages/*.json` gegen das Glossar in
CONTRIBUTING.md („Interface languages and translations“) und gegen `docs/translations/cleanup-report.md`.
Schlüssel, Reihenfolge, Platzhalter und deutsche Klammerbegriffe sind unverändert geblieben.

## A1. `SubtypeCreditNote` (Gutschrift nach § 14 Abs. 2 UStG) und `SubtypeCreditNoteIncoming`

Maßstab: Der Begriff muss „Abrechnung durch den Auftraggeber / Self-Billing“ bedeuten (Einnahmebeleg des
Musikers). Er darf nicht wie eine Rechnungskorrektur klingen und kein lokales Steuerrechtsinstitut
gleichsetzen, das etwas anderes bedeutet. Er darf auch nicht so klingen, als stelle der Kunde dem Musiker
etwas in Rechnung.

| Sprache | vorher | nachher | Begründung |
|---|---|---|---|
| de | Gutschrift (Abrechnung des Auftraggebers) | unverändert | Eindeutig. Unterscheidet sich klar von „Gutschrift eines Lieferanten (Rechnungskorrektur)“. |
| en | self-billing statement (Gutschrift) | unverändert | Das ist der fachlich übliche Begriff (Richtlinie 2006/112/EG, Art. 224). |
| fr | autofacture (Gutschrift) | unverändert | „Autofacturation“ ist der französische Begriff für Self-Billing (Art. 289 I-2 CGI). Er ist nicht mit „avoir“ verwechselbar. |
| it | fattura emessa dal committente (Gutschrift) | unverändert | Klar. Das Wort „autofattura“ wurde zu Recht vermieden, denn in Italien bezeichnet es vor allem die Selbstrechnung beim Reverse-Charge. |
| es | autofactura (Gutschrift) | **factura emitida por el cliente (Gutschrift)** | In Spanien steht „autofactura“ umgangssprachlich vor allem für Eigenverbrauch und Reverse-Charge (inversión del sujeto pasivo). Ein Musiker liest es als „Rechnung an sich selbst“. Die neue Formulierung beschreibt den Sachverhalt (facturación por el destinatario) und passt zu it/zh/ja/ko. |
| pl | Gutschrift (samofakturowanie) | **faktura wystawiona przez nabywcę (Gutschrift)** | Sachlich war das richtig, aber die Reihenfolge widersprach der Konvention (Landessprache zuerst, Deutsch in Klammern). Außerdem bezeichnet „samofakturowanie“ das Verfahren, nicht den Beleg. „Faktura wystawiona przez nabywcę“ ist der Wortlaut von Art. 106d des polnischen VAT-Gesetzes. Der Begriff ist klar von „nota kredytowa dostawcy“ getrennt. |
| ru | счёт, выставленный заказчиком (Gutschrift) | **счёт, составленный заказчиком (Gutschrift)** | „Выставить счёт“ heißt „jemandem eine Rechnung zur Zahlung stellen“. Man liest daraus, dass der Kunde vom Musiker Geld verlangt, also das Gegenteil. „Составленный“ (erstellt, ausgefertigt) beseitigt diese Lesart. Der Begriff bleibt klar getrennt von „кредит-нота поставщика“. |
| zh | 客户开具的结算单（Gutschrift） | unverändert | „Vom Kunden ausgestellte Abrechnung“: klar als Einnahme erkennbar, kein Bezug zu 红字发票 oder 贷记单. |
| ja | 発注者作成の精算書（Gutschrift） | unverändert | Klar. Das japanische Institut 仕入明細書 (Einkaufsaufstellung des Käufers) wurde zu Recht nicht gleichgesetzt. |
| ko | 발주자 발행 정산서 (Gutschrift) | unverändert | Klar. 역발행 세금계산서 (koreanisches Institut) wurde zu Recht vermieden. |
| hi | सेल्फ़-बिलिंग स्टेटमेंट (Gutschrift) | **ग्राहक द्वारा तैयार भुगतान विवरण (Gutschrift)** | Die englische Umschrift ist für viele Leser undurchsichtig. Im indischen GST-Kontext erinnert sie an die „self-invoice“ beim Reverse-Charge, also an die Gegenrichtung. Neu: „vom Kunden erstellte Zahlungsaufstellung“. Das ist klar als Einnahme erkennbar und entspricht zh/ja/ko. |
| tr | alıcının düzenlediği fatura (Gutschrift) | **müşterinin düzenlediği fatura (Gutschrift)** | In derselben Datei bedeutet „Alıcı“ den Rechnungsempfänger (`FieldRecipientName`). „Vom Empfänger ausgestellte Rechnung“ wäre damit widersprüchlich oder missverständlich. „Müşteri“ (Kunde) ist eindeutig. |
| hbs | račun koji izdaje naručitelj (Gutschrift) | unverändert | Klar. „Izdavati“ ist neutral (ausstellen) und entspricht der kroatischen Formulierung im ZPDV (Ausstellung durch den Kunden). Die Wortformen passen zum Rest der Datei (z. B. „izdavatelja“). |

`SubtypeCreditNoteIncoming` (Lieferanten-Gutschrift = Korrektur, „(Rechnungskorrektur)“): Er ist in allen
13 Sprachen klar unterschieden. Die Korrekturbegriffe sind avoir, nota di credito, nota de crédito, nota
kredytowa, кредит-нота, 贷记单, クレジットノート, 크레딧 노트, क्रेडिट नोट, alacak dekontu und knjižno odobrenje,
jeweils mit „Lieferant“. Keiner davon ähnelt dem Self-Billing-Begriff. Es gab keine Änderungen.

## A2. Deutsch „Steuerschema“ → **„EÜR-Schema“**

Geprüfte Kandidaten:

- **Steuerschema:** Das Wort ist unspezifisch. Es klingt nach „Steuermodell/Steuergestaltung“ oder nach einem
  Prüfungs- bzw. Berechnungsschema und sagt nicht, worauf es sich bezieht.
- **Steuerzuordnungstabelle:** zu lang für die Statuszeile, und es enthält „Zuordnung“.
- **EÜR-Zuordnung:** Es kollidiert mit der Zahlungszuordnung („Zuordnung“, „Neu zuordnen“, „Zuordnungsmodell“).
- **Kontenzuordnung:** Es ist fachlich falsch, weil es um Zeilen der Anlage EÜR geht, nicht um Konten
  (SKR). Außerdem enthält es „Zuordnung“.
- **EÜR-Schema:** kurz, nennt den Bezug (Aufbau und Zeilen der Anlage EÜR) und hat keine Überschneidung
  mit „Zuordnung“. Ein Steuerberater versteht darunter sofort die Gliederung der EÜR, auf die die Belege
  verteilt werden.

Entscheidung: **EÜR-Schema**. Geändert wurden `DraftMapping` („EÜR-Schema {0} Version {1}, Status {2}. …“),
`DraftNoMapping` („Kein EÜR-Schema gefunden (…)“) und `WarningMappingUnreviewed` („Das EÜR-Schema ist
ungeprüft: …“). Das Genus bleibt neutral, „es geprüft hat“ stimmt also weiter.

## A3. Türkisch „(Vergi) atama tablosu“ → **„EÜR satır tablosu“**

„Atama“ bedeutet im allgemeinen Sprachgebrauch vor allem „Ernennung“ (z. B. Beamtenernennung), als
IT-Begriff „Zuweisung“. „Vergi atama tablosu“ ist eine unnatürliche Kollokation und liest sich etwa wie
„Steuerzuweisungs-/Steuerernennungstabelle“. Andere Alternativen scheiden aus. „Karşılık tablosu“ ist
gefährlich, weil „karşılık“ in der Buchhaltung „Rückstellung“ bedeutet. „Eşleme“ kollidiert mit
„eşleştirme/eşleşme“ (Zahlungsabgleich).

Entscheidung: **„EÜR satır tablosu“** („Tabelle der EÜR-Zeilen“). Das passt zu `ExcludedNoPosition`
(„EÜR satırı yok“) und zu de „EÜR-Schema“ und ist klar von „eşleştirme“ getrennt. Geändert wurden
`DraftMapping`, `DraftNoMapping` und `WarningMappingUnreviewed`.

Das Glossar in CONTRIBUTING.md wurde angepasst: Zeile „tax mapping ≠ match“ mit de EÜR-Schema und
tr EÜR satır tablosu / eşleştirme. In der Gutschrift-Zeile steht jetzt ein Hinweis, Verben wie ru
„выставленный“ und tr „alıcı“ zu vermeiden.

## B. Geschütztes Trennzeichen in „USt-IdNr.“

Befund zur Schrift:

- Avalonia.Fonts.Inter 12.1.6 (die verwendete Version, `AvaloniaVersion`) enthält Inter Thin, Light,
  Regular, Medium, SemiBold und Bold. Ich habe die Schnitte aus `Avalonia.Fonts.Inter.dll` extrahiert und
  mit fontTools geprüft. Alle sechs haben eine Glyphe für **U+2011 NON-BREAKING HYPHEN** (`uni2011`,
  Breite 1008 gegenüber 1296 beim normalen Bindestrich).
- U+2060 WORD JOINER fehlt in Inter. Diese Alternative wäre also schlechter gewesen.
- Fallback-Schriften für CJK und Devanagari: Avalonia wählt die Schrift pro Zeichen. „USt‑IdNr.“
  besteht nur aus Latin-Zeichen und wird daher auch in ja/zh/ko/hi mit Inter gesetzt. Auf dem System haben
  zusätzlich Noto Sans u. a. U+2011.

Änderung: In allen 13 Dateien steht jetzt „USt‑IdNr.“ mit U+2011 statt „USt-IdNr.“. Das betrifft jeweils
nur `FieldIssuerVatId`, das einzige Vorkommen. Betroffen sind die Klammerbegriffe in allen
nicht-deutschen Dateien und das Feldlabel „USt‑IdNr. des Ausstellers“ in de.json. Platzhalter und sonstiger
Text sind unberührt. In CONTRIBUTING.md vermerkt jetzt die Tabelle der Klammerbegriffe U+2011 für
`FieldIssuerVatId`.

Sichtprüfung: Screenshots mit `dev/screenshots --shots review`:

- ru: (temporäre Datei, nicht aufbewahrt: shots-nbh-ru/review-ru.png). Das Label lautet
  „Номер НДС отправителя (USt‑IdNr.)“. Es bricht vor der Klammer um, und „(USt‑IdNr.)“ steht geschlossen in
  einer Zeile. Der Bindestrich wird korrekt dargestellt.
- ja: (temporäre Datei, nicht aufbewahrt: shots-nbh-ja/review-ja.png). Das Label lautet
  „発行者の付加価値税ID（USt‑IdNr.）“. „税ID（USt‑IdNr.）“ steht in einer Zeile, der Bindestrich ist sichtbar
  und es fehlt keine Glyphe (kein Tofu).

## Validierung und Tests

- `check_lang.py` für de, en, es, fr, hbs, hi, it, ja, ko, pl, ru, tr, zh: alle **OK**.
- `dotnet test tests/MusicianTax.Desktop.Tests`: **18 bestanden, 0 fehlgeschlagen, 0 übersprungen**.

## Geänderte Dateien

- `src/MusicianTax.Desktop/Localization/Languages/{de,en,es,fr,hbs,hi,it,ja,ko,pl,ru,tr,zh}.json`
  - U+2011 überall
  - Begriffe in de, es, pl, ru, hi, tr
- `CONTRIBUTING.md` (Glossar)
- `docs/translations/terms-review.md` (dieser Bericht)

Es wurde nichts committet. models/, configs/, dev/training, docs/progress, EVALUATION.md und DESIGN.md habe
ich nicht angefasst. fontTools wurde nur temporär im Scratchpad installiert, nicht in `.venv`.
