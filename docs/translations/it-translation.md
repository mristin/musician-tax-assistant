## Bericht: Italienische Übersetzung (it)

**Datei:** src/MusicianTax.Desktop/Localization/Languages/it.json. Ich habe nur diese Datei geändert, nichts committet und weder `dotnet build` noch `dotnet test` ausgeführt.

**Ergebnis des Prüfskripts:** `check_lang.py it` gibt **OK** aus. Alle Schlüssel sind in der Reihenfolge von en.json vorhanden und alle Platzhalter erhalten, einschließlich `#{0}` und `--models <cartella>`. Die Pluralformen sind `one`/`other`.

**Übersetzt:** alle Texte aus en.json.
- **Anrede:** förmlich mit Lei („Scelga la lingua“, „verifichi ogni valore“, „I Suoi documenti, il Suo computer“).
- **Auslassungspunkte:** Das „…“ steht weiterhin auf den Knöpfen, die einen Dialog öffnen.
- **`language`-Block:**
  - Dezimalzeichen „,“, Tausendertrennzeichen „.“
  - Datum `dd/MM/yyyy`
  - Monate: gen, feb, mar, apr, mag, giu, lug, ago, set, ott, nov, dic
  - Beträge `{0} €` bzw. `{0} {1}`, Prozent `{0}%`

**Entscheidungen bei schwierigen Begriffen:**
- **Beleg / document → „documento“.** Das ist kurz und allgemein verständlich. „Giustificativo“ wäre fachlicher, aber länger und weniger geläufig.
- **review / reviewed → „verificare / verificato“.** Die Prüfliste heißt „Coda di verifica“.
- **EÜR → „EÜR (calcolo dell'utile per cassa)“.** Die Erklärung steht einmal im Willkommenstext; sonst bleibt der Begriff deutsch, wie im Glossar verlangt.
- **Kleinunternehmer → „piccola impresa, senza IVA (§ 19 UStG)“.** „Regime forfettario“ habe ich bewusst nicht verwendet: Das ist eine italienische Regelung und nicht dasselbe.
- **USt-IdNr. → „Partita IVA“.** Das ist das übliche italienische Wort für die Umsatzsteuer-ID.
- **Steuernummer → „Numero fiscale“.** „Codice fiscale“ habe ich bewusst vermieden: Das ist die italienische persönliche Steuerkennung und würde in die Irre führen.
- **Finanzamt → „ufficio delle imposte (Finanzamt)“** in `DraftNotForFiling`.
- **Reverse charge → „inversione contabile (reverse charge)“.** Das ist der offizielle italienische Begriff; den englischen, in Italien gängigen Ausdruck habe ich in Klammern ergänzt.
- **Out of scope → „Non è un documento fiscale“**, entsprechend dem Glossar.
- **Royalty statement → „Rendiconto diritti d'autore“; distribution statement → „rendiconto di ripartizione“** (Ausschüttung, z. B. GEMA).
- **Belegarten:**
  - Eingangsrechnung → „fattura passiva“, Ausgangsrechnung → „fattura attiva“ (italienische Fachbegriffe der Buchhaltung)
  - Kassenbon → „scontrino“
  - Stornorechnung → „storno“
  - Gutschrift → „nota di credito“
- **Kontoauszug-Begriffe:** Verwendungszweck → „Causale“ (wie im italienischen Bankwesen); Beitragsbescheid → „avviso di contribuzione“; Beitragsrechnung → „avviso di premio“.
- **Zuordnen / match → „abbinare / abbinamento“.** Sammelüberweisung → „bonifico cumulativo“.
- **Weitere Begriffe:**
  - Protokoll → „Registro“ (Reiter) bzw. „Registro delle modifiche“ (Titel)
  - Steuerentwurf → „Bozza fiscale“
  - Steuerzuordnung → „mappatura fiscale“
  - confidence → „affidabilità“, score → „punteggio“
- **„named copies“ → „copie rinominate“.** Gemeint sind die umbenannten Kopien neben den Originalen.
- **Zahl ohne Plural:** `PaymentsUnpaid` heißt „senza pagamento: {0}“, `DraftCountsReviewed`/`DraftCountsUnreviewed` heißen „esclusi: {1}“. So braucht der Text keine Pluralform.

**Mehrdeutige oder fragliche englische Quelltexte:**
- **`Counts` und `PaymentsUnpaid`:** `{0}` bzw. `{1}` sind reine Zahlen ohne Pluralform. Im Englischen geht das, im Italienischen müsste sich das Nomen anpassen. Ich habe deshalb Formulierungen mit Doppelpunkt bzw. ohne Nomen gewählt.
- **`Imported`:** „{0} added, {1} already…, {2} failed“ – die Partizipien stehen im Italienischen immer im Plural („aggiunti“). Bei genau 1 ist das grammatisch leicht unschön, aber verständlich.
- **`ReasonNotApplicableFound`:** „{0} found where none is expected“ – das Geschlecht des eingesetzten Feldnamens ist unbekannt. Ich habe die männliche Form „trovato“ gewählt.
- **`ExcludedNoPosition`:** „no position for {0}“ – „position“ meint vermutlich eine Zeile oder Position der EÜR. Ich habe „nessuna voce per {0}“ gewählt.
- **`DraftMapping`:** Hier steht nur „un consulente fiscale“ (männlich als neutrale Form). Das Deutsche nennt beide Formen; das wäre im Italienischen zu lang.
