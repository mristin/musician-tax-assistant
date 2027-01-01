# Bereinigung der Übersetzungen (S19) – Bericht

Die Befunde der elf Prüfberichte (`docs/translations/<code>-review.md`) habe ich in der Quelle (en/de), im Code und in allen 13 Sprachdateien umgesetzt. Danach kam die Zusatzanforderung dazu: die wichtigen deutschen Begriffe in Klammern in allen nicht-deutschen Dateien. Nichts ist committet.

## 1. Änderungen an Quelle und Code

### Gutschrift (`SubtypeCreditNote`)
- `credit_note` ist die Gutschrift nach § 14 Abs. 2 UStG: Der Auftraggeber (Agentur, Plattform) rechnet ab, die Richtung ist Einnahme. Das ist bestätigt durch Realization.cs („Gutschrift (Abrechnung)“ / „Self-billing statement“), CiiXml.cs (Code 389) und DESIGN.md („credit note (self-billed, or from a supplier)“).
- en: „self-billing statement (Gutschrift)“. de: „Gutschrift (Abrechnung des Auftraggebers)“.
- de `SubtypeCreditNoteIncoming`: „Gutschrift eines Lieferanten (Rechnungskorrektur)“. Beide deutschen Begriffe sind damit eindeutig.
- Korrigiert in it, es, ru, zh, ja, ko, hi, tr und hbs. Sie hatten Begriffe für Korrekturbelege verwendet: nota di credito, nota de crédito, кредит-нота, 贷记单, クレジットノート, 크레딧 노트, क्रेडिट नोट, alacak dekontu, knjižno odobrenje.
- fr („autofacture“) und pl („Gutschrift (samofakturowanie)“) waren schon richtig.
- ru habe ich ebenfalls geändert. „кредит-нота (Gutschrift)“ unterschied sich vom Lieferantenbeleg „кредит-нота поставщика“ nur durch das Wort „поставщика“. Neu: „счёт, выставленный заказчиком (Gutschrift)“.
- `SubtypeCreditNoteIncoming` bleibt in allen Sprachen ein Korrekturbegriff. Geprüft und überall stimmig: avoir, nota di credito, nota de crédito, nota kredytowa, кредит-нота, 贷记单, クレジットノート, 크레딧 노트, क्रेडिट नोट, alacak dekontu, knjižno odobrenje. Dazu kommt jetzt überall „(Rechnungskorrektur)“.

### Zahlungsübersicht (`PaymentsMatched`, `PaymentsUnpaid`, `PaymentsUnmatched`, `PaymentsPaidBy`)
- Bisher zählte der Code Verknüpfungen (`Links.Count`) und Belegegruppen (`Unpaid.Count`), der Text sprach aber von „transactions“.
- **Code** (`ViewModels/PaymentsViewModel.cs`): Gezählt werden jetzt in beiden Fällen **Belege**, und zwar die verschiedenen Beleg-IDs in den Verknüpfungen bzw. in den unbezahlten Gruppen.
- Damit passt die Zahl genau zu den Listen, die die Nutzerin oder der Nutzer sieht. Eine Sammelüberweisung bezahlt mehrere Belege, und eine Gruppe kann Kopien desselben Vorgangs enthalten.
- Die Zusammenfassung lautet jetzt: „4 documents matched to payments, 9 documents without a payment, 64 statement lines without a document (from 1 bank statement)“.
- **`PaymentsUnpaid` ist jetzt ein Plural-Text** (`PluralText` in Texts.cs, `P(...)` im ViewModel). Damit entfällt die nackte Zahl, die fünf Prüfberichte bemängelt hatten.
- `PaymentsUnmatched` (Überschrift): „Statement lines without a document“ / „Kontoauszugszeilen ohne Beleg“. Vorher stand dort „Transfers“, die Liste enthält aber alle Buchungen.
- `PaymentsPaidBy` (Spaltenüberschrift): „Payment on the bank statement“ / „Zahlung laut Kontoauszug“.

