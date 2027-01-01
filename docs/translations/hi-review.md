# Review der Hindi-Übersetzung (hi)

**Gesamturteil: mit Korrekturen veröffentlichungsreif.**

Ich habe alle 247 Texte und den `language`-Block mit en.json und de.json verglichen. Für unklare Schlüssel habe ich den Code angesehen (Display.cs, ReviewViewModel.cs, TaxDraftView.axaml, TaxDraftBuilder.cs). Danach habe ich den Bericht des Übersetzers gelesen. Die Übersetzung ist sorgfältig. Die Bedeutung stimmt durchweg, die Anrede ist durchgehend höflich (आप-Imperativ), Platzhalter und Pluralformen sind korrekt, und „।“, „…“, „–“, „·“, „≠“, „×“ stehen an der richtigen Stelle. Das Glossar ist eingehalten: EÜR mit Erklärung beim ersten Vorkommen, § 19 UStG und § 4 Nr. 12/20/21 UStG unverändert, IBAN bleibt, „कर कार्यालय (Finanzamt)“. Begriffe aus dem indischen Steuerrecht kommen nicht vor: kein GST, kein ITR-Vokabular. Ich habe nur wenige Stellen korrigiert: ein uneinheitliches Begriffspaar, eine Doppeldeutigkeit und drei holprige Formulierungen.

## Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| FieldNetTotal | कुल नेट राशि | कुल शुद्ध राशि | Das Paar netto/brutto mischte das englische Lehnwort „नेट“ mit dem Hindi-Wort „सकल“. In der Buchhaltung gehören शुद्ध und सकल zusammen. Außerdem kann „नेट“ als „Internet“ gelesen werden. |
| CheckNetVatGross | नेट + VAT ≠ सकल | शुद्ध + VAT ≠ सकल | wie oben, einheitlich |
| CheckLinesSum | मदों का योग कुल नेट राशि के बराबर नहीं | मदों का योग कुल शुद्ध राशि के बराबर नहीं | wie oben |
| CheckGroupRate | VAT पंक्ति: दर × नेट ≠ VAT | VAT पंक्ति: दर × शुद्ध ≠ VAT | wie oben |
| CheckGroupSum | VAT पंक्ति: नेट + VAT ≠ सकल | VAT पंक्ति: शुद्ध + VAT ≠ सकल | wie oben |
| SubtypeInvoiceIncoming | आने वाला इनवॉइस | प्राप्त इनवॉइस | „आने वाला“ heißt meist „kommend, bevorstehend“ („die nächste Rechnung“). Gemeint ist die erhaltene Rechnung (Eingangsrechnung). |
| SubtypeInvoiceOutgoing | जाने वाला इनवॉइस | जारी इनवॉइस | Das Gegenstück dazu: die ausgestellte Rechnung (Ausgangsrechnung). „जाने वाला“ klingt unidiomatisch. |
| EditHint | … दस्तावेज़ जाँचा गया चिह्नित होता है … | … दस्तावेज़ “जाँचा गया” के रूप में चिह्नित होता है … | Ohne „के रूप में“ und ohne Anführungszeichen war der Satz grammatisch unvollständig und schwer zu verstehen. |
| ClassChanged | दस्तावेज़ {0} अब है: {1}। | दस्तावेज़ {0} का वर्ग अब: {1}। | Das Verb „है“ vor dem Doppelpunkt ist im Hindi unnatürlich. Die neue Fassung sagt ausdrücklich, dass sich die Klasse geändert hat. |
| DraftDateByPayments | मिले भुगतानों के अनुसार तारीख दें | मिले भुगतानों के अनुसार दिनांकित करें | Das ist die Beschriftung einer Checkbox. „तारीख दें“ klang wie die Aufforderung, selbst ein Datum einzugeben. Die neue Fassung passt zu DraftDatedByPayments/DraftDatedByDocument („दिनांकित“). |

## Bewertung der Begriffswahl des Übersetzers

