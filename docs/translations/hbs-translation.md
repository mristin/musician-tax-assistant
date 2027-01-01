Die Datei `src/MusicianTax.Desktop/Localization/Languages/hbs.json` (Code `hbs`, Name `Bosanski/Hrvatski/Srpski`, lateinische Schrift) ist geschrieben. Der Checker `check_lang.py hbs` meldet **OK**. dotnet build/test habe ich nicht ausgeführt, nichts committet und nur hbs.json geändert. Das Hilfsskript, das die Datei erzeugt, lag in einer temporären Datei (hbs/gen.py), die nicht aufbewahrt ist.

## Umfang
- **Texte:** Alle Schlüssel aus en.json sind übersetzt, in derselben Reihenfolge, mit UTF-8 und 2 Leerzeichen Einrückung. Alle Platzhalter `{n}` bleiben erhalten, auch `#{0}`, `--models <folder>`, `mtax fx fetch` und die Pfade.
- **Sprachblock:**
  - Dezimaltrennzeichen `,`, Tausendertrennzeichen `.`.
  - Datum `dd.MM.yyyy.` mit Schlusspunkt.
  - Beträge `{0} €` und `{0} {1}`, Prozent `{0} %`.
- **Monatsabkürzungen:** Ich habe römische Ziffern I–XII gewählt statt „jan., feb., …“. Grund: Kroatisch hat eigene Monatsnamen (siječanj, veljača, svibanj …), Bosnisch und Serbisch internationale (januar, februar, maj …). Selbst „maj“ gegenüber „svibanj“ wäre schon nicht neutral. Römische Monatsziffern sind in allen drei Standards üblich (z. B. „12. V. 2026.“). Das Datumsformat nutzt ohnehin kein `MMM`.
- **Pluralformen:**
  - Schema: one = Nominativ Singular, few = Paukal (Genitiv Singular), other = Genitiv Plural.
  - Beispiele: „dokument / dokumenta / dokumenata“, „stavka / stavke / stavki“.
  - Das Partizip stimmt jeweils überein: „{0} dokument uračunat / dokumenta uračunata / dokumenata uračunato“, „transakcija uparena / transakcije uparene / transakcija upareno“.
  - Präposition mit Genitiv: „iz {0} bankovnog izvoda / bankovna izvoda / bankovnih izvoda“.
- **Anrede:** Durchgehend formell mit „Vi“, in der direkten Anrede großgeschrieben („Vaši dokumenti, Vaš kompjuter“, „Vaš unos“).
- **Buttons:** Sie stehen im Imperativ 2. Person Singular („Otvori…“, „Uvezi dokumente…“, „Sačuvaj nacrt…“). Das ist die übliche Konvention in Software auf Kroatisch, Bosnisch und Serbisch und keine Duz-Anrede. Ein Prüfer könnte das trotzdem anmerken. Das „…“ bleibt auf allen Buttons, die einen Dialog öffnen.