### `ExcludedNoPosition`
- en: „no EÜR line for this purpose: {0}“. de: „keine EÜR-Zeile für diesen Zweck: {0}“.
- Für Zwecke gibt es **keine** übersetzten Anzeigenamen.
- Neu ist `Display.Purpose(key)` in Services/Display.cs. Es zeigt den internen Schlüssel mit Leerzeichen statt Unterstrichen („performance fee“), und `Reasons.Exclusion` verwendet es.
- In allen Sprachen steht jetzt „Zeile/Position der EÜR für diesen Zweck: {0}“.

### `ReasonUncertain`
- Code: Der Rückfallzweig von `low_margin:<arg>` gibt jetzt `Display.Field(arg)` aus. Das ist der übersetzte Feldname, oder der Schlüssel mit Leerzeichen, falls es keinen gibt.
- Heute erzeugt der Klassifikator nur `class`, `subtype` und `purpose`, die eigene Texte haben. Der Zweig ist also eine Absicherung.
- en: „Uncertain: {0}“, zh: „不确定：{0}“. Alle anderen Sprachen hatten die Form „Label: {0}“ schon.

### Mapping und Zuordnung
- de verwendete für beides „Zuordnung“. Das Steuer-Mapping heißt jetzt **„Steuerschema“** (`DraftMapping`, `DraftNoMapping`, `WarningMappingUnreviewed`). Die Zahlungszuordnung bleibt „Zuordnung“.
- tr hatte „Eşleme“ (Mapping) und „Eşleşme/eşleştirme“ (Match), praktisch dasselbe Wort. Neu: **„(Vergi) atama tablosu“**.
- Geprüft und schon getrennt: fr correspondance/rapprochement, it mappatura/abbinamento, es asignación/asociación, pl mapowanie/dopasowanie, ru схема соответствия/сопоставление, zh 映射/匹配, ja マッピング/照合, ko 매핑/대조, hi मैपिंग/मिलान, hbs mapiranje/uparivanje.

### Weitere Quellprobleme, die mehrere Prüfer genannt haben
- **`Imported`** (fr, it, es, hi): en „Added: {0}, already in the archive: {1}, failed: {2}.“, de „Hinzugefügt: {0}, …“. fr und hi habe ich angepasst, it, es, pl, ru und hbs hatten die Form schon.
- **`DraftCountsReviewed/Unreviewed`** (fr, it, es, pl): en „{0}, left out: {1} (…)“, de „{0}, nicht enthalten: {1} (…)“. Angepasst in fr und hi.
- **`ReasonNotApplicableFound`** (it, es, pl): en „{0}: found although no value is expected“. de „{0}: gefunden, obwohl kein Wert erwartet wird“; das alte „keiner“ passte nicht zu neutralen Feldnamen.
- **`DraftDatedBy*`** (fr, it, es, ru): fr, it und ru hatten es schon korrigiert, es habe ich angepasst („{0}; con las fechas de los pagos encontrados.“ / „{0}; con la fecha del comprobante.“). Die englische Quelle bleibt.

### Gefundener Fehler im Mechanismus (Russisch, Polnisch)
- Beim Screenshot-Test fiel auf: **Alle Plural-Texte auf Russisch und Polnisch erschienen auf Englisch** („16 documents“, „1 line item“).
- Ursache: `UiLanguage.ReadPlural` verlangte eine Form `other`. ru und pl haben aber nur `one`/`few`/`many`, deshalb fiel der ganze Text auf Englisch zurück.
- Behoben in `Localization/UiLanguage.cs`: Fehlt `other`, dient `many` als Rückfall.
- Neuer Test in `LocalizationTests.Plural_rules_pick_the_forms_of_each_language`: Russische Formen für 1, 3 und 16, und kein Plural-Text einer Sprache darf die englische Rückfallinstanz sein.
- Die russischen Screenshots zeigen jetzt richtig „16 документов“, „9 документов без платежа“, „64 строки выписки …“.

### Deutsche Begriffe in Klammern (Zusatzanforderung)
- In allen 12 nicht-deutschen Dateien (en eingeschlossen) steht der deutsche Begriff einmal pro Text in Klammern, in einheitlicher Schreibweise. zh und ja verwenden Vollbreitenklammern（…）. Wo der Begriff schon vorkam, gibt es keine doppelte Klammer.
- Betroffene Schlüssel (Liste auch im Glossar):

