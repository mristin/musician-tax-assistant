# Prüfung: Arabisch (ar)

Unabhängige Prüfung von `src/MusicianTax.Desktop/Localization/Languages/ar.json` gegen
`en.json` und `de.json` sowie der RTL-Codeänderungen. Grundlage waren die
Übersetzungsnotiz `ar-translation.md`, CONTRIBUTING (Glossar, deutsche Begriffe in Klammern,
RTL), D35 und die bisherigen Prüfberichte. Nichts committet.

## Gesamturteil

Die Übersetzung ist sachlich richtig und in gutem Hocharabisch. Alle Platzhalter sind
erhalten, die steuerlichen Begriffe stimmen, und kein Begriff aus dem Mehrwertsteuerrecht der
Golfstaaten, Ägyptens oder Saudi-Arabiens wird untergeschoben:

- **Gutschrift** (§ 14 Abs. 2 UStG) ist als Selbstfakturierung durch die Kundin oder den
  Kunden wiedergegeben (Einnahme). Die Rechnungskorrektur eines Lieferanten ist „إشعار دائن من
  المورّد“. Die beiden sind sauber getrennt.
- **§ 19, § 4 Nr. 12/20/21 und § 13b UStG** stehen jeweils mit dem deutschen Paragrafen in
  Klammern.
- **Umsatzsteuer und Vorsteuer**: ضريبة القيمة المضافة. Den Golf-Begriff „ضريبة المدخلات“
  gibt es in der Datei nicht.
- **EÜR-Schema ≠ Zuordnung**: Das EÜR-Schema heißt „جدول أسطر EÜR“, die Zuordnung „مطابقة“.
  Es sind zwei verschiedene Wörter.
- **USt‑IdNr.** behält U+2011 (geprüft).

Ich habe 10 Stellen geändert (Grammatik, Wortwahl, eine juristische Ungenauigkeit). Im Code
habe ich keinen Fehler gefunden.

## Änderungen

| Schlüssel | vorher | nachher | Grund |
|---|---|---|---|
| `VatReverseCharge` | انتقال **عبء الضريبة** إلى متلقي الخدمة (§ 13b UStG) | انتقال **الالتزام بالضريبة** إلى متلقي الخدمة (§ 13b UStG) | „العبء الضريبي“ ist im Steuerfachjargon die wirtschaftliche Steuerlast (Inzidenz). § 13b verlagert aber die **Steuerschuld**, also die rechtliche Zahlungspflicht. „الالتزام بالضريبة“ (Steuerpflicht/-schuld) trifft „Steuerschuldnerschaft des Leistungsempfängers“. Den Golf-Begriff „الاحتساب العكسي“ habe ich weiterhin bewusst vermieden (Frage 2: Die Umschreibung plus „§ 13b UStG“ ist eindeutiger als ein Begriff aus einem fremden Steuerrecht). |
| `QueueRisk` | الخطورة {0} | مستوى الخطر {0} | „الخطورة“ heißt eher Schwere oder Gefährlichkeit. Für einen Risikowert ist „مستوى الخطر“ (Risikostufe) üblich. Bewusst nicht „درجة الخطر“, weil „الدرجة“ schon für *score* steht (`HintScore`, `PaymentsScore`) (Frage 7). |
| `RiskCalibrated` | الخطورة {0} (معايَرة) | مستوى الخطر {0} (معايَر) | wie oben; das Partizip ist an das maskuline „مستوى“ angeglichen |
| `RiskUncalibrated` | الخطورة {0} (غير معايَرة) | مستوى الخطر {0} (غير معايَر) | wie oben |
| `EditHint` | … (**فارغ** = غير موجودة في المستند). التأكيد يحفظها، **ويعلّم المستند بأنه تمت مراجعته**، ويتعلّم تخطيطه. | … (**فارغة** = غير موجودة في المستند). التأكيد يحفظها، **ويضع على المستند علامة «تمت المراجعة»**، ويتعلّم تخطيطه. | (1) Kongruenz: Bezugswort ist „قيمة“ (fem.), und das zweite Glied „موجودة“ war schon feminin. (2) „يعلّم“ ist unvokalisiert als „lehrt“ lesbar und stand direkt neben „يتعلّم“ (lernt). Das war missverständlich, deshalb jetzt eindeutig „setzt die Markierung ‚geprüft‘“. |
| `Skip` | تخطٍّ | تخطي | Die Form mit Tanwin ist grammatisch korrekt, wirkt auf einem Knopf aber ungewohnt. In arabischen Oberflächen ist „تخطي“ üblich. |
| `ExcludedSameTransaction` | العملية نفسها **كالمستند** ⁦#{0}⁩ | العملية نفسها **المسجّلة في المستند** ⁦#{0}⁩ | „كالمستند“ heißt „wie das Dokument“. Gemeint ist derselbe Vorgang wie bei Beleg #n, deshalb „derselbe Vorgang, der in Beleg #n erfasst ist“. Das LRI/PDI um `#{0}` ist erhalten. |
| `PaymentsFromStatements.two` | من كشفَي حساب **بنكيين** | من كشفَي حساب **بنكي** | „بنكي“ bestimmt „حساب“ (Bankkonto), wie im Singular „كشف حساب بنكي“ (`ClassBankStatement`), und bleibt deshalb Singular-Genitiv. Der Dual „بنكيين“ hätte sich auf „كشفَي“ bezogen, und die Formen wären untereinander uneinheitlich gewesen (Frage 8). |
| `PaymentsFromStatements.few` | من {0} كشوف حساب **بنكية** | من {0} كشوف حساب **بنكي** | wie oben, einheitlicher Bezug auf „حساب“ |
| `PaymentsFromStatements.many` | من {0} كشفَ حساب **بنكيًا** | من {0} كشفَ حساب **بنكي** | wie oben. Das Akkusativ-Tamyīz steht im Status constructus („كشفَ حسابٍ“), das Adjektiv zu „حساب“ also im Genitiv. |

