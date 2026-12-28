# Review der russischen Übersetzung (ru)

Geprüfte Datei: `src/MusicianTax.Desktop/Localization/Languages/ru.json`, verglichen mit `en.json` und `de.json`. Den Kontext der Schlüssel habe ich im Code nachgesehen (`Services/Display.cs`, `ViewModels/*`, `Views/PaymentsView.axaml`).

## Gesamturteil: **mit Korrekturen veröffentlichungsreif**

Die Übersetzung ist insgesamt gut. Die Bedeutung stimmt, der Stil passt zu russischer Software (durchgehend „вы“, Kleinschreibung, Substantivformen in Statusmeldungen), und ё wird einheitlich gesetzt (всё, счёт, отчёт, платёж, учтён, её …).

**Pluralformen**: Ich habe alle mit 1, 2, 5, 11, 21, 22 und 25 durchgespielt. Sie sind korrekt, auch die Kongruenz von Verb bzw. Partizip („21 операция сопоставлена“, „22 операции сопоставлены“, „25 операций сопоставлено“; „из 21 банковской выписки“, „из 22 банковских выписок“; „учтён 21 документ“).

**Platzhalter**: Die Sätze darum herum passen zu dem, was der Code einsetzt:
- `PaymentsUnpaid` und `DraftCounts*` {1} bekommen eine bloße Zahl, deshalb die Form „без платежа: 3“.
- `ExcludedOtherYear` bekommt eine Jahreszahl („в 2025 году“).
- `ExcludedNoRate` bekommt einen Währungscode.

**`language`-Block**: korrekt.
- Datum `dd.MM.yyyy`.
- Monatsabkürzungen nach CLDR-Standalone-Form.
- Tausendertrennzeichen ist ein geschütztes Leerzeichen (U+00A0).
- `{0} €` und `{0} %` mit Leerzeichen, wie im Russischen üblich.

**Glossar**: wird eingehalten.
- EÜR bleibt deutsch und wird einmal erklärt.
- § 19 UStG und § 4 Nr. … UStG bleiben stehen.
- IBAN, OCR, PDF, XML, AI bleiben stehen.
- Finanzamt mit Klammerzusatz.
- Steuernummer → „налоговый номер“ (bewusst nicht ИНН).

Ich habe 11 Einträge korrigiert. Es ging um eine falsche Kollokation, einen unklaren Begriff für die Steuerzuordnung, eine Tautologie und kleinere Unstimmigkeiten. Keiner der Fehler war sinnentstellend.

## Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| FieldPrintedVatTreatment | Указание об НДС | Отметка об НДС | „указание об …“ ist eine falsche Kollokation und klingt nach „Anweisung“. Gemeint ist der aufgedruckte Vermerk zur USt; dafür ist „отметка об НДС“ der übliche Ausdruck. |
| ReasonVatStatement | Указание об НДС: {0} | Отметка об НДС: {0} | Einheitlich mit dem Feldnamen. |
| FieldIssuerVatId | НДС-номер отправителя | Номер НДС отправителя | „НДС-номер“ ist eine nicht normgerechte Bindestrich-Bildung. „номер НДС“ ist die übliche Wiedergabe von „VAT number/USt-IdNr.“ und nicht länger. |
| QueueHint | … непройденные проверки и неуверенные классы. | … непройденные проверки и неуверенно определённые классы. | „неуверенные классы“ ist ein Kalk: Nicht die Klassen sind unsicher, sondern ihre Bestimmung. So ist es auch einheitlich mit „Класс не определён уверенно“. |
| CheckVatGroupsSum | строки НДС не дают итоговых сумм | строки НДС не складываются в итоговые суммы | „не дают итоговых сумм“ ist unidiomatisch und unklar. „складываться в“ ist der passende Ausdruck für „add up to“. |
| DraftMapping | Сопоставление {0}, версия {1}, статус {2}. … | Схема соответствия {0}, версия {1}, статус {2}. … | „Сопоставление“ steht in der App schon für den Abgleich von Belegen mit Zahlungen (Match). Für die Steuerzuordnung (Kategorie → Zeile der EÜR) war es mehrdeutig und unverständlich. „Схема соответствия“ trennt die beiden Begriffe. |
| DraftNoMapping | Налоговое сопоставление не найдено (…) | Налоговая схема соответствия не найдена (…) | Wie oben, mit Anpassung von Genus und Kongruenz. |
| WarningMappingUnreviewed | Налоговое сопоставление не проверено: … пока его не проверит … | Налоговая схема соответствия не проверена: … пока её не проверит … | Wie oben; das Pronomen ist an das Femininum angepasst. |
| DraftDatedByPayments | {0}; даты по найденным платежам. | {0}; датировка по найденным платежам. | Gleiche Struktur wie im Nachbarschlüssel. „даты по …“ ist elliptisch und holprig. |
| DraftDatedByDocument | {0}; даты по дате документа. | {0}; датировка по дате документа. | Behebt die Tautologie „даты по дате“. |
| ActionBackup | резервная копия | резервная копия создана | Die anderen Protokollaktionen sind Vorgänge mit Partizip („дубликат пропущен“, „класс изменён“, „добавлено“). Das bloße Substantiv fiel aus der Reihe. |

