# S29: Neue Texte für „Positionen bearbeiten“

Datum: 2026-12-29. 23 neue Schlüssel in allen 14 Katalogen
(`src/MusicianTax.Desktop/Localization/Languages/*.json`), alle mit `check_lang.py` und
`LocalizationTests` geprüft; `ClippedTextTests` legt den neuen Abschnitt „Rechnungspositionen“
der Prüfseite (mit Warnungen, einem Fehler und den geöffneten Auswahllisten einer Position)
in jeder Sprache bei 1440×900 und 1000×640 aus. Noch nicht von einem zweiten Agenten geprüft.

Klammerbegriff: nur `LineItemsTitle` trägt „(Rechnungspositionen)“ (nicht im deutschen Katalog);
`WarningLineNoPosition` nennt die EÜR-Zeile (wie `ExcludedNoPosition`, nicht eine Rechnungsposition).
Platzhalter: Positionsnummer (`{0}` in `LineNumber`, `LineWarningProduct`, `LineWarningNoTotal`),
Beträge in der Schreibweise der Oberflächensprache, Feldname (`{0}` in `LineErrorInvalid`, daher
„Bezeichnung: {0}“-Form) und der getippte Text (`{1}`), eine Belegnummer (`#{0}`) und ein Zweck
(`{1}` in `WarningLineNoPosition`, Text aus `Purpose…`).
Zum Prüfen bitte vor allem: dieselben Wörter wie im übrigen Katalog für *Position* (`TablesLineItems`),
*Beleg*, *Zweck*, *Netto/Brutto* und *Steuerentwurf*; Länge der Feldbeschriftungen (halbe Breite
der 400 px breiten Spalte, sie dürfen umbrechen).

## Schlüssel (Bedeutung auf Deutsch)

| Schlüssel | Wo | Deutsch |
|---|---|---|
| `LineItemsTitle` | Prüfseite, Abschnittsüberschrift | Rechnungspositionen |
| `LineItemsHint` | Prüfseite, Hinweis | Positionen ändern, hinzufügen oder löschen; Bestätigen speichert sie mit den übrigen Korrekturen. Ein Zweck je Position teilt den Beleg im Steuerentwurf auf. |
| `LineItemsNone` | Prüfseite, wenn keine Positionen gelesen wurden | Es wurden keine Positionen gelesen. |
| `LineAdd` | Schaltfläche | Position hinzufügen |
| `LineDelete` | Schaltfläche je Position | Löschen |
| `LineNumber` | Kopf einer Positionskarte | Position {0} |
| `LineDescription` | Feldbeschriftung | Beschreibung |
| `LineQuantity` | Feldbeschriftung (halbe Breite) | Menge |
| `LineUnitPrice` | Feldbeschriftung (halbe Breite) | Einzelpreis |
| `LineVatRate` | Feldbeschriftung (halbe Breite) | USt-Satz |
| `LineTotal` | Feldbeschriftung (halbe Breite) | Positionsbetrag |
| `LinePurpose` | Feldbeschriftung | Zweck |
| `LinePurposeDocument` | Auswahl „Zweck“ (erster Eintrag) | Wie der Beleg |
| `LineVatNone` | Auswahl „USt-Satz“ (kein Satz gedruckt, z. B. steuerfrei) | keiner |
| `LineWarningProduct` | Warnung | Position {0}: Menge × Einzelpreis = {1}, der Positionsbetrag ist aber {2}. |
| `LineWarningSum` | Warnung | Die Positionen ergeben {0}; der Nettobetrag ist {1}, der Bruttobetrag {2}. |
| `LineWarningVat` | Warnung | Netto + USt der Positionen ergeben nicht den Bruttobetrag: Die Positionen tragen {0} USt, der Beleg {1}. |
| `LineWarningNoTotal` | Warnung | Position {0}: kein Positionsbetrag. |
| `LineErrorInvalid` | Fehler in einer Positionskarte | {0}: kein gültiger Wert: {1} |
| `LineErrorNoTotal` | Fehler in einer Positionskarte | Eine Position braucht einen Positionsbetrag. |
| `LineErrorsBlock` | Fehler unter den Karten (Bestätigen gesperrt) | Korrigieren Sie die markierten Positionen, bevor Sie bestätigen. |
| `WarningLinesMismatch` | Steuerentwurf, Warnung | Die korrigierten Positionen von #{0} ergeben nicht seine Summen; der Beleg wurde im Verhältnis der Positionen aufgeteilt. |
| `WarningLineNoPosition` | Steuerentwurf, Warnung | #{0}: Positionen ausgelassen, keine EÜR-Zeile für diesen Zweck: {1} |