## Geprüft, unverändert

- **Plurale** (zero/one/two/few/many/other) in allen 9 Pluraltexten geprüft. Dual mit
  angeglichenem Adjektiv (مستندان مطابَقان / محتسَبان, سطران ضريبيان, حركتان), 3–10 mit
  Plural (مستندات, بنود, أسطر, حركات, كشوف), 11–99 mit Singular-Akkusativ und Tanwin
  (مستندًا, بندًا, سطرًا ضريبيًا, حركةً). 100+ mit Singular-Genitiv. `one`/`two` ohne Zahl
  sind richtig („مستند واحد“, „مستندان“). `zero` = „0 مستند“ ist in Oberflächen üblich.
  Adjektive bei unbelebten Pluralen stehen im femininen Singular (مستندات مطابَقة).
- **Frage 1** `SubtypeCreditNote` „كشف فوترة ذاتية يُعدّه العميل (Gutschrift)“: bleibt so.
  „فاتورة ذاتية من العميل“ würde wieder nach einer Rechnung der Kundin oder des Kunden an
  den Nutzer klingen, und genau dieses Missverständnis soll vermieden werden. Die Länge ist im
  Dropdown für die Belegart nicht im Fenster geprüft (siehe unten).
- **Frage 3** Beitragsbescheid „إشعار تقدير الاشتراكات“ (Festsetzungsbescheid) gegenüber
  Beitragsrechnung „مطالبة بقسط التأمين“ (Zahlungsaufforderung über eine Prämie): Die
  Unterscheidung ist klar.
- **Frage 4** „النسخ المسمّاة“: verständlich, und es entspricht „benannte Kopien“. Bleibt.
- **Frage 5** „سطر ضريبي“: In allen Prüfregeln (`CheckGroupRate` usw.) wird es einheitlich
  verwendet, und der Zusammenhang (Netto/USt) ist eindeutig. Bleibt.
- **Frage 6** „رسالة من جهة رسمية“: Das trifft „Behörde“ besser als „حكومية“ (KSK, GEZ und
  Kammern sind keine Regierung). Bleibt.
- **Frage 9** `DraftMapping`: Im Screenshot steht „جدول أسطر EÜR de-euer-2026، الإصدار
  0.2.0“. Von rechts gelesen ist die Reihenfolge richtig (Schema EÜR, dann ID). Bleibt.
- **Anrede**: geschlechtsneutral über Verbalnomen und unpersönliche Formen. „مستشار ضريبي
  (Steuerberater/in)“ ist das generische Maskulinum. Das ist hier keine Anrede, und das
  deutsche „/in“ in der Klammer zeigt beide Formen. Bleibt.
