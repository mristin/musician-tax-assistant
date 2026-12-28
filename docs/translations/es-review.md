# Prüfbericht: Spanische Übersetzung (`es`)

**Gesamturteil: mit Korrekturen veröffentlichungsreif.**

Die Übersetzung ist insgesamt sehr gut. Die Bedeutung stimmt mit dem Englischen und dem Deutschen überein, die Sie-Form (usted) ist durchgehend, und die Terminologie ist konsistent. Deutsche Steuerbegriffe sind nicht mit spanischen oder lateinamerikanischen Begriffen gleichgesetzt (EÜR, § 19 UStG, § 4 Nr. … UStG). Platzhalter, Pluralformen und der `language`-Block sind korrekt. Ich habe 11 Einträge korrigiert. Gründe waren Zahlkongruenz bei Platzhaltern, regionale Neutralität, eine Glossarabweichung und einige unklare oder holprige Formulierungen.

## Änderungen in `es.json`

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| Ready | Todo permanece en este ordenador: sin red, sin nube. | Todo permanece en este equipo: sin red, sin nube. | „ordenador“ wird nur in Spanien gesagt (Lateinamerika: „computadora“). „equipo“ ist das neutrale Softwarewort. |
| WelcomeTitle | Sus comprobantes, su ordenador | Sus comprobantes, en su equipo | Wie oben. Das „en“ verhindert, dass „su equipo“ als „Ihr Team“ gelesen wird. |
| WelcomeText | … nunca salen de este ordenador … | … nunca salen de este equipo … | Wie oben, damit alle Stellen einheitlich sind. |
| WelcomeWarning | … Los borradores fiscales nunca sirven para presentarlos. | … Los borradores fiscales no deben presentarse nunca. | „nunca sirven para presentarlos“ ist holprig und lässt sich auch als „taugen nicht zum Vorzeigen“ lesen. Gemeint ist „nicht zur Abgabe“. |
| Imported | {0} añadidos, {1} ya en el archivo, {2} con error. | Añadidos: {0}; ya en el archivo: {1}; con error: {2}. | Bei 1 entstand „1 añadidos“ (falsche Zahl). Der Leitfaden empfiehlt eine pluralfreie Form („Fehlgeschlagen: 3“). |
| QueueHint | Los más arriesgados primero: … | Primero los de mayor riesgo: … | „arriesgado“ heißt „wagemutig/riskant handelnd“. Für Belege mit hohem Risiko passt „de mayor riesgo“. |
| FieldIssuerVatId | NIF-IVA del emisor | N.º de IVA del emisor | „NIF-IVA“ ist ein spanienspezifischer Begriff, der an die spanische NIF erinnert. Lateinamerikanische Nutzer kennen ihn nicht. „N.º de IVA“ ist neutral und genauso kurz (Glossar: „VAT ID“). |
| ReasonNoProfile | Sin perfil de usuario: ingreso o gasto es una estimación | Sin perfil de usuario: se estima si es ingreso o gasto | Der Satz war grammatisch unvollständig (Subjekt ohne Artikel). |
| DraftNotForFiling | Solo un borrador: no lo presente ante el Finanzamt (oficina tributaria). | Solo un borrador: no lo presente ante la oficina tributaria (Finanzamt). | Laut Glossar wird „Finanzamt“ übersetzt, der deutsche Begriff darf in Klammern folgen. Die Reihenfolge war umgekehrt. |
| DraftCountsReviewed | {0}, {1} excluidos (solo comprobantes revisados) | {0}, excluidos: {1} (solo comprobantes revisados) | Bei 1 entstand „1 excluidos“. Jetzt pluralfrei. |
| DraftCountsUnreviewed | {0}, {1} excluidos (incluidos los no revisados) | {0}, excluidos: {1} (incluidos los no revisados) | Wie oben. |

## Bewertung der Begriffswahl des Übersetzers