## Englisch (Quelle) (`en`)

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Line items (Rechnungspositionen) |
| `LineItemsHint` | Edit, add or delete lines; confirming saves them with the other corrections. A purpose per line splits the document in the tax draft. |
| `LineItemsNone` | No line items were read. |
| `LineAdd` | Add line |
| `LineDelete` | Delete |
| `LineNumber` | Line {0} |
| `LineDescription` | Description |
| `LineQuantity` | Quantity |
| `LineUnitPrice` | Unit price |
| `LineVatRate` | VAT rate |
| `LineTotal` | Line total |
| `LinePurpose` | Purpose |
| `LinePurposeDocument` | As the document |
| `LineVatNone` | none |
| `LineWarningProduct` | Line {0}: quantity × unit price = {1}, but the line total is {2}. |
| `LineWarningSum` | The lines add up to {0}; the net total is {1}, the gross total {2}. |
| `LineWarningVat` | Net + VAT of the lines do not give the gross total: the lines carry {0} VAT, the document {1}. |
| `LineWarningNoTotal` | Line {0}: no line total. |
| `LineErrorInvalid` | {0}: not a valid value: {1} |
| `LineErrorNoTotal` | A line needs a line total. |
| `LineErrorsBlock` | Correct the marked lines before confirming. |
| `WarningLinesMismatch` | The corrected line items of #{0} do not add up to its totals; it was split in proportion to them. |
| `WarningLineNoPosition` | #{0}: lines left out, no EÜR line for this purpose: {1} |

## Französisch (`fr`)

*lignes d'article* wie `TablesLineItems`, *justificatif* wie `DocumentCount`, *objet* = Zweck, *brouillon fiscal* wie `TabTaxDraft`, HT/TTC wie `FieldNetTotal`/`FieldGrossTotal`; geschütztes Leerzeichen vor `:` `;`.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Lignes d'article (Rechnungspositionen) |
| `LineItemsHint` | Modifiez, ajoutez ou supprimez des lignes ; la confirmation les enregistre avec les autres corrections. Un objet par ligne répartit le justificatif dans le brouillon fiscal. |
| `LineItemsNone` | Aucune ligne d'article n'a été lue. |
| `LineAdd` | Ajouter une ligne |
| `LineDelete` | Supprimer |
| `LineNumber` | Ligne {0} |
| `LineDescription` | Description |
| `LineQuantity` | Quantité |
| `LineUnitPrice` | Prix unitaire |
| `LineVatRate` | Taux de TVA |
| `LineTotal` | Montant de la ligne |
| `LinePurpose` | Objet |
| `LinePurposeDocument` | Comme le justificatif |
| `LineVatNone` | aucun |
| `LineWarningProduct` | Ligne {0} : quantité × prix unitaire = {1}, mais le montant de la ligne est {2}. |
| `LineWarningSum` | Les lignes totalisent {0} ; le total HT est {1}, le total TTC {2}. |
| `LineWarningVat` | HT + TVA des lignes ne donnent pas le total TTC : les lignes portent {0} de TVA, le justificatif {1}. |
| `LineWarningNoTotal` | Ligne {0} : aucun montant de ligne. |
| `LineErrorInvalid` | {0} : valeur non valide : {1} |
| `LineErrorNoTotal` | Une ligne doit avoir un montant. |
| `LineErrorsBlock` | Corrigez les lignes signalées avant de confirmer. |
| `WarningLinesMismatch` | Les lignes corrigées de #{0} ne correspondent pas à ses totaux ; il a été réparti au prorata des lignes. |
| `WarningLineNoPosition` | #{0} : lignes omises, aucune ligne de l'EÜR pour cet objet : {1} |

## Italienisch (`it`)