| Schlüssel | Klammer |
|---|---|
| FieldIssuerVatId / FieldIssuerTaxNumber / FieldVatTotal / FieldPaymentReference | USt-IdNr. / Steuernummer / USt / Verwendungszweck |
| ClassInvoice / ClassReceipt / ClassBankStatement / ClassRoyaltyStatement / ClassAdministrative | Rechnung / Quittung / Kontoauszug / Tantiemenabrechnung / Behördenschreiben |
| SubtypeInvoiceIncoming / SubtypeInvoiceOutgoing | Eingangsrechnung / Ausgangsrechnung |
| SubtypeCreditNote / SubtypeCreditNoteIncoming / SubtypeCancellation | Gutschrift / Rechnungskorrektur / Stornorechnung |
| SubtypeTillReceipt / SubtypeAccountStatement | Kassenbon / Kontoauszug |
| SubtypeContributionNotice / SubtypePremiumNotice / SubtypeDistributionStatement / SubtypePolicySchedule | Beitragsbescheid / Beitragsrechnung / Ausschüttungsabrechnung / Versicherungsschein |
| DirectionIncome / DirectionExpense | Einnahme / Ausgabe |
| VatSmallBusinessNoVat | (Kleinunternehmer, § 19 UStG), mit der vorhandenen Paragraphenklammer zusammengeführt; pl hatte „Kleinunternehmer“ schon |
| VatReverseCharge | § 13b UStG, in eine vorhandene Klammer eingefügt, z. B. „(reverse charge, § 13b UStG)“ |
| VatInsuranceTax | Versicherungsteuer |
| DraftNotForFiling | Finanzamt (fehlte nur in en) |
| DraftMapping | Steuerberater/in |

- Bewusst **ohne** Klammern: Knöpfe, Tabs, Werkzeugleiste, die Spaltenüberschrift `PaymentsPaidBy`, Statusmeldungen und Prüfregeln.
- Bei der Steuerschuldnerschaft habe ich „§ 13b UStG“ gewählt statt des langen „Steuerschuldnerschaft des Leistungsempfängers“, weil der lange Begriff die Auswahlliste sprengt.
- Layout geprüft mit Screenshots (review, payments, tax-draft) für fr, ru, hi und ja, die Bilder lagen in temporären Ordnern (shots-<code>/) und sind nicht aufbewahrt.
  - Die Feldbeschriftungen (150 px) brechen auf zwei bis drei Zeilen um, z. B. „N° de TVA de l'émetteur (USt-IdNr.)“, „Номер НДС отправителя (USt-IdNr.)“. Das bleibt lesbar.
  - Die Klassenauswahl, die Prüfliste und der Kopf des Steuerentwurfs passen.
  - Lange Zeilen in der Zahlungsliste werden wie bisher mit „…“ abgeschnitten, etwa „Официальное письмо (Behördenschreiben) · Künstler-Sozialversich…“.

### CONTRIBUTING.md (Übersetzerleitfaden und Glossar)
- Neue Leitfadenpunkte:
  - Zahlen ohne Plural-Objekt werden als „Label: {0}“ geschrieben.
  - `{0}` in `Reason…`-Texten ist ein Feldname mit unbekanntem Genus, deshalb gilt auch dort die Form „Label: {0}“. `ExcludedNoPosition` bekommt einen unübersetzten Zweckschlüssel.
- Neue Glossarzeilen:
  - Gutschrift (Self-Billing, nie ein Korrekturbegriff)
  - Lieferanten-Gutschrift (Korrekturbegriff)
  - tax mapping ≠ match, mit Beispielen
  - EÜR-Zeile ≠ Rechnungsposition
  - KI/AI: Das Original darf bleiben, oder die landesübliche Abkürzung (KI, IA, ИИ …), je Datei einheitlich. Jede Datei verwendet die Abkürzung nur einmal, deshalb gibt es keine Uneinheitlichkeit und keine Änderung.
- Neu ist außerdem der Abschnitt „German terms in brackets“ mit der Schlüsseltabelle.

