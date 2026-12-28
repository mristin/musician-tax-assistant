# Übersetzung: Arabisch (ar)

Datei: `src/MusicianTax.Desktop/Localization/Languages/ar.json`, Hocharabisch (Modern
Standard Arabic), alle 217 Schlüssel in der Reihenfolge von `en.json`, alle Platzhalter
erhalten. Dazu die Code-Unterstützung für Rechts-nach-links (RTL), die arabische
Pluralregel und die Doku. Nichts committet.

## `language`-Block

| Feld | Wert | Begründung |
|---|---|---|
| `name` | العربية | Eigenname |
| `direction` | `rtl` | neues, optionales Feld (Standard `ltr`), siehe unten |
| Ziffern | westlich 0–9 | `Display` kann ohnehin nur ASCII-Ziffern schreiben (keine ICU, keine Ziffernersetzung). Westliche Ziffern sind im Maghreb Standard und in der Golfregion im Geschäftsleben verbreitet. Vor allem stimmen Beträge, IBANs, Belegnummern und Daten so Zeichen für Zeichen mit den deutschen Belegen überein, mit denen die Nutzerin oder der Nutzer vergleicht. |
| Dezimal/Gruppe | `.` / `,` | CLDR `ar` mit lateinischen Ziffern (`latn`); die arabischen Trennzeichen ٫ ٬ gehören zu den arabisch-indischen Ziffern |
| `date` | `dd/MM/yyyy` | übliche Schreibweise; bleibt im RTL-Satz eine Zahlengruppe |
| `months` | يناير … ديسمبر | ägyptisch-golfarabische Namen (die levantinischen كانون الثاني … wären die Alternative); derzeit ungenutzt, da das Datum kein `MMM` hat |
| `money_eur` | `{0} €` | Betrag vor dem Zeichen wie im Deutschen; der ganze Betrag wird als LTR-Isolat gezeigt, also `-1,234.56 €` |
| `money_other` | `{0} {1}` | analog |
| `percent` | `{0}%` | CLDR `ar-latn` |

## Code

- **Plural** (`PluralText.cs`): `Kind.Arabic` mit zero (0), one (1), two (2), few
  (n % 100 = 3–10), many (n % 100 = 11–99), other (100–102, 1000 …).
- **Registrierung**: `UiLanguages.Order` (am Ende), `SystemLanguage` LCID-Primärsprache
  0x01 → `ar`; `LANG=ar_EG.UTF-8` funktioniert über `UiLanguages.Parse`.
- **Richtung**: `LanguageFormat.Direction` (`"direction"` im Katalog) statt einer
  Codeliste im Code: passt zu D35 („eine Sprache = eine JSON-Datei“), Hebräisch oder
  Persisch bräuchten nur ihre Datei (und ggf. eine Pluralregel).
  `MainWindowViewModel.FlowDirection` wird bei jedem Sprachwechsel gemeldet; das Hauptfenster
  bindet `FlowDirection`, und damit wird auch die Sprachauswahl beim ersten Start live
  gespiegelt. Die Dateidialoge sind native Dialoge des Betriebssystems.
- **Bleibt LTR** (Avalonia spiegelt wie WPF auch Bilder): Seitenvorschau
  (`ReviewView`, sonst war die Seite spiegelverkehrt; im ersten Screenshot gesehen und
  behoben), Eingabefelder der Belegwerte (sonst `-12,00 EUR` → `EUR 12,00-`), die deutsche
  EÜR-Tabelle, die Audit-Details (JSON) und das Logo.
- **Bidi-Isolierung** (nur in RTL-Sprachen, andere Sprachen bleiben byte-gleich):
  `Display` setzt Beträge, Zahlen, Prozente, Daten und Zeitstempel in U+2066 … U+2069 (LRI…PDI),
  `Localizer.Format` setzt jeden eingesetzten Wert in U+2068 … U+2069 (FSI…PDI): Ein
  lateinischer Name, ein Pfad oder eine Zahl ordnet den arabischen Satz nicht um, und ein
  arabischer Teiltext (z. B. die Pluralform in `Counts`) bleibt RTL. Die deutschen Formen
  `GermanAmount`/`GermanEur` (Korrektur-Parser, EÜR-Tabelle) bleiben ohne Steuerzeichen.
  Avalonia zeichnet für die Isolate keine Glyphen (in den Screenshots geprüft).
