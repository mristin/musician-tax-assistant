# Review: Türkische Übersetzung (tr)

**Gesamturteil: mit Korrekturen veröffentlichungsreif**

Die Übersetzung ist vollständig, sprachlich sauber und in sich stimmig. Sie verwendet durchgehend die Sie-Form (siz) und die türkischen Sonderzeichen (ı İ ş ğ ç ö ü) korrekt. Kein Suffix hängt an einem Platzhalter: Wo nötig, stehen Doppelpunkt-Formen („Arşiv açıldı: {0}.“), Postpositionen („{0} için“) oder Suffixe an festen Wörtern („{0} yılında“). Die Apostroph-Suffixe an Abkürzungen folgen der Aussprache und sind richtig („XML'den“, „PDF'te“, „IBAN'ı“). Der `language`-Block stimmt: `%{0}` mit dem Prozentzeichen vorn, Dezimalkomma, Tausenderpunkt, `dd.MM.yyyy` und die üblichen Monatskürzel. In den Pluralformen steht nach einer Zahl der Singular, wie es im Türkischen richtig ist.

Ich habe neun Einträge geändert. Die wichtigsten Gründe: Der Begriff *beyan* löste eine falsche Assoziation mit dem türkischen Steuerrecht aus, und *kopya* stand für zwei verschiedene Dinge.

## Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| FieldPrintedVatTreatment | Basılı KDV beyanı | Belgedeki KDV ibaresi | „KDV beyanı“ bedeutet im türkischen Steuerrecht die Umsatzsteuer-Voranmeldung bzw. -erklärung. Gemeint ist aber der Vermerk zur USt auf dem Beleg. „ibare“ heißt Vermerk/Angabe. |
| ReasonVatStatement | Basılı KDV beyanı: {0} | Belgedeki KDV ibaresi: {0} | Wie oben, damit beide Schlüssel denselben Begriff verwenden. |
| VatNotStated | beyan yok | belirtilmemiş | Hier passt dasselbe Missverständnis noch schlechter: „beyan yok“ heißt „keine Erklärung abgegeben“. Gemeint ist „keine Angabe“. |
| ActionDuplicateIgnored | kopya yok sayıldı | mükerrer belge yok sayıldı | „kopya“ steht in der Übersetzung schon für die *benannten Kopien* (adlandırılmış kopyalar). Ein Duplikat ist etwas anderes; „mükerrer belge“ ist dafür der übliche Ausdruck. |
| AuditHint | … dışa aktarma ve kopya; … | … dışa aktarma ve mükerrer belge; … | Wie oben, damit der Begriff einheitlich ist. |
| Confirm | Onayla ve sonraki | Onayla ve devam et | „ve sonraki“ ist als Knopftext ungrammatisch: Ein Imperativ ist mit einem bloßen Adjektiv verbunden. Die neue Fassung ist natürlich und ungefähr so lang wie das Englische. |
| CheckVatGroupsSum | KDV satırlarının toplamı toplamları tutmuyor | KDV satırlarının toplamı genel toplamları tutmuyor | „toplamı toplamları“ war holprig und schwer zu verstehen. „genel toplamlar“ macht klar, dass die Belegsummen gemeint sind. |
| HintEntered | sizin girdiğiniz | sizin tarafınızdan girildi | Die alte Fassung war ein unvollständiges Partizip („das, was Sie eingegeben haben“). Der Text steht allein als Hinweis neben dem Feld, deshalb jetzt ein ganzer Ausdruck. |
| SubtypeTravelTicket | yol bileti | seyahat bileti | „yol bileti“ ist ungebräuchlich. „seyahat bileti“ ist der übliche Ausdruck für eine Fahrkarte oder ein Ticket. |

## Bewertung der Begriffswahl des Übersetzers

- **KDV für USt/VAT**: Einverstanden. Im Türkischen ist „KDV“ der übliche Name für die Mehrwertsteuer allgemein, auch für ausländische Systeme („Almanya'da KDV %19“). Das Glossar verlangt, „VAT“ zu übersetzen. In der Steuerentwurfstabelle steht ohnehin das deutsche „USt“. Die Gefahr einer Verwechslung mit dem türkischen KDV-Recht schätze ich als gering ein. Wo sie tatsächlich bestand, nämlich bei *beyan*, habe ich korrigiert.
- **„vergi borcu alıcıda (reverse charge)“**: Gut. Der Übersetzer hat bewusst das türkische Verfahren „sorumlu sıfatıyla KDV“ bzw. „tevkifat“ vermieden, wie es die Glossarregel verlangt. Der englische Zusatz in Klammern hilft beim Wiedererkennen.
- **„alacak dekontu“ für credit note / Gutschrift**: Vertretbar. Der Ausdruck ist im Handel gängig und vermeidet das türkische Konzept „iade faturası“ (Rücksendungsrechnung). Er gibt allerdings nicht wieder, dass eine Gutschrift im deutschen Sinn oft eine Abrechnung durch den Leistungsempfänger ist (Selbstfakturierung). Ich lasse ihn stehen, siehe offene Fragen.
- **„İşlem kaydı“ für Audit log**: Gut begründet, denn „denetim kaydı“ klänge nach Betriebsprüfung.
- **„kontrol“ (review) gegenüber „denetim“ (check)**: Eine sinnvolle Trennung, die durchgehend eingehalten ist.
- **„EÜR (gelir-gider farkı hesabı)“**: Glossarkonform und verständlich.
- **„küçük işletme (§ 19 UStG)“**, **„vergiden muaf … (§ 4 Nr. … UStG)“**, **„vergi dairesi (Finanzamt)“**: glossarkonform.

## Offene Fragen und Probleme im englischen Quelltext

1. **SubtypeContributionNotice „katkı payı bildirimi“** (Beitragsbescheid, z. B. KSK oder Krankenkasse): Den Ausdruck habe ich nicht geändert. „katkı payı“ denkt man im Türkischen eher mit Studiengebühren oder Zuzahlungen zusammen; für Sozialversicherungsbeiträge sagt man „prim“. „prim bildirimi“ ist aber schon für *premium notice* (Beitragsrechnung) vergeben. Eine Muttersprachlerin oder ein Muttersprachler mit Erfahrung im deutschen Sozialversicherungssystem könnte z. B. „prim tahakkuk bildirimi“ für den Bescheid prüfen. Dafür bräuchte die englische Quelle genauere Begriffe, etwa „contribution assessment“ gegenüber „insurance premium invoice“.
2. **SubtypeCreditNote / SubtypeCreditNoteIncoming**: Im Englischen ist nicht klar, ob „credit note“ die deutsche Gutschrift im Sinne von § 14 Abs. 2 UStG (Selbstfakturierung) meint oder eine Rechnungskorrektur. Davon hängt ab, welcher Zielbegriff in allen Sprachen der beste ist.
3. **ReasonUncertain („Uncertain {0}“)**: Laut dem Bericht des Übersetzers setzt `Display.cs` hier einen rohen internen Bezeichner ein, ohne `Display.Field`. Die Meldung erscheint dann teilweise auf Englisch. Das betrifft alle Sprachen und muss im Code behoben werden.
4. **ExcludedNoPosition („no position for {0}“)**: „position“ ist mehrdeutig (EÜR-Position oder Rechnungsposition). Die Übersetzung „EÜR satırı“ stimmt mit dem Code überein. Ein eindeutigerer englischer Text wäre z. B. „no EÜR line for {0}“.
5. **PaymentsUnpaid („{0} without a payment“)**: {0} ist eine bloße Zahl. Im Englischen fehlt das Bezugswort (Belege? Vorgänge?). Die türkische Form „ödemesiz: {0}“ funktioniert, ist aber ebenso unbestimmt.

## Checker

`check_lang.py tr` → **OK**

Geändert habe ich nur `src/MusicianTax.Desktop/Localization/Languages/tr.json`. dotnet habe ich nicht ausgeführt und nichts committet.
