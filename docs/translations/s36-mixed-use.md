# S36: Texte für den betrieblichen Anteil gemischt genutzter Käufe

Datum: 2026-12-29. Sieben neue Schlüssel in allen 14 Katalogen
(`src/MusicianTax.Desktop/Localization/Languages/*.json`, Einträge in `Texts.cs`), alle mit
`check_lang.py` und `LocalizationTests` geprüft; `ClippedTextTests` legt das neue Feld (mit
Fehlermeldung und Hinweis) in jeder Sprache bei 1440×900 und 1000×640 aus. Noch nicht von einem
zweiten Agenten geprüft.

Worum es geht (D48): Ein Kauf, der auch privat genutzt wird (Laptop, Handy, Monitor), zählt im
Steuerentwurf nur mit seinem betrieblichen Anteil: Nettobetrag und Vorsteuer anteilig, unter
10 % betrieblicher Nutzung keine Vorsteuer (§ 15 Abs. 1 Satz 2 UStG), dann zählt der Anteil des
Bruttobetrags als Ausgabe. Den Anteil druckt kein Beleg; die Nutzerin oder der Nutzer trägt ihn
beim Prüfen in Prozent ein (ganze Zahl 0–100, leer = alles zählt). Belege mit Waren, die oft
auch privat genutzt werden, bekommen den Zweck „gemischt“ und den Prüfgrund `mixed_use`.

Begriffe in Klammern: „betrieblicher Anteil“ (Feld, Hinweise im Entwurf, Ausschlussgrund),
„gemischte Nutzung“ (Prüfgrund), „Vorsteuer“ (Hinweis, Warnung unter 10 %); Chinesisch und
Japanisch mit vollbreiten Klammern（…）. „Vorsteuer“ wird als Vorsteuer/input VAT übersetzt
(Glossar in CONTRIBUTING.md). Das Wort für den Zweck „gemischt“ in Anführungszeichen ist das
des Katalogs (`PurposeMixed`). Prozentzeichen wie im Format `percent` der Sprache (fr „10 %“ mit
geschütztem Leerzeichen, tr „%10“); Arabisch: `#{0}` und „10%“ in LRI…PDI (U+2066/U+2069),
Satzzeichen „،“ „؛“. Französisch: geschütztes Leerzeichen vor „:“ und „;“ und in « … ».
In den Tabellen steht ⍽ für ein geschütztes Leerzeichen (U+00A0) und ⁦ ⁩ für U+2066/U+2069.

Platzhalter: `{0}` ist die Belegnummer (in `#{0}`), `{1}` ein Prozentwert, der schon in der
Sprache formatiert ist („60 %“, „60%“, „%60“). Keine Pluralformen.

## Schlüssel

| Schlüssel | Wo | Deutsch | Englisch |
|---|---|---|---|
| `BusinessShareLabel` | Reiter „Zu prüfen“, Feld unter den Kopffeldern (nur Ausgaben): Beschriftung links neben dem Eingabefeld (150 px breit, bricht um); rechts im Feld steht „%“ | Betrieblicher Anteil | Business share (betrieblicher Anteil) |
| `BusinessShareHint` | ebenda, Hinweis unter dem Feld (klein, bricht um) | Für einen auch privat genutzten Kauf (Laptop, Handy): der Anteil der betrieblichen Nutzung in Prozent. Nur dieser Anteil von Nettobetrag und Vorsteuer zählt im Steuerentwurf; unter 10 % zählt keine Vorsteuer. Leer: alles zählt. Ein Beleg mit dem Zweck „gemischt“ braucht außerdem einen Zweck für seine Positionen. | For a purchase also used privately (a laptop, a phone): the share of business use in percent. Only this share of the net amount and the input VAT (Vorsteuer) counts in the tax draft; below 10% no input VAT counts. Empty: all of it counts. A document with the purpose “mixed” also needs a purpose for its lines. |
| `BusinessShareError` | ebenda, rote Fehlermeldung unter dem Feld, wenn keine ganze Zahl von 0 bis 100 eingegeben ist; „Bestätigen und weiter“ ist dann gesperrt | Bitte eine ganze Zahl von 0 bis 100 eingeben. | Enter a whole number from 0 to 100. |
| `ReasonMixedUse` | Reiter „Zu prüfen“, Liste der Prüfgründe oben (orange Aufzählung): Beleg mit dem Zweck „gemischt“ (vom Modell erkannt oder an Waren wie Laptop, Handy, Monitor) | Möglicherweise auch privat genutzt: betrieblichen Anteil und einen Zweck für die Positionen eingeben | Possibly used privately too (gemischte Nutzung): enter the business share and a purpose for the lines |
| `WarningBusinessShare` | Steuerentwurf, Liste „Warnungen“: der Beleg {0} (Nummer) zählt nur mit dem Anteil {1} (Prozentangabe wie „60 %“) | #{0} zählt nur mit seinem betrieblichen Anteil von {1}. | #{0} counts only with its business share (betrieblicher Anteil) of {1}. |
| `WarningBusinessShareNoInputVat` | ebenda, statt des vorigen Textes, wenn der Anteil unter 10 % liegt: keine Vorsteuer, der Anteil des Bruttobetrags zählt als Ausgabe | #{0}: betrieblicher Anteil {1}, unter 10 %: keine Vorsteuer (§ 15 Abs. 1 Satz 2 UStG); dieser Anteil des Bruttobetrags zählt als Ausgabe. | #{0}: business share (betrieblicher Anteil) {1}, below 10%: no input VAT (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); this share of the gross amount counts as the expense. |
| `ExcludedPrivateShare` | Steuerentwurf, Liste „Nicht in den Summen enthalten“, Spalte Grund: betrieblicher Anteil 0 % | kein betrieblicher Anteil: privat | no business share (betrieblicher Anteil): private |

