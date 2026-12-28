# Review der polnischen Übersetzung (pl)

## Gesamturteil: **mit Korrekturen veröffentlichungsreif**

Ich habe zuerst alle 241 Texte und den `language`-Block selbst geprüft, verglichen mit `en.json` und `de.json` und mit dem Kontext im Code (`Services/Display.cs`, `ViewModels/*`). Erst danach habe ich den Bericht des Übersetzers gelesen.

Die Übersetzung ist insgesamt gut. Sie klingt natürlich, Diakritika und Kasus stimmen, und die Platzhalter sind sauber eingebaut. Alle Plurale sind korrekt. Geprüft habe ich mit 1, 2, 5, 12, 22 und 25 (z. B. „1 dokument / 2 dokumenty / 5, 12, 25 dokumentów / 22 dokumenty“), auch die Genitivformen nach „z“ („z 2 wyciągów bankowych“). Der `language`-Block ist korrekt: dd.MM.yyyy, polnische Monatskürzel, Komma als Dezimaltrennzeichen und ein geschütztes Leerzeichen als Tausendertrennzeichen. „{0}%“ ohne Leerzeichen ist im Polnischen üblich und zulässig.

Korrigieren musste ich
- einen Sinnfehler (ReasonOutOfScope),
- eine falsche Fachbedeutung (SubtypeCreditNote),
- eine Verwechslungsgefahr mit dem polnischen Recht (Kleinunternehmer),
- missverständliche oder holprige Formulierungen.

## Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| ReasonOutOfScope | Wygląda na brak dokumentu podatkowego | Nie wygląda na dokument podatkowy | Sinnfehler: „Es sieht aus, als *fehle* ein Steuerbeleg“ statt „sieht nicht wie ein Steuerbeleg aus“. |
| ClassUnknown | Nie dokument podatkowy | Dokument niepodatkowy | „Nie dokument …“ ist ungrammatisch und ein Lehnbau aus dem Englischen. Die neue Form ist eine idiomatische Klassenbezeichnung und kurz genug für die Auswahlliste. |
| SubtypeCreditNote | nota kredytowa | Gutschrift (samofakturowanie) | Laut Code und DESIGN.md ist `credit_note` die vom Auftraggeber ausgestellte Gutschrift (Self-Billing, z. B. Agentur oder Plattform; § 14 Abs. 2 UStG). „Nota kredytowa“ bedeutet im Polnischen eine Minderung oder Korrektur und wäre damit fachlich falsch. Der deutsche Begriff bleibt gemäß Glossar stehen, ergänzt um die polnische Erklärung. Die Lieferanten-Gutschrift „nota kredytowa dostawcy“ (SubtypeCreditNoteIncoming) ist korrekt und bleibt. |
| VatSmallBusinessNoVat | mały przedsiębiorca, bez VAT (§ 19 UStG) | Kleinunternehmer, bez VAT (§ 19 UStG) | „Mały przedsiębiorca“ ist ein definierter Begriff des polnischen Rechts (Art. 7 Prawo przedsiębiorców) mit ganz anderer Bedeutung. Das verstößt gegen die Glossarregel „deutsche Steuerbegriffe bleiben deutsch, keine Gleichsetzung mit fremden Konzepten“. In Deutschland lebende Nutzer kennen den Begriff „Kleinunternehmer“. |
| VatExemptTeaching | zwolnione nauczanie (§ 4 Nr. 21 UStG) | nauczanie zwolnione z VAT (§ 4 Nr. 21 UStG) | „Zwolnione nauczanie“ ist unklar und lässt sich auch als „verlangsamter Unterricht“ lesen. Die Befreiung muss benannt werden. |
| VatExemptCultural | zwolniona usługa kulturalna (§ 4 Nr. 20 UStG) | usługa kulturalna zwolniona z VAT (§ 4 Nr. 20 UStG) | Wie oben, gleiche Bauweise. |
| VatExemptRent | zwolniony najem pomieszczeń (§ 4 Nr. 12 UStG) | najem pomieszczeń zwolniony z VAT (§ 4 Nr. 12 UStG) | Wie oben, gleiche Bauweise. |
| ReasonNotApplicableFound | {0}: znaleziono, choć nie powinno go być | {0}: znaleziono, choć nie oczekiwano | „go“ (maskulin/neutral) passt nicht zu femininen Feldnamen („Data dokumentu“, „Suma netto“). Die neue Fassung ist geschlechtsneutral. |
| CheckVatGroupsSum | wiersze VAT nie sumują się do sum | wiersze VAT nie sumują się do kwot łącznych | „sumują się do sum“ ist eine holprige Doppelung. |
| EditHint | … i uczy jego układu. | … i uczy model jego układu. | „uczy jego układu“ lässt offen, wer lernt, und klingt, als lehre das Bestätigen den Beleg. Gemeint ist, dass das Modell das Layout lernt. |
| TabAudit | Dziennik zmian | Dziennik zdarzeń | „Dziennik zmian“ bedeutet in polnischer Software meist das Änderungsprotokoll einer Version (Changelog). Das Protokoll führt außerdem Exporte und Sicherungen, die keine Änderungen sind. „Dziennik zdarzeń“ ist der übliche Begriff. |
| AuditTitle | Dziennik zmian | Dziennik zdarzeń | Wie oben. |
| WelcomeArchive | … trafia do dziennika zmian. | … trafia do dziennika zdarzeń. | An den neuen Begriff angeglichen. |