### Geänderte Dateien
- `src/MusicianTax.Desktop/Localization/Languages/*.json` (alle 13)
- `src/MusicianTax.Desktop/Localization/Texts.cs` (Summaries, `PaymentsUnpaid` → `PluralText`, Remarks)
- `src/MusicianTax.Desktop/Localization/UiLanguage.cs` (Plural-Rückfall `many`)
- `src/MusicianTax.Desktop/Services/Display.cs` (`Display.Purpose`, `ReasonUncertain` mit `Display.Field`)
- `src/MusicianTax.Desktop/ViewModels/PaymentsViewModel.cs` (Belege zählen)
- `tests/MusicianTax.Desktop.Tests/LocalizationTests.cs`
- `CONTRIBUTING.md`, `TODO.md` (nur der Block S19)

## 2. Neue Texte je Schlüssel

Die Tabellen geben den aktuellen Stand wieder, einschließlich der deutschen Klammern.

#### SubtypeCreditNote

| Sprache | Text |
|---|---|
| en | self-billing statement (Gutschrift) |
| de | Gutschrift (Abrechnung des Auftraggebers) |
| fr | autofacture (Gutschrift) |
| it | fattura emessa dal committente (Gutschrift) |
| es | autofactura (Gutschrift) |
| pl | Gutschrift (samofakturowanie) |
| ru | счёт, выставленный заказчиком (Gutschrift) |
| zh | 客户开具的结算单（Gutschrift） |
| ja | 発注者作成の精算書（Gutschrift） |
| ko | 발주자 발행 정산서 (Gutschrift) |
| hi | सेल्फ़-बिलिंग स्टेटमेंट (Gutschrift) |
| tr | alıcının düzenlediği fatura (Gutschrift) |
| hbs | račun koji izdaje naručitelj (Gutschrift) |

#### SubtypeCreditNoteIncoming

| Sprache | Text |
|---|---|
| en | supplier credit note (Rechnungskorrektur) |
| de | Gutschrift eines Lieferanten (Rechnungskorrektur) |
| fr | avoir d'un fournisseur (Rechnungskorrektur) |
| it | nota di credito del fornitore (Rechnungskorrektur) |
| es | nota de crédito de proveedor (Rechnungskorrektur) |
| pl | nota kredytowa dostawcy (Rechnungskorrektur) |
| ru | кредит-нота поставщика (Rechnungskorrektur) |
| zh | 供应商贷记单（Rechnungskorrektur） |
| ja | 仕入先からのクレジットノート（Rechnungskorrektur） |
| ko | 공급업체 크레딧 노트 (Rechnungskorrektur) |
| hi | सप्लायर का क्रेडिट नोट (Rechnungskorrektur) |
| tr | tedarikçi alacak dekontu (Rechnungskorrektur) |
| hbs | knjižno odobrenje dobavljača (Rechnungskorrektur) |

#### PaymentsMatched

| Sprache | Text |
|---|---|
| en | one: {0} document matched to a payment / other: {0} documents matched to payments |
| de | one: {0} Beleg einer Zahlung zugeordnet / other: {0} Belege Zahlungen zugeordnet |
| fr | one: {0} justificatif rapproché d'un paiement / other: {0} justificatifs rapprochés de paiements |
| it | one: {0} documento abbinato a un pagamento / other: {0} documenti abbinati a pagamenti |
| es | one: {0} comprobante asociado a un pago / other: {0} comprobantes asociados a pagos |
| pl | one: {0} dokument dopasowany do płatności / few: {0} dokumenty dopasowane do płatności / many: {0} dokumentów dopasowanych do płatności |
| ru | one: {0} документ сопоставлен с платежом / few: {0} документа сопоставлены с платежами / many: {0} документов сопоставлено с платежами |
| zh | other: {0} 份单据已匹配到付款 |
| ja | other: 支払いと照合した書類 {0}件 |
| ko | other: 결제와 대조된 서류 {0}건 |
| hi | one: {0} दस्तावेज़ का भुगतान से मिलान हुआ / other: {0} दस्तावेज़ों का भुगतानों से मिलान हुआ |
| tr | one: {0} belge bir ödemeyle eşleştirildi / other: {0} belge ödemelerle eşleştirildi |
| hbs | one: {0} dokument uparen s plaćanjem / few: {0} dokumenta uparena s plaćanjima / other: {0} dokumenata upareno s plaćanjima |