## Übersetzungen

### `BusinessShareLabel`

| Sprache | Text |
|---|---|
| ar (Arabisch) | نسبة الاستخدام المهني (betrieblicher Anteil) |
| es (Spanisch) | Parte profesional (betrieblicher Anteil) |
| fr (Französisch) | Part professionnelle (betrieblicher Anteil) |
| hbs (Bosnisch/Kroatisch/Serbisch) | Poslovni udio (betrieblicher Anteil) |
| hi (Hindi) | व्यावसायिक हिस्सा (betrieblicher Anteil) |
| it (Italienisch) | Quota professionale (betrieblicher Anteil) |
| ja (Japanisch) | 事業使用割合（betrieblicher Anteil） |
| ko (Koreanisch) | 사업용 비율 (betrieblicher Anteil) |
| pl (Polnisch) | Udział firmowy (betrieblicher Anteil) |
| ru (Russisch) | Доля делового использования (betrieblicher Anteil) |
| tr (Türkisch) | İşletme payı (betrieblicher Anteil) |
| zh (Chinesisch) | 经营使用比例（betrieblicher Anteil） |

### `BusinessShareHint`

| Sprache | Text |
|---|---|
| ar (Arabisch) | لمشتريات تُستخدم أيضًا استخدامًا شخصيًا (حاسوب محمول، هاتف): نسبة الاستخدام المهني بالمئة. لا يُحتسب في المسودة الضريبية إلا هذا الجزء من المبلغ الصافي ومن ضريبة المدخلات (Vorsteuer)؛ وتحت ⁦10%⁩ لا تُحتسب ضريبة المدخلات. فارغ: يُحتسب المبلغ كله. ويحتاج المستند ذو الغرض «مختلط» أيضًا إلى غرض لبنوده. |
| es (Spanisch) | Para una compra que también se usa de forma privada (un portátil, un teléfono): la parte de uso profesional en porcentaje. En el borrador fiscal solo cuenta esta parte del importe neto y del IVA soportado (Vorsteuer); por debajo del 10 % no cuenta IVA soportado. Vacío: cuenta todo. Un comprobante con la finalidad «mixta» necesita además una finalidad para sus partidas. |
| fr (Französisch) | Pour un achat également utilisé à titre privé (ordinateur portable, téléphone)⍽: la part d'usage professionnel en pourcentage. Seule cette part du montant HT et de la TVA déductible (Vorsteuer) compte dans le brouillon fiscal⍽; en dessous de 10⍽%, aucune TVA déductible ne compte. Vide⍽: tout compte. Un justificatif d'objet «⍽mixte⍽» nécessite aussi un objet pour ses lignes. |
| hbs (Bosnisch/Kroatisch/Serbisch) | Za kupovinu koja se koristi i privatno (laptop, telefon): udio poslovne upotrebe u postocima. U poreznom nacrtu računa se samo taj udio neto iznosa i pretporeza (Vorsteuer); ispod 10 % pretporez se ne računa. Prazno: računa se sve. Dokument sa svrhom „mješovita“ treba i svrhu za svoje stavke. |
| hi (Hindi) | निजी उपयोग में भी आने वाली खरीद (लैपटॉप, फ़ोन) के लिए: व्यावसायिक उपयोग का हिस्सा प्रतिशत में। टैक्स ड्राफ़्ट में शुद्ध राशि और इनपुट VAT (Vorsteuer) का केवल यही हिस्सा गिना जाता है; 10% से कम होने पर इनपुट VAT नहीं गिना जाता। खाली: पूरी राशि गिनी जाती है। “मिश्रित” उद्देश्य वाले दस्तावेज़ की मदों के लिए भी उद्देश्य चाहिए। |
| it (Italienisch) | Per un acquisto usato anche privatamente (un portatile, un telefono): la quota di uso professionale in percentuale. Nella bozza fiscale conta solo questa quota dell'importo netto e dell'IVA detraibile (Vorsteuer); sotto il 10% non conta alcuna IVA detraibile. Vuoto: conta tutto. Un documento con finalità «mista» richiede anche una finalità per le sue voci. |
| ja (Japanisch) | 私用にも使う購入品（ノートパソコン、携帯電話）の場合：事業に使う割合（パーセント）。税務下書きでは税抜金額と仕入税額（Vorsteuer）のうちこの割合だけが計上され、10%未満では仕入税額は計上されません。空欄：全額を計上。用途が「混在」の書類には、明細ごとの用途も必要です。 |
| ko (Koreanisch) | 개인적으로도 사용하는 구매품(노트북, 휴대전화)의 경우: 사업용으로 사용하는 비율(퍼센트). 세금 초안에는 순액과 매입세액 (Vorsteuer) 중 이 비율만 반영되며, 10% 미만이면 매입세액은 반영되지 않습니다. 비워 두면 전액이 반영됩니다. 용도가 '혼합'인 서류는 품목별 용도도 필요합니다. |
| pl (Polnisch) | Dla zakupu używanego także prywatnie (laptop, telefon): udział wykorzystania firmowego w procentach. W projekcie rozliczenia liczy się tylko ta część kwoty netto i VAT naliczonego (Vorsteuer); poniżej 10% VAT naliczony się nie liczy. Puste: liczy się całość. Dokument z celem „mieszany” potrzebuje też celu dla swoich pozycji. |
| ru (Russisch) | Для покупки, которая используется и в личных целях (ноутбук, телефон): доля делового использования в процентах. В черновике EÜR учитывается только эта доля суммы нетто и входящего НДС (Vorsteuer); при доле ниже 10 % входящий НДС не учитывается. Пусто: учитывается всё. Документу с назначением «смешанное» нужно также назначение для позиций. |
| tr (Türkisch) | Özel olarak da kullanılan bir alım için (dizüstü bilgisayar, telefon): işletme kullanım payı, yüzde olarak. Vergi taslağında net tutarın ve indirilecek KDV'nin (Vorsteuer) yalnızca bu payı sayılır; %10'un altında indirilecek KDV sayılmaz. Boş: tamamı sayılır. Amacı “karışık” olan bir belgenin kalemleri için de bir amaç gerekir. |
| zh (Chinesisch) | 适用于也供私人使用的购置（笔记本电脑、手机）：经营使用的百分比。税务草稿中只计入净额和进项税（Vorsteuer）的这一部分；低于 10% 时不计进项税。留空：全部计入。用途为“混合”的单据还需要为其明细项指定用途。 |

