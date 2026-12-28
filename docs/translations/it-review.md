## Review: Italienische Übersetzung (it)

**Geprüfte Datei:** src/MusicianTax.Desktop/Localization/Languages/it.json. Verglichen habe ich mit en.json und de.json, den Kontext habe ich in den ViewModels/Views und in docs/images/review.png nachgesehen. Geändert habe ich nur it.json. Nichts ist committet, dotnet habe ich nicht ausgeführt.

### Gesamturteil: **mit Korrekturen veröffentlichungsreif**

Die Übersetzung ist insgesamt sehr gut:
- Sie trifft den Sinn und ist idiomatisch.
- Die Anrede ist durchgehend förmlich (Lei). Knöpfe stehen wie in italienischer Software üblich im Imperativ der 2. Person („Apri“, „Importa“).
- Die Terminologie ist einheitlich:
  - documento / verificare / abbinare
  - bozza fiscale / mappatura fiscale
  - Causale für Verwendungszweck
  - inversione contabile (reverse charge)
- Deutsche Steuerbegriffe bleiben deutsch und werden nicht mit italienischem Recht gleichgesetzt: „piccola impresa (§ 19 UStG)“ statt „regime forfettario“, „numero fiscale“ statt „codice fiscale“.
- Der `language`-Block entspricht den italienischen Konventionen (CLDR):
  - Datum `dd/MM/yyyy`, Dezimalzeichen „,“, Tausendertrennzeichen „.“
  - Monate gen … dic
  - `{0} €`, `{0}%` ohne Leerzeichen
- Die Pluralformen one/other stimmen.

Korrigiert habe ich vor allem drei Dinge:
- eine Ausnahme vom Glossar: USt-IdNr. war als „Partita IVA“ übersetzt;
- Kongruenzfehler um Platzhalter herum: Zahl oder Feldname mit fest gebeugtem Partizip;
- einige holprige oder umgangssprachliche Prüfmeldungen.

### Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| WelcomeText | … prepara una bozza della EÜR (calcolo …) | … prepara una bozza dell'EÜR (calcolo …) | Ein Akronym richtet sein Geschlecht nach dem italienischen Erklärwort („il calcolo“). „EÜR“ beginnt mit einem Vokal, also elidiert „dell'“. |
| Imported | {0} aggiunti, {1} già nell'archivio, {2} non riusciti. | Aggiunti: {0}, già nell'archivio: {1}, non riusciti: {2}. | „1 aggiunti“ ist falsch, und der Text erscheint oft mit 0 oder 1 (Statusleiste). Mit dem Muster „Label: Zahl“ braucht man keine Kongruenz, wie es der Übersetzerleitfaden empfiehlt. |
| Corrected | …; il suo modello le ha apprese. | …; il modello del suo layout le ha apprese. | „modello“ steht in der Oberfläche sonst für die KI-Modelle („Modelli: {0}“). Gemeint ist hier die Layoutvorlage (de: Vorlage), passend zu EditHint („il suo layout viene appreso“). |
| FieldIssuerVatId | Partita IVA dell'emittente | Identificativo IVA dell'emittente | Glossar: „VAT ID“, und es soll kein fremder Begriff gleichgesetzt werden. Die „partita IVA“ ist die italienische Kennung und erfüllt dort zugleich die Rolle der Steuernummer. Gerade die Unterscheidung USt-IdNr. ≠ Steuernummer muss aber erhalten bleiben. „(numero) identificativo IVA“ ist der Begriff der EU-Texte. |
| SubtypePremiumNotice | avviso di premio | avviso di pagamento del premio | „avviso di premio“ ist ein Calque und mehrdeutig (premio = auch Preis/Prämie). Der gewöhnliche Ausdruck ist „avviso di pagamento (del premio)“. |
| ReasonEInvoiceNotLocated | {0}: dall'XML, non trovato nel PDF | {0}: dall'XML, assente nel PDF | {0} ist ein Feldname, oft weiblich („Data del documento“). „assente“ ist geschlechtsneutral. |
| ReasonNotApplicableFound | {0} trovato dove non è previsto | {0}: valore trovato dove non è previsto | Das gleiche Kongruenzproblem („Data del documento trovato“). „valore“ trägt jetzt das Partizip. |
| CheckLinesSum | le voci non danno il totale netto | la somma delle voci non corrisponde al totale netto | „non danno“ ist umgangssprachlich und unpräzise für eine Prüfmeldung. |
| CheckVatGroupsSum | le righe IVA non danno i totali | la somma delle righe IVA non corrisponde ai totali | wie oben, und einheitlich mit CheckLinesSum |
| CheckVatStatement | IVA addebitata benché il documento dichiari di no | IVA addebitata benché il documento la escluda | „dichiari di no“ ist holprig und unklar. |
| PaymentsUnpaid | senza pagamento: {0} | {0} senza pagamento | {0} ist eine reine Zahl (PaymentsViewModel). „3 senza pagamento“ ist kongruenzfrei. Die Doppelpunktform las sich mitten in der Kommaliste von PaymentsSummary falsch („…, senza pagamento: 3, 2 righe …“). |
| DraftDatedByPayments | {0}; datati secondo i pagamenti trovati. | {0}; datazione in base ai pagamenti trovati. | {0} beginnt mit DraftCounted, im Singular „1 documento conteggiato“. „datati“ passt dann nicht. Mit einem Substantiv entfällt die Kongruenz. |
| DraftDatedByDocument | {0}; datati secondo la data del documento. | {0}; datazione in base alla data del documento. | wie oben, dazu die Doppelung „datati … data“ |
| DraftDateByPayments | Data secondo i pagamenti trovati | Usa la data dei pagamenti trovati | Kontrollkästchen mit einer Handlung („Date by payments found“). „Data …“ las sich als Substantiv („Datum“). |