#### PaymentsUnpaid

| Sprache | Text |
|---|---|
| en | one: {0} document without a payment / other: {0} documents without a payment |
| de | one: {0} Beleg ohne Zahlung / other: {0} Belege ohne Zahlung |
| fr | one: {0} justificatif sans paiement / other: {0} justificatifs sans paiement |
| it | one: {0} documento senza pagamento / other: {0} documenti senza pagamento |
| es | one: {0} comprobante sin pago / other: {0} comprobantes sin pago |
| pl | one: {0} dokument bez płatności / few: {0} dokumenty bez płatności / many: {0} dokumentów bez płatności |
| ru | one: {0} документ без платежа / few: {0} документа без платежа / many: {0} документов без платежа |
| zh | other: {0} 份单据无付款 |
| ja | other: 支払いのない書類 {0}件 |
| ko | other: 결제 없는 서류 {0}건 |
| hi | one: {0} दस्तावेज़ बिना भुगतान के / other: {0} दस्तावेज़ बिना भुगतान के |
| tr | one: {0} belge ödemesiz / other: {0} belge ödemesiz |
| hbs | one: {0} dokument bez plaćanja / few: {0} dokumenta bez plaćanja / other: {0} dokumenata bez plaćanja |

#### PaymentsUnmatched

| Sprache | Text |
|---|---|
| en | Statement lines without a document |
| de | Kontoauszugszeilen ohne Beleg |
| fr | Lignes de relevé sans justificatif |
| it | Righe dell'estratto conto senza documento |
| es | Líneas del extracto sin comprobante |
| pl | Pozycje wyciągu bez dokumentu |
| ru | Строки выписки без документа |
| zh | 无对应单据的流水 |
| ja | 書類のない取引明細 |
| ko | 서류 없는 거래 항목 |
| hi | बिना दस्तावेज़ के स्टेटमेंट पंक्तियाँ |
| tr | Belgesiz hesap özeti satırları |
| hbs | Stavke izvoda bez dokumenta |

#### PaymentsPaidBy

| Sprache | Text |
|---|---|
| en | Payment on the bank statement |
| de | Zahlung laut Kontoauszug |
| fr | Paiement sur le relevé bancaire |
| it | Pagamento nell'estratto conto |
| es | Pago en el extracto bancario |
| pl | Płatność na wyciągu bankowym |
| ru | Платёж по банковской выписке |
| zh | 银行对账单中的付款 |
| ja | 銀行取引明細書上の支払い |
| ko | 은행 거래내역서의 결제 |
| hi | बैंक स्टेटमेंट में भुगतान |
| tr | Hesap özetindeki ödeme |
| hbs | Plaćanje na bankovnom izvodu |

#### ExcludedNoPosition

| Sprache | Text |
|---|---|
| en | no EÜR line for this purpose: {0} |
| de | keine EÜR-Zeile für diesen Zweck: {0} |
| fr | aucune ligne de l'EÜR pour cet objet : {0} |
| it | nessuna riga dell'EÜR per questa finalità: {0} |
| es | ninguna línea de la EÜR para esta finalidad: {0} |
| pl | brak wiersza EÜR dla tego celu: {0} |
| ru | нет строки EÜR для этого назначения: {0} |
| zh | 此用途没有对应的 EÜR 栏目：{0} |
| ja | この用途に対応するEÜRの項目なし: {0} |
| ko | 이 용도에 해당하는 EÜR 항목 없음: {0} |
| hi | इस उद्देश्य के लिए कोई EÜR पंक्ति नहीं: {0} |
| tr | bu amaç için EÜR satırı yok: {0} |
| hbs | nema pozicije EÜR-a za ovu svrhu: {0} |

#### ReasonUncertain