- **„VAT“ in lateinischer Schrift**: einverstanden. Das Wort ist eindeutig, steht im Einklang mit dem Glossar (VAT) und mit PDF/OCR/XML und weckt keine GST-Assoziation. Das grammatische Geschlecht (maskulin: „VAT लगाया गया“, „VAT दर्शाया गया“) ist überall einheitlich. „वैट“ wäre ebenso korrekt, aber eine Änderung bringt keinen Gewinn.
- **„टैक्स ड्राफ़्ट“**: einverstanden. „कर मसौदा“ wäre korrekt, wirkt in Software aber steif. Daneben stehen feste Hindi-Komposita wie करमुक्त, कर कार्यालय, कर सलाहकार und बीमा कर. Diese Mischung aus „टैक्स“ und „कर“ entspricht dem heutigen Sprachgebrauch und ist innerhalb jedes Begriffs einheitlich. Ich habe sie daher gelassen.
- **Lehnwörter** (इनवॉइस, स्टेटमेंट, आर्काइव, इम्पोर्ट/एक्सपोर्ट, बैकअप, ऑडिट लॉग): Das ist in indischer Software üblich und durchgehend gleich geschrieben. In Ordnung.
- **„रिवर्स चार्ज“**: vertretbar. Indische Nutzer kennen den Begriff aus dem GST, und das Prinzip ist dasselbe (§ 13b UStG). Die Bezeichnung selbst unterstellt kein GST.
- **„लघु व्यवसाय, VAT नहीं (§ 19 UStG)“**: entspricht dem Glossar. Die Erklärung „VAT नहीं“ ist hilfreich.
- **„टैक्स दस्तावेज़ नहीं“ für out of scope**: entspricht dem Glossar.
- **„कुल नेट राशि“ / „कुल सकल राशि“**: die Paarung war uneinheitlich, jetzt korrigiert zu शुद्ध/सकल (siehe Tabelle).
- **„विश्वसनीयता“ für confidence**: Das Wort heißt eher „Zuverlässigkeit“, die Bedeutung (wie sicher ein Wert ist) kommt aber an. Ich habe es gelassen. Eine Alternative wäre „विश्वास स्तर“.
- **„मद/मदें“** (TablesLineItems): Wörterbücher führen मद meist als maskulin (Plural dann „मद“). Die feminine Pluralform „मदें“ ist in Behörden- und Buchhaltungstexten aber weit verbreitet. Ich halte das für Geschmackssache und habe nichts geändert.
- **Nukta**: einheitlich bei फ़ und ज़ (फ़ाइल, ड्राफ़्ट, दस्तावेज़, ज़्यादा), nicht bei क़/ख़/ग़ (तारीख, गलत, बाकी). Das ist die übliche Praxis in Software (z. B. Google, Microsoft) und in sich konsistent. **Chandrabindu** wird durchgehend korrekt verwendet (जाँच, बनाएँ, पंक्तियाँ, आँकड़े, पहुँच).
- **Dateinamen** `documents.xlsx` und `archive-backup.zip` lateinisch zu lassen, halte ich für richtig.
- **`language`-Block**: „हिन्दी“, „.“ als Dezimal- und „,“ als Tausendertrennzeichen (ohne Lakh-Gruppierung, sinnvoll für Euro-Beträge in Deutschland), „dd/MM/yyyy“, Monatsnamen nach CLDR, „€{0}“, „{0}%“. Alles korrekt.

## Offene Fragen und Probleme im englischen Original

- **ExcludedNoPosition** („no position for {0}“): Nach TaxDraftBuilder.cs ist {0} der interne englische Zweck (`item.Purpose`) und wird unübersetzt eingesetzt. Dadurch erscheint mitten im Hindi-Text ein englischer Bezeichner. Das betrifft alle Sprachen. Die Lösung des Übersetzers, „EÜR पंक्ति“ (EÜR-Zeile) ausdrücklich zu nennen, ist inhaltlich richtig.
- **PaymentsMatched**: Im Englischen heißt es „transaction“, gezählt werden aber Zuordnungen. Das sollte im Original geklärt werden.
- **CheckVatStatement**: Das Englische ist holprig („although the document says none is“). Die Hindi-Fassung gibt den Sinn korrekt wieder.
- **Imported** („{0} added, …“): Die Zahlen stehen ohne Substantiv. Im Hindi steht „जोड़े गए“ deshalb im Plural, auch wenn es nur ein Beleg ist. Das ist verständlich, aber eine Formulierung wie „Hinzugefügt: {0}“ wäre in allen Sprachen sauberer.

## Prüfergebnis

`check_lang.py hi` → **OK**

Geändert habe ich nur `src/MusicianTax.Desktop/Localization/Languages/hi.json`. Ich habe nichts committet und kein dotnet ausgeführt.