*voci* wie `TablesLineItems`, *finalità* = Zweck, *bozza fiscale* wie `TabTaxDraft`; Anrede *Lei*.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Voci della fattura (Rechnungspositionen) |
| `LineItemsHint` | Modifichi, aggiunga o elimini voci; la conferma le salva con le altre correzioni. Una finalità per voce suddivide il documento nella bozza fiscale. |
| `LineItemsNone` | Non è stata letta nessuna voce. |
| `LineAdd` | Aggiungi voce |
| `LineDelete` | Elimina |
| `LineNumber` | Voce {0} |
| `LineDescription` | Descrizione |
| `LineQuantity` | Quantità |
| `LineUnitPrice` | Prezzo unitario |
| `LineVatRate` | Aliquota IVA |
| `LineTotal` | Importo della voce |
| `LinePurpose` | Finalità |
| `LinePurposeDocument` | Come il documento |
| `LineVatNone` | nessuna |
| `LineWarningProduct` | Voce {0}: quantità × prezzo unitario = {1}, ma l'importo della voce è {2}. |
| `LineWarningSum` | Le voci danno in totale {0}; il totale netto è {1}, il totale lordo {2}. |
| `LineWarningVat` | Netto + IVA delle voci non danno il totale lordo: le voci portano {0} di IVA, il documento {1}. |
| `LineWarningNoTotal` | Voce {0}: nessun importo. |
| `LineErrorInvalid` | {0}: valore non valido: {1} |
| `LineErrorNoTotal` | Una voce richiede un importo. |
| `LineErrorsBlock` | Corregga le voci segnalate prima di confermare. |
| `WarningLinesMismatch` | Le voci corrette di #{0} non corrispondono ai suoi totali; è stato suddiviso in proporzione alle voci. |
| `WarningLineNoPosition` | #{0}: voci escluse, nessuna riga dell'EÜR per questa finalità: {1} |

## Spanisch (`es`)

*partidas* wie `TablesLineItems`, *comprobante* wie `DocumentCount`, *finalidad* = Zweck, *importe neto/bruto* wie die Summenfelder.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Partidas (Rechnungspositionen) |
| `LineItemsHint` | Edite, añada o elimine partidas; al confirmar se guardan con las demás correcciones. Una finalidad por partida divide el comprobante en el borrador fiscal. |
| `LineItemsNone` | No se ha leído ninguna partida. |
| `LineAdd` | Añadir partida |
| `LineDelete` | Eliminar |
| `LineNumber` | Partida {0} |
| `LineDescription` | Descripción |
| `LineQuantity` | Cantidad |
| `LineUnitPrice` | Precio unitario |
| `LineVatRate` | Tipo de IVA |
| `LineTotal` | Importe de la partida |
| `LinePurpose` | Finalidad |
| `LinePurposeDocument` | Como el comprobante |
| `LineVatNone` | ninguno |
| `LineWarningProduct` | Partida {0}: cantidad × precio unitario = {1}, pero el importe de la partida es {2}. |
| `LineWarningSum` | Las partidas suman {0}; el importe neto es {1} y el importe bruto {2}. |
| `LineWarningVat` | Neto + IVA de las partidas no dan el importe bruto: las partidas llevan {0} de IVA, el comprobante {1}. |
| `LineWarningNoTotal` | Partida {0}: sin importe. |
| `LineErrorInvalid` | {0}: valor no válido: {1} |
| `LineErrorNoTotal` | Una partida necesita un importe. |
| `LineErrorsBlock` | Corrija las partidas marcadas antes de confirmar. |
| `WarningLinesMismatch` | Las partidas corregidas de #{0} no cuadran con sus importes totales; se ha dividido en proporción a ellas. |
| `WarningLineNoPosition` | #{0}: partidas excluidas, ninguna línea de la EÜR para esta finalidad: {1} |

## Russisch (`ru`)

*позиции* für Positionen, *назначение* = Zweck, *черновик EÜR* wie `TabTaxDraft`; Anrede *вы*.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Позиции счёта (Rechnungspositionen) |
| `LineItemsHint` | Измените, добавьте или удалите позиции; подтверждение сохраняет их вместе с другими исправлениями. Назначение для каждой позиции разделяет документ в черновике EÜR. |
| `LineItemsNone` | Позиции не распознаны. |
| `LineAdd` | Добавить позицию |
| `LineDelete` | Удалить |
| `LineNumber` | Позиция {0} |
| `LineDescription` | Описание |
| `LineQuantity` | Количество |
| `LineUnitPrice` | Цена за единицу |
| `LineVatRate` | Ставка НДС |
| `LineTotal` | Сумма позиции |
| `LinePurpose` | Назначение |
| `LinePurposeDocument` | Как у документа |
| `LineVatNone` | нет |
| `LineWarningProduct` | Позиция {0}: количество × цена = {1}, но сумма позиции — {2}. |
| `LineWarningSum` | Сумма позиций: {0}; итог нетто: {1}, итог брутто: {2}. |
| `LineWarningVat` | Нетто + НДС позиций не дают итог брутто: НДС позиций — {0}, НДС документа — {1}. |
| `LineWarningNoTotal` | Позиция {0}: нет суммы. |
| `LineErrorInvalid` | {0}: недопустимое значение: {1} |
| `LineErrorNoTotal` | У позиции должна быть сумма. |
| `LineErrorsBlock` | Исправьте отмеченные позиции перед подтверждением. |
| `WarningLinesMismatch` | Исправленные позиции документа #{0} не сходятся с его итогами; он разделён пропорционально позициям. |
| `WarningLineNoPosition` | #{0}: позиции не учтены, нет строки EÜR для этого назначения: {1} |