### Zu den Begriffsentscheidungen des Übersetzers (it-translation.md)

- **„documento“ für Beleg:** einverstanden. „giustificativo“ wäre fachlicher, aber zu lang für die Oberfläche.
- **„Partita IVA“ für USt-IdNr.:** nicht einverstanden, siehe Tabelle. Die Begründung des Übersetzers („das übliche italienische Wort“) ist genau die Gleichsetzung, die das Glossar verbietet.
- **„numero fiscale“ für Steuernummer, Verzicht auf „regime forfettario“:** richtig und gut begründet.
- **„fattura passiva / attiva“:** korrekte Begriffe der italienischen Buchhaltung, nicht des Steuerrechts, daher zulässig. Für Laien wären „fattura ricevuta / emessa“ etwas verständlicher; das ist Geschmackssache und bleibt.
- **„avviso di contribuzione“ (Beitragsbescheid):** etwas ungewohnt, aber verständlich. Unverändert.
- **„Non è un documento fiscale“ (ClassUnknown):** als Klassenname ein ganzer Satz. „Documento non fiscale“ wäre kürzer, ist im Italienischen aber durch „scontrino non fiscale“ belegt. Deshalb bleibt die Form.
- **„IA“ statt „AI“ (WelcomeText):** Das Glossar sagt, AI bleibt. Die deutsche Referenz übersetzt aber selbst mit „KI“, und „IA“ ist im Italienischen Standard. Ich habe es belassen; siehe offene Fragen.
- **„Backup…“ als Knopf für „Back up…“:** in italienischer Software üblich. Unverändert.
- **„copie rinominate“ für „named copies“:** passt inhaltlich, es sind die Kopien mit sprechendem Namen.

### Offene Fragen / Probleme im englischen Quelltext

1. **Glossar „AI stays as is“:** Die deutsche Referenz verwendet selbst „KI“. Das Glossar sollte klarstellen, ob die landesübliche Abkürzung (KI, IA, ИИ …) erlaubt ist.
2. **`Imported`, `Counts`, `PaymentsUnpaid`, `DraftCounts*`:** Reine Zahlen mit Partizip oder Nomen erzwingen in Sprachen mit Kongruenz Umgehungen. Echte Pluraltexte (PluralText) wären sauberer.
3. **`DraftDatedBy*`:** Ein Satzrest wird an einen zusammengesetzten Zähltext gehängt. In Sprachen mit Kongruenz passt er grammatisch nicht zum eingesetzten Satz.
4. **`ReasonUncertain`, `ReasonNotApplicableFound`, `ReasonEInvoiceNotLocated`, `ReasonLowScore` …:** Der eingesetzte Feldname hat in vielen Sprachen ein Geschlecht. Den Übersetzern sollte man sagen, dass `{0}` ein Feldname ist (z. B. als Kommentar in Texts.cs).
5. **`ExcludedNoPosition` („no position for {0}“):** Was `{0}` ist (Kategorie? EÜR-Zeile?), geht aus dem Text nicht hervor. „voce“ steht im Italienischen auch für Rechnungspositionen (line items). Im Kontext des Steuerentwurfs ist das noch verständlich.
6. **`TabAudit` / `AuditTitle`:** Im Englischen identisch, im Italienischen „Registro“ bzw. „Registro delle modifiche“. Das ist gewollt wegen der Platzverhältnisse und in Ordnung.

### Prüfskript

`check_lang.py it` → **OK**
