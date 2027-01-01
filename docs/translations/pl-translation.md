## Polnische Übersetzung (pl) – Bericht

Ich habe die Datei `src/MusicianTax.Desktop/Localization/Languages/pl.json` neu angelegt. Sie enthält alle 241 Texte und den `language`-Block, in derselben Reihenfolge wie `en.json`. Sonst habe ich nichts geändert, nichts committet und kein dotnet build/test ausgeführt.

**Prüfung:** `check_lang.py pl` gibt **OK** aus.

### `language`-Block
- `name` ist „Polski“.
- Zahlen: Dezimaltrennzeichen „,“, Tausendertrennzeichen ein geschütztes Leerzeichen (U+00A0, im Byte-Dump geprüft).
- Datum „dd.MM.yyyy“, dazu die Monatskürzel sty, lut, mar, kwi, maj, cze, lip, sie, wrz, paź, lis, gru.
- Beträge „{0} €“ und „{0} {1}“, Prozent „{0}%“.

### Plurale
Alle Pluraltexte haben die Formen one/few/many, und der Fall stimmt jeweils. Beispiele:
- „dokument / dokumenty / dokumentów“
- „pozycja / pozycje / pozycji“
- „wiersz / wiersze / wierszy VAT“
- „z {0} wyciągu bankowego / z {0} wyciągów bankowych“ (nach „z“ steht der Genitiv, auch bei der Form few)
- „Uwzględniono {0} …“: Die unpersönliche Verbform passt zu allen drei Formen und muss nicht angeglichen werden.

### Anrede
Ich habe unpersönliche Formen und „proszę …“ verwendet, wie es in polnischer Software üblich ist, und nicht die schwerfällige Form „Pan/Pani“. Beispiele: „Język można zmienić…“, „proszę sprawdzać każdą wartość“. „Your documents, your computer“ heißt deshalb „Własne dokumenty, własny komputer“, und „entered by you“ heißt „wpisane przez użytkownika“.

### Schwierige Begriffe
- **Steuerentwurf / Tax draft:** „projekt rozliczenia“. „Rozliczenie (podatkowe)“ ist das übliche polnische Wort für die Steuerabrechnung, und „projekt“ bedeutet hier Entwurf.
- **EÜR:** bleibt Deutsch. Im Willkommenstext steht beim ersten Vorkommen die Erklärung „(niemieckiego rachunku nadwyżki przychodów nad kosztami)“.
- **Beleg/document:** „dokument“.
- **review/reviewed:** „sprawdzić / sprawdzony“; „do sprawdzenia“ für „zu prüfen“.
- **Audit log:** „Dziennik zmian“.
- **USt/VAT:** „VAT“, wie in Polen üblich. **USt-IdNr.:** „Nr VAT-UE“, der übliche polnische Ausdruck. **Steuernummer:** „numer podatkowy“.
- **Kleinunternehmer:** „mały przedsiębiorca, bez VAT (§ 19 UStG)“, mit der Gesetzesangabe. Den polnischen Begriff „zwolnienie podmiotowe“ habe ich bewusst nicht verwendet, weil er ein anderes Rechtsinstitut bezeichnet.
- **Steuerbefreiungen:** „zwolnione nauczanie / zwolniona usługa kulturalna / zwolniony najem pomieszczeń“, die Verweise auf § 4 Nr. … UStG bleiben unverändert.
- **Reverse charge:** „odwrotne obciążenie“, der polnische Fachbegriff.
- **Finanzamt:** „urząd skarbowy (Finanzamt)“.
- **E-Rechnung:** „e-faktura“.
- **Gutschrift / credit note:** „nota kredytowa“, für die Lieferanten-Gutschrift „nota kredytowa dostawcy“. **Stornorechnung:** „faktura storno“.
- **Belegklassen:**
  - Quittung/Receipt: „Paragon“
  - Tantiemenabrechnung: „Rozliczenie tantiem“
  - Behördenschreiben: „Pismo urzędowe“
  - out of scope: „Nie dokument podatkowy“, gemäß Glossar „kein Steuerbeleg“
- **Versicherungsbelege:**
  - Beitragsbescheid: „decyzja o składkach“
  - Beitragsrechnung (premium notice): „rachunek za składkę“, gewählt, damit sie sich vom Beitragsbescheid unterscheidet
  - Versicherungsschein: „polisa“
- **Ausschüttungsabrechnung:** „rozliczenie wypłat“.
- **Steuerzuordnung/Mapping:** „mapowanie (podatkowe)“, in der polnischen IT-Sprache üblich.
- **score / confidence:** „wynik“ / „pewność“.
- **Texte mit Zahl ohne Plural:** Ich habe die Form „Bezeichnung: Zahl“ gewählt. Beispiele: „do sprawdzenia: {1}“, „Dodane: {0}, już w archiwum: {1}, nieudane: {2}.“, „bez płatności: {0}“, „pominięto: {1}“.
- **ExcludedOtherYear:** „zapłacone lub datowane w roku {0}“, denn {0} ist eine Jahreszahl.

### Unklare englische Quelltexte
- **PaymentsMatched:** „{0} transactions matched to payments“ ist widersprüchlich, weil Transaktion und Zahlung hier praktisch dasselbe sind. Laut Code (`P(T.PaymentsMatched, links)`) wird die Anzahl der Zuordnungen gezählt. Ich habe deshalb neutral „{0} dopasowanie/dopasowania/dopasowań do płatności“ (Zuordnungen zu Zahlungen) übersetzt. Vermutlich sind „documents matched to payments“ gemeint, die englische Quelle sollte geprüft werden.
- **ReasonUncertain:** „Uncertain {0}“ bekommt laut `Display.cs` einen rohen internen Code als Argument, nicht übersetzt. Ich habe „Niepewne: {0}“ geschrieben, damit der Satz grammatisch unabhängig vom Argument bleibt.
- **ReasonNotApplicableFound:** „{0} found where none is expected“. Ich habe „{0}: znaleziono, choć nie powinno go być“ übersetzt. Das „go“ ist maskulin bzw. neutral und passt nicht zu jedem Feldnamen (z. B. „Suma netto“ ist feminin), ist aber gut verständlich.
- **DraftCountsReviewed/Unreviewed:** Das eingesetzte {0} steht am Satzanfang. Deshalb beginnen die DraftCounted-Formen mit einem Großbuchstaben („Uwzględniono …“).