## Polnisch (`pl`)

*pozycje*, *cel* = Zweck, *projekt rozliczenia* wie `TabTaxDraft`, *zatwierdzenie* wie `Confirm`.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Pozycje faktury (Rechnungspositionen) |
| `LineItemsHint` | Proszę zmienić, dodać lub usunąć pozycje; zatwierdzenie zapisuje je razem z innymi poprawkami. Cel dla każdej pozycji dzieli dokument w projekcie rozliczenia. |
| `LineItemsNone` | Nie odczytano żadnych pozycji. |
| `LineAdd` | Dodaj pozycję |
| `LineDelete` | Usuń |
| `LineNumber` | Pozycja {0} |
| `LineDescription` | Opis |
| `LineQuantity` | Ilość |
| `LineUnitPrice` | Cena jednostkowa |
| `LineVatRate` | Stawka VAT |
| `LineTotal` | Kwota pozycji |
| `LinePurpose` | Cel |
| `LinePurposeDocument` | Jak dokument |
| `LineVatNone` | brak |
| `LineWarningProduct` | Pozycja {0}: ilość × cena jednostkowa = {1}, ale kwota pozycji to {2}. |
| `LineWarningSum` | Suma pozycji: {0}; suma netto: {1}, suma brutto: {2}. |
| `LineWarningVat` | Netto + VAT pozycji nie dają sumy brutto: VAT pozycji: {0}, VAT dokumentu: {1}. |
| `LineWarningNoTotal` | Pozycja {0}: brak kwoty. |
| `LineErrorInvalid` | {0}: nieprawidłowa wartość: {1} |
| `LineErrorNoTotal` | Pozycja musi mieć kwotę. |
| `LineErrorsBlock` | Proszę poprawić zaznaczone pozycje przed zatwierdzeniem. |
| `WarningLinesMismatch` | Poprawione pozycje dokumentu #{0} nie zgadzają się z jego sumami; podzielono go proporcjonalnie do pozycji. |
| `WarningLineNoPosition` | #{0}: pominięto pozycje, brak wiersza EÜR dla tego celu: {1} |

## Chinesisch (`zh`)

*明细项* wie `TablesLineItems`, *单据* wie `DocumentCount`, *用途* = Zweck; Klammern in voller Breite.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | 明细项（Rechnungspositionen） |
| `LineItemsHint` | 可修改、添加或删除明细项；确认时会与其他更正一起保存。为每个明细项指定用途后，税务草稿会按明细项拆分该单据。 |
| `LineItemsNone` | 未读取到明细项。 |
| `LineAdd` | 添加明细项 |
| `LineDelete` | 删除 |
| `LineNumber` | 明细项 {0} |
| `LineDescription` | 描述 |
| `LineQuantity` | 数量 |
| `LineUnitPrice` | 单价 |
| `LineVatRate` | 增值税税率 |
| `LineTotal` | 明细金额 |
| `LinePurpose` | 用途 |
| `LinePurposeDocument` | 与单据相同 |
| `LineVatNone` | 无 |
| `LineWarningProduct` | 明细项 {0}：数量 × 单价 = {1}，但明细金额为 {2}。 |
| `LineWarningSum` | 各明细项合计 {0}；净额合计为 {1}，总额合计为 {2}。 |
| `LineWarningVat` | 各明细项的净额 + 增值税不等于总额合计：明细项增值税为 {0}，单据为 {1}。 |
| `LineWarningNoTotal` | 明细项 {0}：没有明细金额。 |
| `LineErrorInvalid` | {0}：无效的值：{1} |
| `LineErrorNoTotal` | 每个明细项都需要明细金额。 |
| `LineErrorsBlock` | 请先更正标出的明细项，再确认。 |
| `WarningLinesMismatch` | #{0} 更正后的明细项与其合计不符；已按各明细项的比例拆分。 |
| `WarningLineNoPosition` | #{0}：已略去部分明细项，此用途没有对应的 EÜR 栏目：{1} |

