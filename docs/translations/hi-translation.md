**Hindi-Übersetzung (hi) ist fertig. Der Checker meldet `OK`.**

Datei: src/MusicianTax.Desktop/Localization/Languages/hi.json
Sie ist UTF-8, mit 2 Leerzeichen eingerückt, hat alle Schlüssel in der Reihenfolge von en.json und alle Platzhalter (auch `#{0}` und `--models <फ़ोल्डर>`). Ich habe nur diese Datei bearbeitet, nichts committet und kein dotnet ausgeführt. Eine Hilfsdatei lag in einer temporären Datei (hi/texts.json;), die nicht aufbewahrt ist sie wird nicht mehr gebraucht.

**`language`-Block**
- Name „हिन्दी“.
- Dezimaltrennzeichen „.“, Tausendertrennzeichen „,“, also keine Lakh-Gruppierung. Westliche Ziffern.
- Datum „dd/MM/yyyy“. Die Monatsabkürzungen folgen CLDR: जन॰, फ़र॰, मार्च, अप्रैल, मई, जून, जुल॰, अग॰, सित॰, अक्तू॰, नव॰, दिस॰. Bei diesem Datumsformat werden sie nicht angezeigt.
- `money_eur` „€{0}“, `percent` „{0}%“.
- `money_other` habe ich wie im Englischen als „{1} {0}“ gelassen (z. B. „USD 12.50“). Die Vorgabe nannte dafür keinen Wert.

**Was übersetzt ist:** alle 247 Texte, also Werkzeugleiste, Sprachwahl, Willkommensseite, Prüfliste, Felder, Klassen und Belegarten, USt-Angaben, Prüfgründe, Zahlungen, Steuerentwurf und Protokoll. Die Anrede ist durchgehend höflich (आप-Imperativ wie „खोलें“, „चुनें“). Sätze enden mit „।“. „…“ steht weiter auf den Knöpfen, die einen Dialog öffnen, und `–`, `·`, `≠`, `×` sind erhalten.

**Schwierige Begriffe**
- **Beleg / document → दस्तावेज़** (maskulin). Das Wort ist neutral und allgemein verständlich; im Plural ändert es sich nicht.
- **Archiv → आर्काइव**: das gängige Lehnwort, gemeint ist der Ordner und kein ZIP.
- **review / geprüft → जाँच / जाँचा गया**. „To review“ heißt „जाँच बाकी“ (wörtlich „Prüfung ausstehend“).
- **Steuerentwurf → टैक्स ड्राफ़्ट**. Das ist Alltagshindi; das formelle „कर मसौदा“ wirkt in Software steif.
- **Finanzamt → कर कार्यालय (Finanzamt)**, wie im Glossar.
- **EÜR**: bleibt deutsch. Im Willkommenstext steht beim ersten Vorkommen die Erklärung „EÜR (नकद आधार पर लाभ का विवरण)“, also „Gewinnaufstellung auf Zuflussbasis“.
- **VAT / USt**: als „VAT“ in lateinischer Schrift, analog zu PDF und OCR. Das devanagarische „वैट“ wäre auch möglich gewesen, aber „VAT“ ist für Leute in Deutschland eindeutiger.
  - VAT ID → „VAT ID“
  - Steuernummer → „टैक्स नंबर“
  - IBAN bleibt IBAN
- **Kleinunternehmer → लघु व्यवसाय, VAT नहीं (§ 19 UStG)**. Die Gesetzesverweise (§ 4 Nr. 12/20/21 UStG) sind unverändert.
- **Reverse Charge → रिवर्स चार्ज**. Den Begriff kennen indische Nutzer aus dem GST-System.
- **Gutschrift / credit note → क्रेडिट नोट**, Stornorechnung → रद्दीकरण इनवॉइस. Beide sind in Indien üblich.
- **Rechnung → इनवॉइस** (Hotelrechnung aber „होटल बिल“), Quittung → रसीद, Kontoauszug → बैंक स्टेटमेंट, Behördenschreiben → सरकारी पत्र.
- **Out of scope → „टैक्स दस्तावेज़ नहीं“** (kein Steuerbeleg), wie im Glossar.
- **Netto / Brutto → नेट / सकल**, Anfangs- und Endsaldo → प्रारंभिक / अंतिम शेष.
- **confidence → विश्वसनीयता**, score → स्कोर, risk → जोखिम, „calibrated“ → कैलिब्रेटेड (Fachbegriff).
- **Abgleich / match → मिलान**.
- **Genus und Numerus bei Feldnamen im Platzhalter** (`ReasonNotApplicableFound`, `ReasonEInvoiceNotLocated`): Die Feldnamen haben unterschiedliches Genus, z. B. तारीख (feminin), मान (maskulin). Deshalb verwende ich Formulierungen, bei denen das Verb nicht mit dem Feldnamen übereinstimmen muss: „{0}: मौजूद है, जबकि अपेक्षित नहीं“ und „{0}: XML से लिया गया, PDF में नहीं दिखा“.
- **`PaymentsMatched`**: Als Konstruktion „{0} लेन-देन का … मिलान हुआ“ ist sie unabhängig von der Kongruenz.
- **Pluralformen** („one“ gilt für 0 und 1): मद/मदें, पंक्ति/पंक्तियाँ, गिना गया/गिने गए. Bei दस्तावेज़ und बैंक स्टेटमेंट sind beide Formen gleich.

**Bewusst nicht übersetzt:** Die Dateinamen `ExportFileName` und `BackupFileName` bleiben „documents.xlsx“ und „archive-backup.zip“. Dateinamen in Devanagari können je nach Dateisystem und ZIP-Werkzeug Probleme machen. Bei Bedarf kann man das ändern.

**Unklare oder fragwürdige Stellen im Englischen**
- **`ExcludedNoPosition`** („no position for {0}“): „position“ meint vermutlich die EÜR-Zeile, für die es keine Zuordnung gibt. Ich habe das ausdrücklich gemacht: „{0} के लिए कोई EÜR पंक्ति नहीं“ (keine EÜR-Zeile für {0}). In {0} steht anscheinend ein interner, unübersetzter Bezeichner.
- **`PaymentsPaidBy`** („Paid by (bank statement)“): Das ist eine Spaltenüberschrift. Ich habe sie als „भुगतान (बैंक स्टेटमेंट से)“ übersetzt, also „Zahlung (aus dem Kontoauszug)“; wörtlich „bezahlt durch“ wäre im Hindi missverständlich.
- **`PaymentsMatched`**: Im Englischen steht „transaction“, gezählt werden aber Zuordnungen (`links`). Ich habe „transaction“ als लेन-देन übernommen.
- **`CheckVatStatement`** („VAT charged although the document says none is“): Der Satz ist etwas holprig, die Bedeutung aber klar. Ich habe sinngemäß übersetzt.