- **Steuerzeichen im Katalog** (als `\u…`-Escapes sichtbar):
  - `WarningVatUnknown`, `ExcludedSameTransaction`: `\u2066#{0}\u2069`, sonst stünde das `#`
    rechts von der Zahl.
  - `ModelsMissing`, `ErrorNoModels`: `\u2066--models <مجلد>\u2069`, sonst
    würden die Bindestriche ans Ende wandern.
  - `FieldIssuerVatId`: `(USt‑IdNr.\u200e)`, mit LRM nach dem Punkt: ohne ihn stand im Screenshot
    `(.USt‑IdNr)`. U+2011 ist erhalten.
- **Schriften**: Inter hat keine arabischen Glyphen; Avalonia/Skia fällt per fontconfig auf
  eine Systemschrift zurück (hier Noto Naskh Arabic / DejaVu Sans). Die Screenshots zeigen
  keine Tofu-Kästchen. Hinweis in README und CONTRIBUTING (Noto Sans Arabic oder DejaVu Sans), keine
  Schrift gebündelt.

## Übersetzungsentscheidungen

- **Anrede**: Das Arabische hat kein Sie/du, aber Imperative und Possessiva sind nach
  Geschlecht markiert. Ich habe sie deshalb meist vermieden: Knöpfe als Verbalnomen
  („فتح أرشيف أو إنشاؤه…“, „تأكيد والتالي“), Hinweise unpersönlich („يلزم …“, „يمكن …“,
  „يجب التحقق …“), `HintEntered` = „إدخال يدوي“ (manuelle Eingabe). Nur
  `WelcomeTitle` „مستنداتك، حاسوبك“ hat das (unvokalisierte, damit
  geschlechtsneutral lesbare) Possessivsuffix.
- **Beleg** = مستند; Plural nach Zahlwortregeln: مستند واحد / مستندان / 3–10 مستندات /
  11–99 مستندًا / 100+ مستند. Bei `zero` steht die Zahl mit dem Singular („0 مستند“), wie in
  Oberflächen üblich.
- **review** = مراجعة („تمت المراجعة“), **check** (Prüfregel) = فحص, also zwei verschiedene Wörter.
- **Audit-Log** = سجل التغييرات (Änderungsprotokoll), nicht „تدقيق“, das nach
  Betriebsprüfung klingt.
- **mapping ≠ match**: mapping = „جدول أسطر EÜR“ (Tabelle der EÜR-Zeilen), match =
  „مطابقة“. Die EÜR-Zeile ist „سطر في EÜR“, die Rechnungsposition dagegen „بند“, die
  USt-Zeile „سطر ضريبي“.
- **Gutschrift** (`SubtypeCreditNote`) = „كشف فوترة ذاتية يُعدّه العميل (Gutschrift)“,
  wörtlich „Abrechnung im Selbstfakturierungsverfahren, vom Kunden erstellt“. „فوترة ذاتية“ ist der
  übliche arabische Ausdruck für *self-billing*. Das Verb „يُعدّ“ (erstellt/bereitet vor) liest sich
  nicht so, als stelle der Kunde dem Nutzer etwas in Rechnung. Ausdrücklich **nicht** „إشعار دائن“.
- **Rechnungskorrektur** (`SubtypeCreditNoteIncoming`) = „إشعار دائن من المورّد“ (Gutschriftsanzeige
  des Lieferanten), die übliche Bezeichnung für die korrigierende Gutschrift.
- **Reverse charge** = „انتقال عبء الضريبة إلى متلقي الخدمة (§ 13b UStG)“ (Übergang der
  Steuerlast auf den Leistungsempfänger), beschreibt § 13b. Den Begriff „الاحتساب العكسي“
  aus den Golf-MwSt-Gesetzen habe ich bewusst vermieden, damit kein fremdes Regime anklingt.
- **USt/VAT** = ضريبة القيمة المضافة (ausgeschrieben, keine Abkürzung); „ضريبة المدخلات“
  (input tax der Golf-Staaten) kommt nicht vor.
- **Gedruckte USt-Angabe** = „عبارة ضريبة القيمة المضافة المطبوعة“ (der Vermerk auf dem Beleg),
  nicht „إقرار“ (Steuererklärung).
- **Finanzamt** = مكتب الضرائب (Finanzamt); **Steuerberater/in** = مستشار ضريبي (Steuerberater/in).
- **EÜR** bleibt; beim ersten Vorkommen (`WelcomeText`) „EÜR (كشف الربح على الأساس النقدي)“.
- **AI** = „ذكاء اصطناعي“, ausgeschrieben, denn eine übliche arabische Abkürzung gibt es nicht. Die Schreibweise ist
  in der ganzen Datei dieselbe (kommt nur einmal vor).