| Sprache | Text |
|---|---|
| en | Uncertain: {0} |
| de | Unsicher: {0} |
| fr | Incertain : {0} |
| it | Incerto: {0} |
| es | Dudoso: {0} |
| pl | Niepewne: {0} |
| ru | Неуверенно: {0} |
| zh | 不确定：{0} |
| ja | 不確か: {0} |
| ko | 불확실: {0} |
| hi | अनिश्चित: {0} |
| tr | Belirsiz: {0} |
| hbs | Nesigurno: {0} |

#### DraftMapping

| Sprache | Text |
|---|---|
| en | Mapping {0} version {1}, status {2}. Amounts in EUR, from models trained on synthetic data; a tax adviser (Steuerberater/in) must check every figure. |
| de | Steuerschema {0} Version {1}, Status {2}. Beträge in EUR, von Modellen, die mit synthetischen Daten trainiert wurden; eine Steuerberaterin oder ein Steuerberater muss jede Zahl prüfen. |
| fr | Correspondance {0} version {1}, statut {2}. Montants en EUR, issus de modèles entraînés sur des données synthétiques ; un conseiller fiscal (Steuerberater/in) doit vérifier chaque chiffre. |
| it | Mappatura {0} versione {1}, stato {2}. Importi in EUR, da modelli addestrati su dati sintetici; un consulente fiscale (Steuerberater/in) deve verificare ogni cifra. |
| es | Asignación {0}, versión {1}, estado {2}. Importes en EUR, de modelos entrenados con datos sintéticos; un asesor fiscal (Steuerberater/in) debe comprobar cada cifra. |
| pl | Mapowanie {0}, wersja {1}, status {2}. Kwoty w EUR, z modeli trenowanych na danych syntetycznych; doradca podatkowy (Steuerberater/in) musi sprawdzić każdą liczbę. |
| ru | Схема соответствия {0}, версия {1}, статус {2}. Суммы в EUR, получены моделями, обученными на синтетических данных; налоговый консультант (Steuerberater/in) должен проверить каждую цифру. |
| zh | 映射 {0}，版本 {1}，状态 {2}。金额单位为欧元，由基于合成数据训练的模型得出；每个数字都须由税务顾问（Steuerberater/in）核对。 |
| ja | マッピング {0} バージョン {1}、ステータス {2}。金額はEUR建てで、合成データで学習したモデルによるものです。すべての数値を税理士（Steuerberater/in）が確認する必要があります。 |
| ko | 매핑 {0} 버전 {1}, 상태 {2}. 금액 단위는 EUR이며 합성 데이터로 학습된 모델에서 산출되었습니다. 모든 수치는 세무사(Steuerberater/in)가 확인해야 합니다. |
| hi | मैपिंग {0} संस्करण {1}, स्थिति {2}। राशियाँ EUR में, सिंथेटिक डेटा पर प्रशिक्षित मॉडलों से; हर आँकड़े की जाँच किसी कर सलाहकार (Steuerberater/in) को करनी होगी। |
| tr | Atama tablosu {0}, sürüm {1}, durum {2}. Tutarlar EUR cinsinden ve sentetik verilerle eğitilmiş modellerden; her rakamı bir vergi danışmanı (Steuerberater/in) kontrol etmelidir. |
| hbs | Mapiranje {0}, verzija {1}, status {2}. Iznosi u EUR, iz modela obučenih na sintetičkim podacima; porezni savjetnik (Steuerberater/in) mora provjeriti svaki broj. |

#### DraftNoMapping

| Sprache | Text |
|---|---|
| en | No tax mapping found (mappings/de/euer-2026.json). |
| de | Kein Steuerschema gefunden (mappings/de/euer-2026.json). |
| fr | Aucune correspondance fiscale trouvée (mappings/de/euer-2026.json). |
| it | Nessuna mappatura fiscale trovata (mappings/de/euer-2026.json). |
| es | No se encontró ninguna asignación fiscal (mappings/de/euer-2026.json). |
| pl | Nie znaleziono mapowania podatkowego (mappings/de/euer-2026.json). |
| ru | Налоговая схема соответствия не найдена (mappings/de/euer-2026.json). |
| zh | 未找到税务映射（mappings/de/euer-2026.json）。 |
| ja | 税務マッピングが見つかりません（mappings/de/euer-2026.json）。 |
| ko | 세금 매핑을 찾을 수 없습니다 (mappings/de/euer-2026.json). |
| hi | कोई टैक्स मैपिंग नहीं मिली (mappings/de/euer-2026.json)। |
| tr | Vergi atama tablosu bulunamadı (mappings/de/euer-2026.json). |
| hbs | Porezno mapiranje nije pronađeno (mappings/de/euer-2026.json). |