## Japanisch (`ja`)

*明細* wie `TablesLineItems`, *書類* wie `DocumentCount`, 税抜/税込 wie die Summenfelder; Klammern in voller Breite.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | 請求明細（Rechnungspositionen） |
| `LineItemsHint` | 明細の編集・追加・削除ができます。確定すると他の訂正と一緒に保存されます。明細ごとに用途を指定すると、税務下書きで書類が分割されます。 |
| `LineItemsNone` | 明細は読み取られませんでした。 |
| `LineAdd` | 明細を追加 |
| `LineDelete` | 削除 |
| `LineNumber` | 明細 {0} |
| `LineDescription` | 内容 |
| `LineQuantity` | 数量 |
| `LineUnitPrice` | 単価 |
| `LineVatRate` | 付加価値税率 |
| `LineTotal` | 明細金額 |
| `LinePurpose` | 用途 |
| `LinePurposeDocument` | 書類と同じ |
| `LineVatNone` | なし |
| `LineWarningProduct` | 明細 {0}：数量 × 単価 = {1} ですが、明細金額は {2} です。 |
| `LineWarningSum` | 明細の合計は {0} です。税抜合計は {1}、税込合計は {2} です。 |
| `LineWarningVat` | 明細の税抜額 + 付加価値税が税込合計になりません：明細の付加価値税は {0}、書類は {1} です。 |
| `LineWarningNoTotal` | 明細 {0}：明細金額がありません。 |
| `LineErrorInvalid` | {0}：無効な値：{1} |
| `LineErrorNoTotal` | 明細には明細金額が必要です。 |
| `LineErrorsBlock` | 確定する前に、印の付いた明細を訂正してください。 |
| `WarningLinesMismatch` | #{0} の訂正済み明細が合計と一致しません。明細の比率で分割しました。 |
| `WarningLineNoPosition` | #{0}：一部の明細を除外しました。この用途に対応するEÜRの項目なし：{1} |

## Koreanisch (`ko`)

*품목* wie `TablesLineItems`, *서류* wie `DocumentCount`, 부가가치세 wie `FieldVatTotal`.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | 품목(Rechnungspositionen) |
| `LineItemsHint` | 품목을 수정, 추가 또는 삭제하세요. 확인하면 다른 수정 사항과 함께 저장됩니다. 품목마다 용도를 지정하면 세금 초안에서 서류가 나뉩니다. |
| `LineItemsNone` | 읽힌 품목이 없습니다. |
| `LineAdd` | 품목 추가 |
| `LineDelete` | 삭제 |
| `LineNumber` | 품목 {0} |
| `LineDescription` | 설명 |
| `LineQuantity` | 수량 |
| `LineUnitPrice` | 단가 |
| `LineVatRate` | 부가가치세율 |
| `LineTotal` | 품목 금액 |
| `LinePurpose` | 용도 |
| `LinePurposeDocument` | 서류와 같음 |
| `LineVatNone` | 없음 |
| `LineWarningProduct` | 품목 {0}: 수량 × 단가 = {1}이지만 품목 금액은 {2}입니다. |
| `LineWarningSum` | 품목 합계: {0}, 순액 합계: {1}, 총액: {2}. |
| `LineWarningVat` | 품목의 순액 + 부가가치세가 총액과 맞지 않습니다: 품목 부가가치세 {0}, 서류 {1}. |
| `LineWarningNoTotal` | 품목 {0}: 품목 금액 없음. |
| `LineErrorInvalid` | {0}: 올바르지 않은 값: {1} |
| `LineErrorNoTotal` | 품목에는 품목 금액이 필요합니다. |
| `LineErrorsBlock` | 확인하기 전에 표시된 품목을 수정하세요. |
| `WarningLinesMismatch` | #{0}의 수정된 품목이 합계와 맞지 않아 품목 비율로 나누었습니다. |
| `WarningLineNoPosition` | #{0}: 일부 품목 제외, 이 용도에 해당하는 EÜR 항목 없음: {1} |

