## Bericht: Französische Übersetzung (fr)

**Datei:** src/MusicianTax.Desktop/Localization/Languages/fr.json (neu). Ich habe nur diese Datei geändert, nichts committet und weder dotnet build noch dotnet test ausgeführt. Das Generator-Skript lag in einer temporären Datei (fr/gen.py), die nicht aufbewahrt ist.

**Prüfergebnis:** `check_lang.py fr` gibt **OK** aus. Alle Schlüssel aus en.json sind in derselben Reihenfolge vorhanden, die Platzhalter stimmen überein, und die Pluralformen `one`/`other` sind gesetzt.

**Was übersetzt wurde:** alle Texte unter `texts` (rund 245 Schlüssel, darunter 9 Plural-Objekte) sowie der Block `language`:
- Dezimaltrennzeichen `,`
- Tausendertrennzeichen: schmales geschütztes Leerzeichen (U+202F), wie in .NET bei fr-FR
- Datum `dd/MM/yyyy`
- 12 Monatsabkürzungen (janv. … déc.)
- `{0} €`, `{0} {1}` und `{0} %`, jeweils mit geschütztem Leerzeichen (U+00A0)

Ich habe durchgehend die Höflichkeitsform *vous* verwendet. Vor `:` und `;` steht ein geschütztes Leerzeichen (U+00A0), wie es die französische Typografie verlangt. Die Auslassungspunkte `…` auf Dialog-Buttons sowie `–`, `·`, `≠` und `×` sind erhalten. `#{0}` bleibt unverändert, aus `--models <dir>` wird `--models <dossier>`.

**Entscheidungen bei schwierigen Begriffen:**
- **document → „justificatif“** (Beleg), so wie im Beispiel des Glossars. Für „Kein Steuerbeleg / out of scope“ steht „Pas un justificatif fiscal“.
- **review/reviewed → „vérifier / vérifié“**, also „à vérifier“ für „zu prüfen“. „File de vérification“ steht für die Prüfliste.
- **Tax draft → „Brouillon fiscal“**. Das ist kurz genug für den Tab. „Déclaration“ habe ich bewusst vermieden, damit es nicht nach einer abgabefertigen Erklärung klingt.
- **EÜR** bleibt deutsch. Bei der ersten Nennung im Willkommenstext steht die Erklärung „(état des recettes et dépenses)“ dahinter.
- **Audit log → „Journal“**.
- **Finanzamt → „centre des impôts (Finanzamt)“**, wie im Glossar vorgesehen.
- **VAT → TVA, net/gross → HT/TTC.** Diese Abkürzungen sind in Frankreich auf Rechnungen üblich und auf Buttons und in Tabellen kurz.
- **Kleinunternehmer → „petite entreprise, sans TVA (§ 19 UStG)“.** Das französische „franchise en base“ habe ich bewusst nicht verwendet: Es ist ein französisches Rechtsinstitut, und laut Glossar soll kein fremdes Konzept gleichgesetzt werden.
- **Reverse charge → „autoliquidation“.** Das ist der EU-weit übliche französische Fachbegriff für denselben Mechanismus.
- **Steuerbefreiungen** heißen „exonéré(e) (§ 4 Nr. … UStG)“. Die Paragrafenangaben sind unverändert.
- **USt-IdNr. / Steuernummer → „N° de TVA“ / „N° fiscal“** (für „Issuer“ jeweils mit „de l'émetteur“), IBAN bleibt.
- **Matching/reconciler → „rapprochement / rapprocher“.** Das ist der Fachbegriff der Buchhaltung (rapprochement bancaire).
- **Royalty statement → „Relevé de droits d'auteur“.**
- **Distribution statement (Ausschüttungsabrechnung) → „relevé de répartition“.**
- **Contribution notice (Beitragsbescheid) → „avis de cotisation“.**
- **Premium notice → „avis d'échéance de prime“.**
- **Policy schedule (Versicherungsschein) → „police d'assurance“.**
- **Performance contract → „contrat de concert“.**
- **Tax mapping → „correspondance fiscale“.**
- **„no position for {0}“ → „aucune ligne de l'EÜR pour {0}“.** „Position“ meint hier eine EÜR-Zeile und nicht eine Rechnungsposition.
- **Rechnungspositionen → „ligne(s) d'article“.** „Imported“ und „DraftCounts…“ verwenden „ajouté(s)“ und „écarté(s)“, weil die Platzhalter reine Zahlen sind und die Sätze kein eigenes Plural-Objekt haben.

**Unklare oder auffällige englische Quelltexte:**
- **ReasonNotApplicableFound** („{0} found where none is expected“): `{0}` ist ein Feldname, dessen Geschlecht im Französischen nicht bekannt ist. Ich habe deshalb umformuliert zu „{0} : valeur trouvée alors qu'aucune n'est attendue“.
- **ReasonUncertain** („Uncertain {0}“): Hier wird `{0}` roh als interner Bezeichner übergeben und nicht übersetzt (siehe Display.cs). Ich habe „Incertain : {0}“ geschrieben.
- **PaymentsUnpaid** („{0} without a payment“): Die reine Zahl ohne Substantiv wirkt auch im Englischen knapp. Ich habe „{0} sans paiement“ übernommen.
- **SubtypeCreditNote** „credit note“: Im deutschen Kontext ist das eine Gutschrift (oft im Gutschriftverfahren), im Französischen ist „avoir“ meist ein Korrekturbeleg. Ich habe „avoir“ gewählt, das ist aber nicht völlig deckungsgleich.