### `BusinessShareError`

| Sprache | Text |
|---|---|
| ar (Arabisch) | يُرجى إدخال عدد صحيح من 0 إلى 100. |
| es (Spanisch) | Introduzca un número entero de 0 a 100. |
| fr (Französisch) | Saisissez un nombre entier de 0 à 100. |
| hbs (Bosnisch/Kroatisch/Serbisch) | Unesite cijeli broj od 0 do 100. |
| hi (Hindi) | 0 से 100 तक की कोई पूर्ण संख्या दर्ज करें। |
| it (Italienisch) | Inserisca un numero intero da 0 a 100. |
| ja (Japanisch) | 0～100の整数を入力してください。 |
| ko (Koreanisch) | 0에서 100 사이의 정수를 입력하십시오. |
| pl (Polnisch) | Proszę wpisać liczbę całkowitą od 0 do 100. |
| ru (Russisch) | Введите целое число от 0 до 100. |
| tr (Türkisch) | 0 ile 100 arasında bir tam sayı girin. |
| zh (Chinesisch) | 请输入 0 到 100 之间的整数。 |

### `ReasonMixedUse`

| Sprache | Text |
|---|---|
| ar (Arabisch) | قد يُستخدم أيضًا استخدامًا شخصيًا (gemischte Nutzung): يُرجى إدخال نسبة الاستخدام المهني وغرض للبنود |
| es (Spanisch) | Posiblemente también de uso privado (gemischte Nutzung): introduzca la parte profesional y una finalidad para las partidas |
| fr (Französisch) | Peut-être aussi utilisé à titre privé (gemischte Nutzung)⍽: saisissez la part professionnelle et un objet pour les lignes |
| hbs (Bosnisch/Kroatisch/Serbisch) | Možda se koristi i privatno (gemischte Nutzung): unesite poslovni udio i svrhu stavki |
| hi (Hindi) | शायद निजी उपयोग में भी (gemischte Nutzung): व्यावसायिक हिस्सा और मदों का उद्देश्य दर्ज करें |
| it (Italienisch) | Forse usato anche privatamente (gemischte Nutzung): inserisca la quota professionale e una finalità per le voci |
| ja (Japanisch) | 私用にも使っている可能性（gemischte Nutzung）：事業使用割合と明細の用途を入力してください |
| ko (Koreanisch) | 개인 용도로도 사용될 수 있음 (gemischte Nutzung): 사업용 비율과 품목 용도를 입력하십시오 |
| pl (Polnisch) | Możliwe także użycie prywatne (gemischte Nutzung): proszę podać udział firmowy i cel pozycji |
| ru (Russisch) | Возможно, используется и в личных целях (gemischte Nutzung): укажите долю делового использования и назначение позиций |
| tr (Türkisch) | Özel olarak da kullanılıyor olabilir (gemischte Nutzung): işletme payını ve kalemler için bir amaç girin |
| zh (Chinesisch) | 可能也供私人使用（gemischte Nutzung）：请填写经营使用比例并为明细项指定用途 |