## Hindi (`hi`)

*मद* wie `TablesLineItems`, *उद्देश्य* = Zweck, *टैक्स ड्राफ़्ट* wie `TabTaxDraft`.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | बिल की मदें (Rechnungspositionen) |
| `LineItemsHint` | मदें बदलें, जोड़ें या हटाएँ; पुष्टि करने पर वे बाकी सुधारों के साथ सहेजी जाती हैं। हर मद का उद्देश्य देने पर टैक्स ड्राफ़्ट में दस्तावेज़ बँट जाता है। |
| `LineItemsNone` | कोई मद नहीं पढ़ी गई। |
| `LineAdd` | मद जोड़ें |
| `LineDelete` | हटाएँ |
| `LineNumber` | मद {0} |
| `LineDescription` | विवरण |
| `LineQuantity` | मात्रा |
| `LineUnitPrice` | इकाई मूल्य |
| `LineVatRate` | VAT दर |
| `LineTotal` | मद राशि |
| `LinePurpose` | उद्देश्य |
| `LinePurposeDocument` | दस्तावेज़ जैसा |
| `LineVatNone` | कोई नहीं |
| `LineWarningProduct` | मद {0}: मात्रा × इकाई मूल्य = {1}, पर मद राशि {2} है। |
| `LineWarningSum` | मदों का योग: {0}; कुल शुद्ध राशि: {1}, कुल सकल राशि: {2}। |
| `LineWarningVat` | मदों का शुद्ध + VAT कुल सकल राशि नहीं बनता: मदों पर VAT {0}, दस्तावेज़ पर {1}। |
| `LineWarningNoTotal` | मद {0}: कोई मद राशि नहीं। |
| `LineErrorInvalid` | {0}: अमान्य मान: {1} |
| `LineErrorNoTotal` | हर मद में मद राशि होनी चाहिए। |
| `LineErrorsBlock` | पुष्टि करने से पहले चिह्नित मदें ठीक करें। |
| `WarningLinesMismatch` | #{0} की सुधारी गई मदें उसके कुल से मेल नहीं खातीं; उसे मदों के अनुपात में बाँटा गया। |
| `WarningLineNoPosition` | #{0}: कुछ मदें छोड़ी गईं, इस उद्देश्य के लिए कोई EÜR पंक्ति नहीं: {1} |

## Türkisch (`tr`)

*kalem* wie `TablesLineItems`, *amaç* = Zweck, *vergi taslağı* wie `TabTaxDraft`.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Fatura kalemleri (Rechnungspositionen) |
| `LineItemsHint` | Kalemleri düzenleyin, ekleyin veya silin; onaylamak bunları diğer düzeltmelerle birlikte kaydeder. Her kaleme bir amaç vermek, vergi taslağında belgeyi böler. |
| `LineItemsNone` | Hiç kalem okunmadı. |
| `LineAdd` | Kalem ekle |
| `LineDelete` | Sil |
| `LineNumber` | Kalem {0} |
| `LineDescription` | Açıklama |
| `LineQuantity` | Miktar |
| `LineUnitPrice` | Birim fiyat |
| `LineVatRate` | KDV oranı |
| `LineTotal` | Kalem tutarı |
| `LinePurpose` | Amaç |
| `LinePurposeDocument` | Belgedeki gibi |
| `LineVatNone` | yok |
| `LineWarningProduct` | Kalem {0}: miktar × birim fiyat = {1}, ancak kalem tutarı {2}. |
| `LineWarningSum` | Kalemlerin toplamı: {0}; net toplam: {1}, brüt toplam: {2}. |
| `LineWarningVat` | Kalemlerin net + KDV tutarı brüt toplamı vermiyor: kalemlerin KDV’si {0}, belgenin {1}. |
| `LineWarningNoTotal` | Kalem {0}: kalem tutarı yok. |
| `LineErrorInvalid` | {0}: geçersiz değer: {1} |
| `LineErrorNoTotal` | Bir kalemin tutarı olmalı. |
| `LineErrorsBlock` | Onaylamadan önce işaretli kalemleri düzeltin. |
| `WarningLinesMismatch` | #{0} belgesinin düzeltilmiş kalemleri toplamlarını tutmuyor; belge kalemlerin oranında bölündü. |
| `WarningLineNoPosition` | #{0}: bazı kalemler dışarıda bırakıldı, bu amaç için EÜR satırı yok: {1} |

