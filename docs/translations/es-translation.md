Ich habe die spanische Übersetzung (`es`, „Español“, neutrales internationales Spanisch) fertig. Der Prüfer meldet **OK** (`check_lang.py es`). dotnet build/test habe ich wie vorgegeben nicht ausgeführt, und nichts ist committet.

**Datei:** src/MusicianTax.Desktop/Localization/Languages/es.json

**Umfang:**
- Alle Texte aus en.json sind übersetzt, mit denselben Schlüsseln in derselben Reihenfolge, UTF-8 und 2 Leerzeichen Einrückung.
- Alle Platzhalter sind erhalten, `#{0}`, `--models <carpeta>` und `mtax fx fetch` sind unverändert.
- Durchgehend Sie-Form (usted). Das „…“ an Schaltflächen, die einen Dialog öffnen, ist geblieben.
- Pluralformen: one/other.
- `language`-Block: Dezimaltrennzeichen „,“, Tausendertrennzeichen „.“, Datum `dd/MM/yyyy`, Geld `{0} €` bzw. `{0} {1}`, Prozent `{0} %`.
- Monate: ene., feb., mar., abr., may., jun., jul., ago., sept., oct., nov., dic.

**Schwierige Begriffe:**
- **archive → „archivo“**: „archivo“ heißt im Spanischen auch „Datei“. Damit es nicht verwechselt wird, habe ich „file“ nirgends mit „archivo“ übersetzt. Stattdessen: „en formato XLSX o CSV“, „Un ZIP con…“, „PDF y facturas electrónicas XML“ und „No hay vista previa de este documento“.
- **document (Beleg) → „comprobante“**: Das ist der übliche, länderneutrale Begriff für steuerliche Belege („justificante“ wäre spanienspezifisch).
- **VAT → „IVA“, VAT ID → „NIF-IVA“, tax number → „Número fiscal“, IBAN bleibt.**
- **EÜR**: Der Begriff bleibt deutsch. Beim ersten Vorkommen in WelcomeText steht die Erklärung „(cálculo de beneficios por caja)“ dabei.
- **Finanzamt**: „Finanzamt (oficina tributaria)“. „Hacienda“ wäre spanienspezifisch und würde eine fremde Behörde gleichsetzen.
- **§ 19 UStG**: „pequeño empresario, sin IVA (§ 19 UStG)“.
- **reverse charge**: „inversión del sujeto pasivo“, der Fachbegriff aus der spanischen Fassung der EU-Mehrwertsteuerrichtlinie.
- **out of scope**: „No es comprobante fiscal“ als Klasse, „No parece un comprobante fiscal“ als Grund.
- **review/reviewed**: „revisar/revisado“, „Por revisar: {0} de {1}“.
- **tax draft**: „Borrador fiscal“.
- **audit log**: „Registro“ (kurz für den Tab).
- **match**: Die Benutzeroberfläche sagt „asociar“ bzw. „Asociación“, „Volver a asociar“. Für das Reconciler-Modell steht der Buchhaltungsbegriff „modelo de conciliación“.
- **royalty statement**: „Liquidación de derechos“. **distribution statement**: „liquidación de reparto“.
- **contribution notice**: „notificación de cotizaciones“. **premium notice**: „aviso de prima“. **policy schedule**: „póliza de seguro“.
- **credit note (Gutschrift)**: „nota de crédito“, länderneutral statt des spanischen „abono/factura rectificativa“. **cancellation**: „factura de anulación“.
- **till receipt**: „tique de caja“. **line item**: „partida“. **VAT row**: „línea de IVA“. **statement line**: „línea del extracto“.
- **payment reference (Verwendungszweck)**: „Concepto del pago“.
- **mapping**: „asignación fiscal“.
- **tax adviser**: „un asesor fiscal“ (generisches Maskulinum, im Spanischen üblich; das Deutsche nennt beide Formen).

**Unklare Stellen in der englischen Quelle:**
- **ExcludedNoPosition „no position for {0}“**: Laut TaxDraftBuilder ist {0} ein Zweck-Code (`item.Purpose`) ohne Zeile im EÜR-Mapping. „position“ allein ist mehrdeutig, deshalb habe ich „ninguna línea de la EÜR para {0}“ geschrieben.
- **ReasonNotApplicableFound „{0} found where none is expected“**: {0} ist ein Feldname mit wechselndem grammatischem Geschlecht. Ich habe die Doppelpunktform „{0}: encontrado aunque no se espera“ gewählt.
- **ReasonUncertain „Uncertain {0}“**: Hier wird ein roher interner Name eingesetzt, der nicht übersetzt wird. Ich habe „Dudoso: {0}“ gewählt, wie das Deutsche „Unsicher: {0}“.
- **„named copies“**: Gemeint sind die vom Programm benannten Kopien. Übersetzt als „copias renombradas“.
