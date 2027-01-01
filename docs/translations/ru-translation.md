**Bericht: Russische Übersetzung (ru) ist fertig**

Datei: src/MusicianTax.Desktop/Localization/Languages/ru.json. Nur diese Datei wurde geändert, nichts committet, kein dotnet ausgeführt. Ich habe die Datei mit einem Skript erzeugt, damit das geschützte Leerzeichen sicher drin ist ((temporäre Datei, nicht aufbewahrt: ru/gen.py)).

**Checker:** `check_lang.py ru` gibt **OK** aus. Alle Schlüssel stehen in der Reihenfolge von en.json, alle Platzhalter sind da, und jeder Plural hat die Formen one/few/many.

**Was übersetzt wurde:** alle 230+ Texte und der `language`-Block:
- Name „Русский“, Dezimalzeichen „,“, Tausendertrennzeichen U+00A0, Datum `dd.MM.yyyy`
- Monate: янв., февр., март, апр., май, июнь, июль, авг., сент., окт., нояб., дек.
- Beträge `{0} €` und `{0} {1}`, Prozent `{0} %`
- Anrede durchgehend mit „вы“; das „…“ steht weiter auf allen Knöpfen, die einen Dialog öffnen.

**Pluralformen** (die Kasus-Kongruenz habe ich für jede Form geprüft):
- DocumentCount: документ / документа / документов
- Positionen: позиция / позиции / позиций
- строка / строки / строк НДС bzw. выписки
- PaymentsMatched: „операция сопоставлена“ / „операции сопоставлены“ / „операций сопоставлено“ (das Verb stimmt jeweils im Numerus überein)
- PaymentsFromStatements: „из {0} банковской выписки“ (Genitiv Singular, gilt auch für 21) / „…выписок“ (Genitiv Plural nach „из“, auch bei 2–4)
- DraftCounted: „учтён {0} документ“ / „учтено {0} документа“ / „учтено {0} документов“
- Zählungen ohne Pluralobjekt habe ich so formuliert, dass kein Plural nötig ist, zum Beispiel „к проверке: {1}“, „Добавлено: {0}, уже в архиве: {1}, с ошибкой: {2}“, „без платежа: {0}“ und „не учтено: {1}“.

**Schwierige Begriffe:**
- **USt / VAT → „НДС“**: Das ist der übliche russische Begriff für Mehrwert- bzw. Umsatzsteuer und so verstehen ihn Russischsprachige in Deutschland. Die Paragraphen bleiben stehen, z. B. „малый предприниматель, без НДС (§ 19 UStG)“ oder „преподавание без НДС (§ 4 Nr. 21 UStG)“.
- **EÜR** bleibt deutsch. Beim ersten Auftreten in WelcomeText steht die Erklärung „(расчёт прибыли по кассовому методу)“ dabei.
- **„Tax draft“ → „Черновик EÜR“**: Das ist kürzer und genauer als das holprige „налоговый черновик“. Es wird für den Tab, LanguageTip, ChooserText, den Speicherdialog und den Busy-Text benutzt.
- **Finanzamt** → „налоговая инспекция (Finanzamt)“ in DraftNotForFiling.
- **Steuernummer** → „налоговый номер“ (bewusst nicht ИНН, das ist ein russisches Konzept).
- **USt-IdNr. / VAT ID** → „НДС-номер“.
- **Gutschrift / credit note** → „кредит-нота (Gutschrift)“. Der deutsche Begriff steht dabei, weil eine Gutschrift im deutschen Sinn oft vom Leistungsempfänger ausgestellt wird. Das Gegenstück ist „кредит-нота поставщика“; Stornorechnung → „сторнирующий счёт“.
- **Reverse charge** → „обратное начисление НДС (reverse charge)“.
- **Issuer / Recipient** → „Отправитель / Получатель“. Das ist neutral für Eingangs- und Ausgangsrechnungen; „Продавец“ hätte nicht immer gepasst.
- **Opening/closing balance** → „Входящий / Исходящий остаток“, die übliche Bankterminologie.
- **Royalty statement** → „Отчёт о роялти“. Distribution statement (GEMA-Ausschüttung) → „отчёт о выплатах“. Contribution notice → „извещение о взносах“.
- **Out of scope** → „Не налоговый документ“, laut Glossar.
- **Audit log**: Tab „Журнал“, Titel „Журнал изменений“.
- **Review / reviewed** → „проверить / проверено“. Score → „оценка“, confidence → „уверенность“. Tax mapping → „налоговое сопоставление“.
- **E-Rechnung** → „электронный счёт“; XRechnung/ZUGFeRD kommen nicht vor.
- **Dateinamen** sind kyrillisch: „документы.xlsx“ und „архив-копия.zip“. Moderne Systeme kommen damit klar. Falls Transliteration gewünscht ist, wäre das z. B. „dokumenty.xlsx“.

**Mehrdeutige oder auffällige Quelltexte:**
- **ExcludedOtherYear**: {0} ist laut Code (Display.cs:310) das Jahr. Übersetzt als „оплачено или датировано в {0} году“. Das funktioniert nur, solange {0} wirklich eine Jahreszahl ist.
- **ExcludedNoPosition**: Es ist unklar, was {0} enthält (ein Kategorie- oder Kontenschlüssel?). „Position“ habe ich als Zeile der EÜR gedeutet: „нет строки EÜR для {0}“.
- **ReasonUncertain**: {0} ist hier ein roher interner Schlüssel (`arg` aus „low_margin:…“). Er wird nicht übersetzt, also erscheint in jeder Sprache ein englischer Bezeichner. Das ist ein möglicher Fehler im Code, nicht in der Übersetzung.
- **ReasonNotApplicableFound**: Im Englischen steht „{0} found where none is expected“. Das russische Partizip müsste sich nach dem Geschlecht des Feldnamens richten, deshalb habe ich es neutral gelöst: „{0}: найдено, хотя не ожидается“.
- **PaymentsMatched**: „transaction matched to a payment“ ist im Englischen etwas unklar (gezählt werden Zuordnungen). Ich bin dem deutschen „Vorgang“ gefolgt und habe „операция“ verwendet.