#### WarningMappingUnreviewed

| Sprache | Text |
|---|---|
| en | The tax mapping is unreviewed: the totals must not be used until a qualified person has reviewed it. |
| de | Das Steuerschema ist ungeprüft: Die Summen dürfen erst verwendet werden, wenn eine fachkundige Person es geprüft hat. |
| fr | La correspondance fiscale n'est pas vérifiée : les totaux ne doivent pas être utilisés avant qu'une personne qualifiée l'ait vérifiée. |
| it | La mappatura fiscale non è verificata: i totali non vanno usati finché una persona qualificata non l'avrà verificata. |
| es | La asignación fiscal no está revisada: los totales no deben usarse hasta que una persona cualificada la haya revisado. |
| pl | Mapowanie podatkowe nie zostało sprawdzone: sum nie wolno używać, dopóki nie sprawdzi go osoba wykwalifikowana. |
| ru | Налоговая схема соответствия не проверена: суммы нельзя использовать, пока её не проверит квалифицированный специалист. |
| zh | 税务映射尚未经过审核：在合格人员审核之前，不得使用这些合计数。 |
| ja | 税務マッピングは未確認です。有資格者が確認するまで、合計を使用しないでください。 |
| ko | 세금 매핑이 검토되지 않았습니다. 자격을 갖춘 전문가가 검토하기 전에는 합계를 사용해서는 안 됩니다. |
| hi | टैक्स मैपिंग की जाँच नहीं हुई है: जब तक कोई योग्य व्यक्ति इसकी जाँच न कर ले, तब तक कुल योग का उपयोग न करें। |
| tr | Vergi atama tablosu kontrol edilmedi: yetkin bir kişi kontrol edene kadar toplamlar kullanılmamalıdır. |
| hbs | Porezno mapiranje nije provjereno: ukupni iznosi ne smiju se koristiti dok ga ne provjeri stručna osoba. |

#### Imported

| Sprache | Text |
|---|---|
| en | Added: {0}, already in the archive: {1}, failed: {2}. |
| de | Hinzugefügt: {0}, schon im Archiv: {1}, fehlgeschlagen: {2}. |
| fr | Ajoutés : {0}, déjà dans l'archive : {1}, en échec : {2}. |
| it | Aggiunti: {0}, già nell'archivio: {1}, non riusciti: {2}. |
| es | Añadidos: {0}; ya en el archivo: {1}; con error: {2}. |
| pl | Dodane: {0}, już w archiwum: {1}, nieudane: {2}. |
| ru | Добавлено: {0}, уже в архиве: {1}, с ошибкой: {2}. |
| zh | 新增 {0} 个，已在档案库中 {1} 个，失败 {2} 个。 |
| ja | 追加 {0}件、アーカイブに登録済み {1}件、失敗 {2}件。 |
| ko | 추가됨 {0}, 이미 보관함에 있음 {1}, 실패 {2}. |
| hi | जोड़े गए: {0}, पहले से आर्काइव में: {1}, विफल: {2}। |
| tr | {0} eklendi, {1} zaten arşivde, {2} başarısız. |
| hbs | Uvezeno: {0}, već u arhivi: {1}, neuspješno: {2}. |

#### DraftCountsReviewed

| Sprache | Text |
|---|---|
| en | {0}, left out: {1} (reviewed documents only) |
| de | {0}, nicht enthalten: {1} (nur geprüfte Belege) |
| fr | {0}, écartés : {1} (justificatifs vérifiés uniquement) |
| it | {0}, esclusi: {1} (solo documenti verificati) |
| es | {0}, excluidos: {1} (solo comprobantes revisados) |
| pl | {0}, pominięto: {1} (tylko sprawdzone dokumenty) |
| ru | {0}, не учтено: {1} (только проверенные документы) |
| zh | {0}，未计入 {1} 份（仅含已核对单据） |
| ja | {0}、除外 {1}件（確認済みの書類のみ） |
| ko | {0}, 제외 {1}건 (검토 완료된 서류만) |
| hi | {0}, शामिल नहीं: {1} (केवल जाँचे गए दस्तावेज़) |
| tr | {0}, dahil edilmeyen: {1} (yalnızca kontrol edilmiş belgeler) |
| hbs | {0}, izostavljeno: {1} (samo provjereni dokumenti) |