## Varianten-Entscheidungen (Standards weichen ab)
- **Lautung:** Ich habe durchgehend die ijekavische Form gewählt: provjera, promjena, izmjena, cijena, procjena, prijedlog, savjetnik, posljednja, redoslijed, rješenje, raspodjela, mješovita, uvijek, umjesto, vrijedi, njemački (statt der ekavischen Formen proveravati, promena, cena, nemački …). Ijekavisch teilen Bosnisch, Kroatisch und Montenegrinisch, und in Serbien wird es verstanden.
- **Rechnung = „račun“, nicht „faktura“:** Das ist Standard in HR und BA und in RS ebenfalls gebräuchlich. Daraus folgen „e-račun“, „ulazni/izlazni račun“ und „storno račun“. Hinweis: „račun“ heißt auch „Konto“, deshalb „IBAN računa“ und „s drugog računa“. Aus dem Kontext ist das eindeutig.
- **Datei = „datoteka“, nicht „fajl“:** Es ist das Standardwort in allen drei Normen; „fajl“ ist umgangssprachlich.
- **Ordner = „folder“:** Kroatisch „mapa“ und Serbisch (Windows) „fascikla“ sind jeweils einseitig. „folder“ wird überall verstanden und ist in BA und RS üblich.
- **Computer = „kompjuter“:** Statt „računalo“ (HR) oder „računar“ (BA/RS).
- **Oberfläche = „aplikacija“:** Statt „sučelje“ (HR) oder „interfejs“ (RS), z. B. „Jezik aplikacije“.
- **Steuer-Adjektiv = „porezni“:** Also „porezni nacrt“, „porezna prijava“, „porezni broj“, „porezna uprava“ (HR/BA) statt serbisch „poreski“. Das ist ein Kompromiss nach Mehrheit der Standards.
- **USt/MwSt = „PDV“:** Die Abkürzung ist in allen drei Sprachen gleich.
- **Speichern = „sačuvati / čuvanje“:** Das ist Standard in BA und RS, im Kroatischen verständlich und vorhanden, statt kroatisch „spremiti“.
- **Liste = „lista“:** Statt „popis“ (HR) oder „spisak“ (RS).
- **Sicherung = „rezervna kopija“:** Statt „sigurnosna kopija“ (HR); „rezervna“ ist überall üblich.
- **Kontoauszug = „bankovni izvod“, Auszugszeile „stavka izvoda“:** Statt kroatisch „izvadak“ und serbisch „bankarski“. „izvod“ wird auch in Kroatien verstanden.
- **Aussteller/Empfänger = „izdavatelj / primatelj“:** Die Endung „-telj“ ist in HR und BA normgerecht und in RS verständlich. Die Alternative „izdavalac / primalac“ wirkt in Kroatien serbisch.
- **Kleinunternehmer = „mali poduzetnik“:** Wie im Glossar „small business (§ 19 UStG)“ vorgesehen, mit HR/BA-Form statt serbisch „preduzetnik“.
- **Wechselkurs = „devizni kurs“:** Gewählt nach BA/RS/ME statt kroatisch „tečaj“.
- **offline = „izvan mreže“:** Statt „van mreže“ (RS); „izvan“ ist überall korrekt.
- **Neutrale Umschreibungen, die strittige Wörter ganz vermeiden:**
  - „otisnuto“ statt „odštampano“ (RS) oder „tiskano“ (HR)
  - „plaćanje u dijelovima“ statt „djelimično“ (BA/RS) oder „djelomično“ (HR)
  - „uz njih“ statt „pored“ (RS/BA) oder „pokraj“ (HR)
  - „preuzete iz“ statt „potječu“ (HR) oder „potiču“ (RS)
  - „stavke ne odgovaraju neto iznosu“ statt „zbroj“ (HR) oder „zbir“ (RS/BA)
  - „Uvezeno: {0} …“ statt „dodano“ (HR) oder „dodato“ (RS)
  - Die Aktionen im Protokoll stehen als Substantive (dodavanje, ispravka, izvoz, vraćanje …). So entfällt der Gegensatz zwischen den Partizipien „-no“ und „-to“.
  - „reverse charge (PDV plaća primatelj)“ vermeidet den Gegensatz zwischen „obveza“ (HR) und „obaveza“ (BA/RS).
  - „Izaberite jezik“ statt „Odaberite“ (eher HR).

## Schwierige Fachbegriffe
- **EÜR:** bleibt deutsch, mit Erklärung „EÜR (obračun prihoda i rashoda)“.
- **Finanzamt:** „porezna uprava (Finanzamt)“ in DraftNotForFiling.
- **Royalty statement:** „obračun tantijema“; „tantijemi“ ist in allen drei Sprachen geläufig.
- **Credit note:** „knjižno odobrenje“, die Lieferanten-Gutschrift „knjižno odobrenje dobavljača“.
- **Till receipt:** „blagajnički račun“.
- **Weitere Belegarten:**
  - Contribution notice: „rješenje o doprinosima“ (Beitragsbescheid)
  - Premium notice: „račun za premiju“ (wie de: Beitragsrechnung)
  - Policy schedule: „polisa osiguranja“
- **Payment reference:** „svrha plaćanja“ (Verwendungszweck).
- **Steuerbefreiungen:** z. B. „nastava oslobođena PDV-a (§ 4 Nr. 21 UStG)“; die Paragraphen sind unverändert.
- **VAT ID:** „PDV ID broj“.
- **Out of scope:** „Nije porezni dokument“ (laut Glossar „no tax document“).
- **Review/reviewed:** „provjeriti / provjereno“.
- **Match:** „upariti / uparivanje“.
- **Mapping:** „(porezno) mapiranje“.

## Unklare oder auffällige englische Quelltexte
- **PaymentsUnpaid** („{0} without a payment“): Dieser Text bekommt die Zahl als einfachen String, ohne Pluralformen. Daher habe ich gemäß Leitfaden eine pluralfreie Form gewählt: „bez plaćanja: {0}“.
- **PaymentsMatched** („transaction matched to a payment“): Gemeint ist laut de ein „Vorgang“ (Beleg bzw. Transaktion). Übersetzt als „transakcija“. Zusammen mit „Transfers without a document“ = „Transakcije bez dokumenta“ könnte das leicht doppeldeutig sein.
- **ExcludedOtherYear** („paid or dated in {0}“): Ich nehme an, `{0}` ist eine Jahreszahl, daher „u godini {0}“. Falls `{0}` etwas anderes sein kann, müsste der Text angepasst werden.
- **HintEntered** („entered by you“): Ein Partizip mit „Vi“ wäre geschlechtsabhängig („unio/unijela“). Deshalb steht dort „Vaš unos“.
- **DraftMapping:** „a tax adviser“ ist als „porezni savjetnik“ übersetzt, also nur maskulin. Die deutsche Fassung nennt beide Formen; bei Bedarf kann man „porezni savjetnik ili savjetnica“ ergänzen.
- **Inhaltlich falsche Quelltexte** habe ich nicht gefunden.
