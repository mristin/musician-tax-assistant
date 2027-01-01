## Review: Französische Übersetzung (fr)

**Gesamturteil: mit Korrekturen veröffentlichungsreif**

Geprüft: alle 245 Texte und der `language`-Block in `src/MusicianTax.Desktop/Localization/Languages/fr.json`, verglichen mit en.json und de.json. Die Übersetzung ist sachlich genau, durchgehend in der *vous*-Form geschrieben und klingt nach französischer Software. Die Terminologie ist einheitlich: justificatif, vérifier, rapprochement, brouillon fiscal, HT/TTC/TVA. Das Glossar wird eingehalten: EÜR, § 19 UStG, § 4 Nr. … UStG, Musician Tax Assistant, OCR/PDF/XML usw. bleiben unverändert, und Finanzamt steht in Klammern hinter „centre des impôts“. Die Typografie stimmt: Vor `:` und `;` steht überall ein geschütztes Leerzeichen (U+00A0), als Tausendertrennzeichen dient U+202F, und `{0} €` sowie `{0} %` haben ein geschütztes Leerzeichen. Die Pluralformen `one`/`other` sind gesetzt (one gilt im Französischen für 0 und 1). Platzhalter, `#{0}` und `--models <dossier>` sind korrekt. Der `language`-Block ist vollständig: `dd/MM/yyyy`, Monatsabkürzungen und Trennzeichen entsprechen fr-FR.

### Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| SubtypeCreditNote | avoir | autofacture (Gutschrift) | **Fachlicher Fehler.** Der Subtyp `credit_note` steht für die Gutschrift nach § 14 Abs. 2 UStG: Der Leistungsempfänger rechnet ab (UNTDID 389 = *self-billed invoice*, Richtung Einnahme, Titel „Gutschrift (Abrechnung)“ / „Self-billing statement“ in Realization.cs). Ein französisches „avoir“ ist dagegen eine Rechnungskorrektur bzw. Minderung. Das wäre genau die Verwechslung mit einem fremden Konzept, die das Glossar verbietet, und es kollidiert mit „avoir d'un fournisseur“ (SubtypeCreditNoteIncoming), das dort korrekt ist. |
| TabAudit | Journal | Historique | In einer Buchhaltungs- und Steuer-App liest man „Journal“ als *journal comptable* (Buchungsjournal). Gemeint ist das Änderungsprotokoll, und „Historique“ ist dafür der übliche, eindeutige Begriff. Es ist kurz genug für den Tab. |
| AuditTitle | Journal | Historique | Wie bei TabAudit, und damit einheitlich. |
| WelcomeArchive | … chaque modification est consignée dans un journal. | … chaque modification est consignée dans l'historique. | Verweist jetzt einheitlich auf den Tab „Historique“. |
| Confirm | Confirmer et suivant | Confirmer et continuer | „Verb + et + Adjektiv“ ist im Französischen ungrammatisch. Die Bedeutung (bestätigen und zum nächsten Beleg weitergehen) bleibt erhalten, und der Text ist kurz genug für den Button. |
| EditHint | … Confirmer l'enregistre, marque le justificatif comme vérifié et apprend sa mise en page. | … La confirmation l'enregistre, marque le justificatif comme vérifié et mémorise sa mise en page. | Ein Infinitiv als Subjekt mit Objektpronomen („Confirmer l'enregistre“) ist holprig und schwer lesbar. „apprend sa mise en page“ ist mehrdeutig (*apprendre* heißt auch „beibringen“). „mémorise“ ist eindeutig. |
| DraftDatedByPayments | {0} ; datés selon les paiements trouvés. | {0} ; datation selon les paiements trouvés. | `{0}` ist ein ganzer Zählsatz („1 justificatif pris en compte, 0 écarté(s) (…)“). Das Partizip „datés“ hatte keinen eindeutigen Bezug und stand bei einem einzelnen Beleg im falschen Numerus. Das Nomen kommt ohne Kongruenz aus. |
| DraftDatedByDocument | {0} ; datés selon la date du justificatif. | {0} ; datation selon la date du justificatif. | Wie bei DraftDatedByPayments. |

### Bewertung der Begriffsentscheidungen der Übersetzung (fr-translation.md)

- **„justificatif“ für document/Beleg:** richtig. Es entspricht dem Glossarbeispiel und ist im französischen Rechnungswesen der genaue Begriff für Beleg. Für Verträge und Briefe ist es etwas eng, aber das deutsche „Beleg“ hat dieselbe Unschärfe.
- **HT/TTC/TVA:** angemessen. Das sind Rechnungsbegriffe, kein französisches Rechtsinstitut. Sie sind kurz und eindeutig und werden einheitlich verwendet, auch in den Prüfregeln („HT + TVA ≠ TTC“).
- **„avoir“ für die Gutschrift:** Die Übersetzung hat das Problem selbst erkannt, aber die falsche Variante gewählt. Korrigiert, siehe Tabelle. Bei SubtypeCreditNoteIncoming (Lieferantengutschrift = Korrekturbeleg) ist „avoir“ dagegen richtig.
- **„autoliquidation“ für reverse charge:** richtig. Es ist der amtliche französische Begriff der MwSt-Systemrichtlinie für denselben EU-Mechanismus (§ 13b UStG) und kein rein französisches Sonderkonzept.
- **„petite entreprise, sans TVA (§ 19 UStG)“:** richtig. „franchise en base“ wurde zu Recht vermieden.
- **„rapprochement“ für matching:** treffend (rapprochement bancaire).
- **„EÜR (état des recettes et dépenses)“:** gute neutrale Erklärung, ohne Gleichsetzung mit der französischen 2035.
- **„centre des impôts (Finanzamt)“:** in Ordnung. Heute sagt man in Frankreich eher „service des impôts“, aber „centre des impôts“ wird allgemein verstanden.
- **„Journal“ für audit log:** missverständlich, korrigiert.
- **„Relevé de droits d'auteur“ für royalty statement:** Das lasse ich stehen, notiere aber eine Unschärfe. Für ausübende Musiker kommen auch Leistungsschutzrechte (GVL = *droits voisins*) und Label-Royalties vor, die keine *droits d'auteur* sind. „Relevé de droits“ wäre weiter gefasst. Das ist Geschmackssache und kein Fehler, deshalb unverändert.

### Offene Punkte / Hinweise zur englischen Quelle

1. **SubtypeCreditNote „credit note“:** Das Englische ist mehrdeutig. Gemeint ist ein self-billing statement (Gutschrift im Sinne des UStG), nicht eine Rechnungskorrektur. Im Englischen wäre „self-billing statement“ eindeutiger, und andere Sprachen dürften in dieselbe Falle tappen (vgl. „avoir“). Es lohnt sich, das in allen Sprachdateien zu prüfen.
2. **ReasonUncertain „Uncertain {0}“:** `{0}` ist ein roher interner Bezeichner (Display.cs, `low_margin`-Zweig, nur für andere Köpfe als class/subtype/purpose). Er wird nicht übersetzt. Die französische Form „Incertain : {0}“ ist die sicherste.
3. **Imported / DraftCountsReviewed / DraftCountsUnreviewed:** Die Zahlen sind keine Plural-Objekte, deshalb stehen dort „ajouté(s)“ und „écarté(s)“. Das ist akzeptabel. Schöner wären Plural-Objekte oder ein Format mit Doppelpunkt in der Quelle.
4. **PaymentsUnpaid „{0} without a payment“:** Eine nackte Zahl ohne Substantiv in der Aufzählung ist auch im Englischen knapp. Die Übersetzung „{0} sans paiement“ ist in Ordnung.

### Checker

`check_lang.py fr` → **OK** (nach den Änderungen). Geändert habe ich nur fr.json. dotnet habe ich nicht ausgeführt, und nichts ist committet.