#### ReasonNotApplicableFound

| Sprache | Text |
|---|---|
| en | {0}: found although no value is expected |
| de | {0}: gefunden, obwohl kein Wert erwartet wird |
| fr | {0} : valeur trouvée alors qu'aucune n'est attendue |
| it | {0}: valore trovato dove non è previsto |
| es | {0}: encontrado aunque no se espera |
| pl | {0}: znaleziono, choć nie oczekiwano |
| ru | {0}: найдено, хотя не ожидается |
| zh | 发现了本不应出现的{0} |
| ja | {0}: 本来ないはずの値が見つかりました |
| ko | {0}: 있어서는 안 되는 값이 발견됨 |
| hi | {0}: मौजूद है, जबकि अपेक्षित नहीं |
| tr | {0} bulundu, oysa beklenmiyordu |
| hbs | {0}: pronađeno, iako se ne očekuje |

## 3. Tests

- `check_lang.py <code>` → **OK** für alle zwölf Sprachen (de fr it es pl ru zh ja ko hi tr hbs). Das Skript habe ich nicht geändert, weil es Plural-Texte allgemein prüft.
- `dotnet build src/MusicianTax.Desktop -warnaserror` → 0 Warnungen, 0 Fehler.
- `dotnet test tests/MusicianTax.Desktop.Tests` → **18/18 bestanden**. Dazu gehören der Vollständigkeitstest des Katalogs und die neuen Prüfungen für ReasonUncertain, ExcludedNoPosition und die russischen Plurale.
- Ein Zwischenlauf schlug mit „No precompiled XAML found“ fehl. Das lag daran, dass mein eigener Screenshot-Lauf gleichzeitig dasselbe Projekt baute. Der saubere Lauf danach war grün.
- Kerncode (Tax, Archive usw.) habe ich nicht angefasst, deshalb liefen keine Unit-Tests. Einen Build der ganzen Solution habe ich nicht gemacht.
- Mit C# habe ich `dotnet csharpier format` formatiert.

## 4. Offene Punkte

1. **Anzeigenamen für Zwecke** (`performance_fee`, `rehearsal_rental` …, 16 im Mapping) fehlen. `ExcludedNoPosition` zeigt den internen englischen Schlüssel („performance fee“). Eine Übersetzung bräuchte 16 neue Schlüssel in 13 Sprachen.
2. **`DraftDatedBy*`**: Die englische Quelle („dated by …“) ist unverändert. Die Sprachen haben jeweils eine kongruenzfreie Lösung.
3. **Einzelne Klammern sind lang.** Beispiele: „小规模经营者，不收增值税（Kleinunternehmer, § 19 UStG）“, it „fattura emessa dal committente (Gutschrift)“, de „Gutschrift eines Lieferanten (Rechnungskorrektur)“. In der Auswahlliste der Belegart (nicht im Screenshot) kann das abgeschnitten werden. Das sollte sich eine Muttersprachlerin oder ein Muttersprachler im echten Fenster ansehen.
4. **Neue Übersetzungen ohne zweite Prüfung.** Die Begriffe für die Gutschrift in it, es, ru, zh, ja, ko, hi, tr und hbs sowie das deutsche „Steuerschema“ und das türkische „atama tablosu“ stammen von mir und wurden nicht noch einmal unabhängig geprüft.
5. **Einzelmeinungen aus den Prüfberichten, nicht umgesetzt:** CheckVatStatement im Englischen holprig (hi), Beitragsbescheid und Beitragsrechnung im Türkischen (tr), „Paid by“ als Überschrift (ru; jetzt ohnehin neu formuliert).
6. **Screenshots in `docs/images`** habe ich nicht neu erzeugt.