## Einschätzung der Begriffswahl des Übersetzers

- **„Черновик EÜR“ für „Tax draft“**: Dem stimme ich zu. Es ist kürzer und genauer als „налоговый черновик“, und der Entwurf ist tatsächlich ein EÜR-Entwurf. Als Tab-Beschriftung passt es. Im Dialog „Сохранить черновик EÜR“ und im Busy-Text ist es einheitlich.
- **НДС für USt/VAT**: Das ist korrekt und unvermeidlich. Russischsprachige verstehen НДС als Oberbegriff für die Mehrwertsteuer. Weil überall die deutschen Paragraphen (UStG) dabeistehen, wird es nicht mit dem russischen Steuerrecht verwechselt. Die Steuerentwurfstabelle bleibt laut Glossar deutsch.
- **„налоговая инспекция (Finanzamt)“**: Vertretbar. „Налоговая инспекция“ klingt nach ИФНС, aber der Klammerzusatz stellt klar, was gemeint ist. Neutraler wäre „налоговое ведомство (Finanzamt)“; das ist Geschmackssache, deshalb habe ich es nicht geändert.
- **„кредит-нота (Gutschrift)“**: Gut gelöst. Der Zusatz zeigt die deutsche Bedeutung, nämlich die Gutschrift im Sinne von § 14 Abs. 2 UStG, die oft der Leistungsempfänger ausstellt.
- **„Отправитель / Получатель“ für Issuer/Recipient**: Vertretbar und neutral für alle Belegarten. „Выставитель“ wäre bei Rechnungen genauer, passt aber nicht zu Briefen und Bescheiden. Unverändert gelassen.
- **Kyrillische Dateinamen „документы.xlsx“ und „архив-копия.zip“**: Technisch unproblematisch. Es sind nur Vorschläge im Speicherdialog, und der Nutzer kann sie ändern. Das Deutsche übersetzt die Namen ebenfalls. „архив-копия“ klingt etwas ungewöhnlich; „резервная-копия-архива.zip“ wäre idiomatischer, aber lang. Unverändert gelassen.
- **„AI-сервисы“**: Das Glossar verlangt, dass „AI“ stehen bleibt. Natürlicher wäre im Russischen „ИИ“. Das Glossar hat Vorrang, deshalb unverändert.
- **„налоговый номер“ statt ИНН**: Richtig. ИНН wäre ein russisches Konzept.
- **„Не налоговый документ“** (getrennt geschrieben): Korrekt, weil es eine Verneinung ist und kein Fachadjektiv „неналоговый“.

## Offene Fragen und Auffälligkeiten in der Quelle bzw. im Code

1. **ReasonUncertain „Uncertain {0}“**: Laut `Display.cs:262` ist {0} der rohe interne Schlüssel aus `low_margin:<arg>` (alles außer class/subtype/purpose). Er wird nicht übersetzt, also erscheint in jeder Sprache ein englischer Bezeichner („Неуверенно: direction“). Das ist ein Problem im Code, nicht in der Übersetzung.
2. **ExcludedNoPosition „no position for {0}“**: {0} ist ebenfalls ein roher Schlüssel aus `TaxDraftBuilder` (Kategorie oder Zweck), der nicht übersetzt wird. Die Lesart „строка EÜR“ für „position“ ist plausibel, sollte aber bestätigt werden.
3. **„Mapping“ und „Match“**: Im Englischen sind es zwei Begriffe, im Deutschen beide „Zuordnung“. Die russische Fassung trennt sie jetzt („схема соответствия“ bzw. „сопоставление“). Für andere Sprachen lohnt sich dieselbe Unterscheidung.
4. **PaymentsMatched „transaction(s) matched to payment(s)“**: Es ist nicht ganz klar, was gezählt wird (laut Code `result.Links.Count`, also Zuordnungen). „операция“ passt zum deutschen „Vorgang“.
5. **PaymentsPaidBy „Paid by (bank statement)“**: Das ist eine Spaltenüberschrift über den Kontoauszugszeilen. „Оплачено (банковская выписка)“ ist verständlich. Wäre die Überschrift im Englischen eindeutiger (etwa „Payment (statement line)“), ließe sie sich in allen Sprachen leichter übersetzen.

## Checker

`check_lang.py ru` gibt nach den Änderungen **OK** aus. Schlüssel, Reihenfolge und Platzhalter sind unverändert. Geändert wurde nur `ru.json`; es wurde nichts committet und kein dotnet ausgeführt.