### `WarningBusinessShare`

| Sprache | Text |
|---|---|
| ar (Arabisch) | لا يُحتسب المستند ⁦#{0}⁩ إلا بنسبة استخدامه المهني (betrieblicher Anteil): {1}. |
| es (Spanisch) | #{0} solo cuenta con su parte profesional (betrieblicher Anteil) del {1}. |
| fr (Französisch) | #{0} ne compte que pour sa part professionnelle (betrieblicher Anteil) de {1}. |
| hbs (Bosnisch/Kroatisch/Serbisch) | #{0} računa se samo s poslovnim udjelom (betrieblicher Anteil) od {1}. |
| hi (Hindi) | #{0} केवल अपने व्यावसायिक हिस्से (betrieblicher Anteil) {1} के साथ गिना जाता है। |
| it (Italienisch) | #{0} conta solo per la sua quota professionale (betrieblicher Anteil) del {1}. |
| ja (Japanisch) | #{0}は事業使用割合（betrieblicher Anteil）{1}の分だけ計上されます。 |
| ko (Koreanisch) | #{0}은(는) 사업용 비율 (betrieblicher Anteil) {1}만큼만 반영됩니다. |
| pl (Polnisch) | #{0} liczy się tylko w udziale firmowym (betrieblicher Anteil): {1}. |
| ru (Russisch) | #{0} учитывается только в доле делового использования (betrieblicher Anteil): {1}. |
| tr (Türkisch) | #{0} yalnızca işletme payıyla (betrieblicher Anteil) sayılır: {1}. |
| zh (Chinesisch) | #{0} 仅按经营使用比例（betrieblicher Anteil）{1} 计入。 |

### `WarningBusinessShareNoInputVat`