## Bewertung der Begriffswahl des Übersetzers

- **Unpersönliche Formen und „proszę …“ statt Pan/Pani:** richtig und in polnischer Software üblich. Die Anredeform „Pan/Pani“ wäre schwerfällig, „Ty“ zu salopp. Bei Schaltflächen ist der Imperativ („Otwórz“, „Importuj“) Standard. Die Mischung aus „proszę + Infinitiv“ in Sätzen und kurzem Imperativ in Klammerhinweisen („uruchom mtax fx fetch“, „podziel ręcznie“) ist in polnischen Programmen verbreitet und akzeptabel. „Własne dokumenty, własny komputer“ ist eine gelungene Lösung ohne direkte Anrede.
- **„projekt rozliczenia“:** passend. „Rozliczenie“ ist das übliche Wort für eine Steuerabrechnung, und „projekt“ vermittelt den Entwurfscharakter. Zusammen mit „Tylko projekt – nie do złożenia w urzędzie skarbowym (Finanzamt)“ ist der Hinweis „nicht zur Abgabe“ eindeutig.
- **„Nie dokument podatkowy“:** nicht übernommen, siehe Tabelle. Die Glossarregel „no tax document“ ist mit „Dokument niepodatkowy“ bzw. „Nie wygląda na dokument podatkowy“ inhaltlich erfüllt.
- **„mały przedsiębiorca“:** Die Begründung des Übersetzers, „zwolnienie podmiotowe“ zu vermeiden, stimmt. Er hat aber übersehen, dass „mały przedsiębiorca“ selbst ein polnischer Rechtsbegriff ist. Deshalb habe ich es korrigiert.
- **„nota kredytowa“ für Gutschrift:** Das ist nur für die Lieferanten-Gutschrift richtig. Die Self-Billing-Gutschrift hat der Übersetzer verkannt, siehe Tabelle.
- **„Dziennik zmian“:** ersetzt, siehe Tabelle.
- Gut gewählt sind außerdem:
  - „Nr VAT-UE“ für die USt-IdNr. und „numer podatkowy“ für die Steuernummer (bewusst nicht „NIP“)
  - „odwrotne obciążenie“, „faktura zakupu/sprzedaży“, „tytuł płatności“
  - „decyzja o składkach“ für Bescheid und „polisa“
  - die EÜR-Erklärung im Willkommenstext
- Vertretbar, aber nicht geändert:
  - „Paragon“ für die Klasse Quittung: im Alltag verständlich, auch wenn eine Quittung nicht immer ein Kassenbon ist
  - „faktura storno“
  - „rozliczenie wypłat“ für die Ausschüttungsabrechnung
  - „Daty według znalezionych płatności“ als Checkbox-Beschriftung neben dem Imperativ „Uwzględnij …“

## Offene Fragen und Probleme in der englischen Quelle

1. **SubtypeCreditNote „credit note“** ist mehrdeutig. Im Englischen und in den meisten Sprachen bedeutet es eine Gutschrift im Sinne einer Minderung oder Korrektur. Gemeint ist aber die Self-Billing-Gutschrift. Vorschlag für `en.json`: „self-billed credit note“. Das betrifft wahrscheinlich auch die anderen Übersetzungen.
2. **PaymentsMatched „{0} transactions matched to payments“:** „transaction“ und „payment“ sind hier praktisch dasselbe. Gezählt werden die Zuordnungen (`result.Links.Count`). Der Übersetzer hat deshalb neutral „dopasowanie/-a/-ń do płatności“ gewählt, was ich für richtig halte. In der Quelle wäre „documents matched to payments“ klarer.
3. **ReasonUncertain „Uncertain {0}“** bekommt einen rohen internen Code als Argument (`Display.cs`, `low_margin`-Fallback), der nie übersetzt wird. Das sollte man im Code prüfen.
4. **DraftCountsReviewed/Unreviewed:** `{1}` ist eine nackte Zahl, deshalb die Form „pominięto: {1}“. Das funktioniert, aber ein Plural-Text in der Quelle wäre sauberer.

## Prüfergebnis

`check_lang.py pl` → **OK** (nach allen Änderungen)

Geändert habe ich nur `src/MusicianTax.Desktop/Localization/Languages/pl.json`. Ich habe kein dotnet ausgeführt und nichts committet.