- **archive → „archivo“**: Das ist vertretbar und sachlich richtig („archivo“ = Ablage, Archiv). Das Risiko ist die Verwechslung mit „archivo“ = Datei. Der Übersetzer hat das konsequent entschärft: „file“ wird nirgends mit „archivo“ übersetzt („Un ZIP…“, „en formato XLSX o CSV“, „vista previa de este documento“). Die Tooltips „Un archivo es una carpeta…“ erklären den Begriff. Ich habe nichts geändert. Auf dem Toolbar-Knopf „Abrir o crear archivo…“ ohne Tooltip bleibt eine leichte Mehrdeutigkeit. Eine Alternative wäre „archivo de comprobantes“, aber das ist für Knöpfe zu lang.
- **document → „comprobante“**: Gut gewählt. Der Begriff entspricht dem deutschen „Beleg“, ist in Spanien und Lateinamerika gebräuchlich und konsistent verwendet. „documentos sintéticos“ in WelcomeWarning ist richtig, weil dort keine Steuerbelege im engeren Sinn gemeint sind.
- **„inversión del sujeto pasivo“** (reverse charge): korrekt. Es ist der EU-weite Fachbegriff aus der spanischen Fassung der Mehrwertsteuerrichtlinie, kein rein nationales Konzept.
- **„pequeño empresario, sin IVA (§ 19 UStG)“**: glossarkonform. Durch den Paragraphen wird es nicht mit einer spanischen Regelung verwechselt.
- **EÜR „(cálculo de beneficios por caja)“**: treffend, die Erklärung steht nur beim ersten Vorkommen.
- **„nota de crédito“** für Gutschrift: neutral und in Ordnung.
- **„Registro“** für Audit log: kurz und konsistent mit WelcomeArchive. „Registro de auditoría“ wäre präziser, aber für den Tab lang. Ich habe es belassen.
- **„copias renombradas“** für named copies: Gemeint sind Kopien mit sprechendem Namen. „renombradas“ ist leicht ungenau, weil nichts umbenannt wird, aber verständlich. Ich habe es belassen.
- Leicht spanienlastige, aber in ganz Hispanoamerika verständliche Wörter habe ich bewusst nicht geändert: „billete de viaje“ (LatAm eher „boleto/pasaje“), „tique de caja“, „tipo“ für Steuersatz (LatAm eher „tasa“), „Concepto del pago“.

## Offene Punkte / Anmerkungen zur englischen Quelle

- **DraftDatedByPayments / DraftDatedByDocument** („{0}; fechados según …“): Das Partizip im Plural bezieht sich auf die gezählten Belege. Bei genau einem Beleg stimmt die Zahl nicht („1 comprobante contabilizado …; fechados …“). Das ist geringfügig und wurde nicht geändert. Eine pluralfreie Quelle („dates from the payments found“) würde allen Sprachen helfen.
- **ExcludedNoPosition** „no position for {0}“: {0} ist ein roher interner Zweck-Code (`item.Purpose`, TaxDraftBuilder), der nicht übersetzt wird. „position“ ist mehrdeutig. Die spanische Fassung „ninguna línea de la EÜR para {0}“ ist sinnvoll.
- **ReasonUncertain** „Uncertain {0}“: Auch hier wird ein roher interner Name eingesetzt (Display.cs). Die Doppelpunktform „Dudoso: {0}“ ist richtig.
- **ReasonNotApplicableFound**: Der Feldname hat wechselndes grammatisches Geschlecht. Die Doppelpunktform „{0}: encontrado aunque no se espera“ vermeidet Kongruenzfehler.
- `language`-Block: Dezimalkomma und Punkt als Tausendertrenner (Spanien/Euro-Raum, passend zu EUR), `dd/MM/yyyy`, RAE-Monatsabkürzungen, `{0} €`, `{0} %` mit Leerzeichen (RAE). Alles in Ordnung. In Mexiko und Teilen Mittelamerikas ist es umgekehrt (Dezimalpunkt). Für Nutzer in Deutschland ist die gewählte Konvention richtig.

## Prüfergebnis

`check_lang.py es` → **OK**

dotnet wurde nicht ausgeführt, nichts wurde committet.