- **`language`-Block**: `rtl`, westliche Ziffern, `.`/`,` (CLDR ar-latn), `dd/MM/yyyy`,
  `{0} €`, `{0}%`. Das passt dazu, dass `Display` nur ASCII-Ziffern schreibt.
- **Steuerzeichen**: LRI…PDI um `#{0}` und `--models <مجلد>`, LRM nach `USt‑IdNr.`. Alle
  sitzen richtig, und die Screenshots bestätigen es.

## Code (Stichprobe)

- `Display`: LRI…PDI nur bei RTL (`Localizer.LeftToRight`). `Money` setzt das Minuszeichen
  innerhalb des Isolats, und `GermanAmount`/`GermanEur` bleiben ohne Steuerzeichen.
  - Die Eingabefelder der Prüfansicht (`FieldViewModel.PresentText`) zeigen
    `visible_text` oder `GermanAmount`. Der Korrektur-Parser bekommt also keine
    Steuerzeichen.
  - Die EÜR-Tabelle verwendet `GermanEur`.
  - Export (XLSX/CSV), Sicherung und gespeicherter Steuerentwurf (Markdown/JSON) entstehen
    in den Kernbibliotheken ohne `Localizer`/`Display`, und die Dateinamen stammen aus dem
    Katalog bzw. sind fest (`steuer-entwurf-<Jahr>.md`). Dort kommen also keine Steuerzeichen
    hinein.
- `Localizer.Format`: FSI…PDI nur bei RTL. Für LTR-Sprachen ist die Ausgabe unverändert, das
  deckt der Test `Right_to_left_languages_are_marked_and_isolate_their_values` ab.
  `Money`/`Percent` rufen jetzt `string.Format` direkt auf. Für LTR ist das gleichwertig.
- `PluralText`: Die Arabisch-Regel entspricht CLDR, und `mod100` gilt auch für 103/111/1003
  (getestet).
- `FlowDirection`: wird beim Sprachwechsel gemeldet. Seitenvorschau, Eingabefelder,
  EÜR-Tabelle, Audit-Details und Logo bleiben LTR.
- `"#" + id` in Zuordnungs-, Ausschluss- und Audit-Zeilen ist **nicht** isoliert. Das ist
  unkritisch: Nach Regel W5 wird `#` vor Ziffern zu EN, und im Screenshot steht `#14`
  richtig.

## Screenshots

`dotnet run --project dev/screenshots -- --language ar --shots review,payments,tax-draft,language,welcome --out (temporär, nicht aufbewahrt: review-ar)
(docs/images unverändert), nach den Änderungen erzeugt.

- **Spiegelung**: Das Layout ist gespiegelt (Toolbar, Tabs, Spalten, Kontrollkästchen).
  Seitenvorschau, Belegfelder und die deutsche EÜR-/USt-Tabelle bleiben LTR.
- **Werte**: Beträge (`-1,018.63 €`, Minus vorn), Daten (`28/03/2026`), Prozente
  (`مستوى الخطر 12%`), `#7` und Zähler („16 مستندًا · 16 للمراجعة“) sind richtig geordnet.
- **Klammern**: Deutsche Begriffe in Klammern werden richtig gespiegelt („فاتورة (Rechnung)“,
  „(USt‑IdNr.)“, „(Kleinunternehmer, § 19 UStG)“, „(Finanzamt)“).
- **Schrift**: Es fehlen keine Glyphen, und nichts Arabisches ist abgeschnitten.

## Offene Punkte

- Die Dropdown-Liste der Belegart (`SubtypeCreditNote`, lange Texte) ist im echten Fenster
  nicht geöffnet worden. Das deckt sich mit dem bekannten TODO für lange Texte.
- Bereits vorher so und nicht arabisch-spezifisch: „Bosanski/Hrva…“ wird in der Sprachauswahl
  abgeschnitten.
- Die Arabisch-Kenntnis dieser Prüfung ist maschinell. Vor einer Veröffentlichung wäre der
  Blick einer arabischen Muttersprachlerin oder eines Muttersprachlers mit Steuerkenntnissen
  sinnvoll, besonders bei `VatReverseCharge` und `SubtypeCreditNote`.

## Prüfungen

- `python3 (temporär, nicht aufbewahrt: check_lang.py) ar` → OK
- `dotnet build MusicianTax.slnx -warnaserror` → 0 Warnungen, 0 Fehler
- `dotnet test tests/MusicianTax.Desktop.Tests` → 20/20 bestanden