## Bosnisch/Kroatisch/Serbisch (`hbs`)

*stavka*, *svrha* = Zweck, *porezni nacrt* wie `TabTaxDraft`, *pozicija EÜR-a* wie `ExcludedNoPosition`.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | Stavke računa (Rechnungspositionen) |
| `LineItemsHint` | Izmijenite, dodajte ili obrišite stavke; potvrda ih sprema zajedno s ostalim ispravkama. Svrha po stavci dijeli dokument u poreznom nacrtu. |
| `LineItemsNone` | Nije pročitana nijedna stavka. |
| `LineAdd` | Dodaj stavku |
| `LineDelete` | Obriši |
| `LineNumber` | Stavka {0} |
| `LineDescription` | Opis |
| `LineQuantity` | Količina |
| `LineUnitPrice` | Jedinična cijena |
| `LineVatRate` | Stopa PDV-a |
| `LineTotal` | Iznos stavke |
| `LinePurpose` | Svrha |
| `LinePurposeDocument` | Kao dokument |
| `LineVatNone` | nema |
| `LineWarningProduct` | Stavka {0}: količina × jedinična cijena = {1}, ali iznos stavke je {2}. |
| `LineWarningSum` | Zbroj stavki: {0}; neto iznos: {1}, bruto iznos: {2}. |
| `LineWarningVat` | Neto + PDV stavki ne daju bruto iznos: PDV stavki: {0}, PDV dokumenta: {1}. |
| `LineWarningNoTotal` | Stavka {0}: nema iznosa. |
| `LineErrorInvalid` | {0}: nevažeća vrijednost: {1} |
| `LineErrorNoTotal` | Stavka mora imati iznos. |
| `LineErrorsBlock` | Prije potvrde ispravite označene stavke. |
| `WarningLinesMismatch` | Ispravljene stavke dokumenta #{0} ne odgovaraju njegovim zbrojevima; podijeljen je razmjerno stavkama. |
| `WarningLineNoPosition` | #{0}: stavke izostavljene, nema pozicije EÜR-a za ovu svrhu: {1} |

## Arabisch (`ar`)

*بند* wie `TablesLineItems`, *الغرض* = Zweck; `#{0}` als LTR-Isolat (`\u2066#{0}\u2069` in der Datei); die Werte in den Karten bleiben links nach rechts.

| Schlüssel | Text |
|---|---|
| `LineItemsTitle` | بنود الفاتورة (Rechnungspositionen) |
| `LineItemsHint` | عدّل البنود أو أضفها أو احذفها؛ ويحفظها التأكيد مع التصحيحات الأخرى. وتحديد غرض لكل بند يقسّم المستند في المسودة الضريبية. |
| `LineItemsNone` | لم تُقرأ أي بنود. |
| `LineAdd` | إضافة بند |
| `LineDelete` | حذف |
| `LineNumber` | البند {0} |
| `LineDescription` | الوصف |
| `LineQuantity` | الكمية |
| `LineUnitPrice` | سعر الوحدة |
| `LineVatRate` | نسبة ضريبة القيمة المضافة |
| `LineTotal` | مبلغ البند |
| `LinePurpose` | الغرض |
| `LinePurposeDocument` | كما في المستند |
| `LineVatNone` | لا شيء |
| `LineWarningProduct` | البند {0}: الكمية × سعر الوحدة = {1}، لكن مبلغ البند {2}. |
| `LineWarningSum` | مجموع البنود: {0}؛ المبلغ الصافي: {1}، المبلغ الإجمالي: {2}. |
| `LineWarningVat` | الصافي + الضريبة في البنود لا يساويان المبلغ الإجمالي: ضريبة البنود {0}، وضريبة المستند {1}. |
| `LineWarningNoTotal` | البند {0}: لا يوجد مبلغ للبند. |
| `LineErrorInvalid` | {0}: قيمة غير صالحة: {1} |
| `LineErrorNoTotal` | يحتاج كل بند إلى مبلغ. |
| `LineErrorsBlock` | صحّح البنود المميَّزة قبل التأكيد. |
| `WarningLinesMismatch` | البنود المصحَّحة للمستند #{0} لا تطابق إجمالياته؛ لذا قُسّم بنسبة البنود. |
| `WarningLineNoPosition` | المستند #{0}: حُذفت بنود، لا يوجد سطر في EÜR لهذا الغرض: {1} |