| Sprache | Text |
|---|---|
| ar (Arabisch) | المستند ⁦#{0}⁩: نسبة الاستخدام المهني (betrieblicher Anteil) {1}، أقل من ⁦10%⁩: لا تُحتسب ضريبة المدخلات (Vorsteuer, § 15 Abs. 1 Satz 2 UStG)؛ ويُحتسب هذا الجزء من المبلغ الإجمالي مصروفًا. |
| es (Spanisch) | #{0}: parte profesional (betrieblicher Anteil) del {1}, inferior al 10 %: sin IVA soportado (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); esta parte del importe bruto cuenta como gasto. |
| fr (Französisch) | #{0}⍽: part professionnelle (betrieblicher Anteil) de {1}, moins de 10⍽%⍽: pas de TVA déductible (Vorsteuer, § 15 Abs. 1 Satz 2 UStG)⍽; cette part du montant TTC compte comme dépense. |
| hbs (Bosnisch/Kroatisch/Serbisch) | #{0}: poslovni udio (betrieblicher Anteil) {1}, ispod 10 %: bez pretporeza (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); taj udio bruto iznosa računa se kao rashod. |
| hi (Hindi) | #{0}: व्यावसायिक हिस्सा (betrieblicher Anteil) {1}, 10% से कम: इनपुट VAT नहीं (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); सकल राशि का यही हिस्सा ख़र्च के रूप में गिना जाता है। |
| it (Italienisch) | #{0}: quota professionale (betrieblicher Anteil) del {1}, sotto il 10%: nessuna IVA detraibile (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); questa quota dell'importo lordo conta come spesa. |
| ja (Japanisch) | #{0}: 事業使用割合（betrieblicher Anteil）{1}、10%未満：仕入税額なし（Vorsteuer, § 15 Abs. 1 Satz 2 UStG）。税込金額のこの割合が経費として計上されます。 |
| ko (Koreanisch) | #{0}: 사업용 비율 (betrieblicher Anteil) {1}, 10% 미만: 매입세액 없음 (Vorsteuer, § 15 Abs. 1 Satz 2 UStG). 총액 중 이 비율이 비용으로 반영됩니다. |
| pl (Polnisch) | #{0}: udział firmowy (betrieblicher Anteil) {1}, poniżej 10%: bez VAT naliczonego (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); ta część kwoty brutto liczy się jako wydatek. |
| ru (Russisch) | #{0}: доля делового использования (betrieblicher Anteil) {1}, ниже 10 %: без входящего НДС (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); эта доля суммы брутто учитывается как расход. |
| tr (Türkisch) | #{0}: işletme payı (betrieblicher Anteil) {1}, %10'un altında: indirilecek KDV yok (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); brüt tutarın bu payı gider olarak sayılır. |
| zh (Chinesisch) | #{0}：经营使用比例（betrieblicher Anteil）为 {1}，低于 10%：不计进项税（Vorsteuer, § 15 Abs. 1 Satz 2 UStG）；总额的这一部分计为支出。 |

### `ExcludedPrivateShare`

| Sprache | Text |
|---|---|
| ar (Arabisch) | لا توجد نسبة استخدام مهني (betrieblicher Anteil): شخصي |
| es (Spanisch) | sin parte profesional (betrieblicher Anteil): privado |
| fr (Französisch) | aucune part professionnelle (betrieblicher Anteil)⍽: privé |
| hbs (Bosnisch/Kroatisch/Serbisch) | nema poslovnog udjela (betrieblicher Anteil): privatno |
| hi (Hindi) | कोई व्यावसायिक हिस्सा नहीं (betrieblicher Anteil): निजी |
| it (Italienisch) | nessuna quota professionale (betrieblicher Anteil): privato |
| ja (Japanisch) | 事業使用割合なし（betrieblicher Anteil）：私用 |
| ko (Koreanisch) | 사업용 비율 없음 (betrieblicher Anteil): 개인 용도 |
| pl (Polnisch) | brak udziału firmowego (betrieblicher Anteil): prywatne |
| ru (Russisch) | нет доли делового использования (betrieblicher Anteil): личное |
| tr (Türkisch) | işletme payı yok (betrieblicher Anteil): özel kullanım |
| zh (Chinesisch) | 无经营使用比例（betrieblicher Anteil）：私人 |

## Anmerkungen

- „betrieblicher Anteil“: fr *part professionnelle*, es *parte profesional*, it *quota
  professionale*, ru *доля делового использования*, pl *udział firmowy*, hbs *poslovni udio*,
  tr *işletme payı*, ar *نسبة الاستخدام المهني*, zh *经营使用比例*, ja *事業使用割合*, ko *사업용
  비율*, hi *व्यावसायिक हिस्सा*.
- „Vorsteuer“: fr *TVA déductible*, es *IVA soportado*, it *IVA detraibile*, ru *входящий НДС*,
  pl *VAT naliczony*, hbs *pretporez*, tr *indirilecek KDV*, ar *ضريبة المدخلات*, zh *进项税*,
  ja *仕入税額*, ko *매입세액*, hi *इनपुट VAT*.
- Wörter für „Steuerentwurf“, „Positionen“, „Beleg“ und „Zweck“ wie in den vorhandenen Texten
  (`LineItemsHint`, `LinePurpose`, `ExcludedMixedPurpose`).
- `ExcludedPrivateShare` vermeidet eine Prozentzahl im Text („kein betrieblicher Anteil“) und
  steht klein wie die übrigen Ausschlussgründe.