- **Kontoauszugszeile** = حركة (Buchung/Umsatz), Plural حركات.
- **Originale** = „الملفات الأصلية“, nicht „الأصول“, denn das hieße auch „Vermögenswerte“.
- **Dateinamen** `ExportFileName`/`BackupFileName` bleiben lateinisch (`documents.xlsx`,
  `archive-backup.zip`) wie im Hindi: Gemischte arabisch-lateinische Dateinamen werden in
  Dateimanagern umsortiert („xlsx.المستندات“), und die Dateien gehen oft an deutsche
  Steuerberater.
- **„Label: {0}“-Form** bei Feldnamen in Gründen eingehalten; wo ein Partizip mit {0}
  kongruieren müsste, steht ein Nomen: `ReasonIllegible` „{0}: تعذّرت القراءة“,
  `ReasonEInvoiceNotLocated` „{0}: القيمة من XML ولم يُعثر عليها في PDF“ (das Pronomen
  bezieht sich auf „القيمة“, nicht auf {0}). `Imported` verwendet femininen Singular für
  den unbelebten Plural („أُضيفت: {0}“), den Standard für Sachen.
- Arabische Satzzeichen ، ؛ , `…`, `–`, `·`, `≠`, `×` beibehalten.

## Unsichere Begriffe für die Prüfung

1. `SubtypeCreditNote` „كشف فوترة ذاتية يُعدّه العميل“: verständlich, aber lang. Ist
   „فاتورة ذاتية من العميل“ natürlicher?
2. `VatReverseCharge`: Umschreibung statt „الاحتساب العكسي“. Wäre der etablierte
   Begriff trotz Golf-Konnotation besser erkennbar?
3. `SubtypeContributionNotice` „إشعار تقدير الاشتراكات“ (Beitragsbescheid, z. B. KSK) und
   `SubtypePremiumNotice` „مطالبة بقسط التأمين“ (Beitragsrechnung): bitte prüfen, ob die
   Unterscheidung Bescheid/Rechnung klar wird.
4. `BackupTip`/`WelcomeArchive` „النسخ المسمّاة“ (benannte Kopien): Ist das klar, oder
   sollte es „نسخ بأسماء واضحة“ heißen?
5. `TablesVatRows` „سطر ضريبي“: kurz für „USt-Zeile“; „سطر ضريبة القيمة المضافة“ wäre
   eindeutiger, aber lang.
6. `ClassAdministrative` „رسالة من جهة رسمية“ (Behördenschreiben): Alternative
   „مراسلة حكومية“.
7. `QueueRisk`/`RiskCalibrated` „الخطورة“: Alternative „درجة الخطر“.
8. Pluralformen 11–99 mit Tanwin-Akkusativ („مستندًا“, „حركةً“, „مطابَقًا“), bei Adjektiven
   in Kongruenz. Bitte die Pluralformen von `PaymentsFromStatements` prüfen (Dual im Genitiv
   „كشفَي حساب بنكيين“).
9. `DraftMapping`: „جدول أسطر EÜR {0}“: Durch den Bidi-Algorithmus erscheint die ID
   optisch links von „EÜR“. Für Leser von rechts nach links stimmt die Reihenfolge, für
   deutsche Leser wirkt sie ungewohnt.

## Screenshots und Layout

`dotnet run --project dev/screenshots -- --language ar --shots review,payments,tax-draft,welcome,language`
nach (temporär, nicht aufbewahrt: shots-ar/) (docs/images unverändert).
Geprüft: Das Layout ist gespiegelt (Toolbar, Tabs, Spalten, Häkchen und Knöpfe auf der richtigen Seite),
die Seitenvorschau ist nicht gespiegelt, negative Beträge haben das Minus vorn, Daten und
Prozente sind lesbar, `#7` steht richtig, deutsche Begriffe in Klammern stehen richtig, alle
arabischen Glyphen sind vorhanden und nichts ist abgeschnitten. Unabhängig von Arabisch fällt
auf, dass „Bosanski/Hrvatski/Srpski“ in der Sprachauswahl (Breite 104) abgeschnitten wird;
das war schon vorher so.

## Prüfungen

- `python3 …/check_lang.py ar` → **OK**
- `dotnet build MusicianTax.slnx -warnaserror` → 0 Warnungen, 0 Fehler
- `dotnet test tests/MusicianTax.Desktop.Tests` → 20/20 bestanden (neu:
  `Right_to_left_languages_are_marked_and_isolate_their_values`, arabische Fälle in
  `Plural_rules_pick_the_forms_of_each_language` und ein Live-Wechsel auf Arabisch mit
  `FlowDirection` in `Switching_the_language_updates_the_whole_window_at_once`)
- `dotnet csharpier format` auf alle geänderten C#- und AXAML-Dateien
