## Bericht: Japanische Übersetzung (ja)

Die Datei src/MusicianTax.Desktop/Localization/Languages/ja.json ist angelegt. Sie ist UTF-8, mit 2 Leerzeichen eingerückt und enthält alle Schlüssel in der Reihenfolge von en.json. Der Prüfer `check_lang.py ja` meldet **OK**. dotnet build/test habe ich wie vereinbart nicht ausgeführt, und ich habe nichts committet.

**Was übersetzt ist:**
- **Der Block `language`:** code `ja`, name `日本語`, Dezimaltrennzeichen `.`, Tausendertrennzeichen `,`, Datum `yyyy/MM/dd`, Monate „1月“ bis „12月“, `money_eur` `€{0}` (in japanischen Oberflächen üblich und gleich wie im Englischen), `money_other` `{0} {1}` (also „100.00 USD“), `percent` `{0}%`.
- **Alle Texte:** Sätze stehen im höflichen です/ます-Stil, Buttons und Beschriftungen knapp im Nominalstil. Das „…“ auf Dialog-Buttons ist erhalten.
- **Pluralformen:** Es gibt nur `other`. Die Zahl steht meist mit Zählwort, z. B. „書類 {0}件“, „明細 {0}行“, „銀行取引明細書 {0}通から“.

**Entscheidungen bei schwierigen Begriffen:**
- **Beleg / document → 書類:** allgemeinverständlich. Das Fachwort 証憑 wirkt für Musiker zu buchhalterisch.
- **archive → アーカイブ:** gemeint ist der Ordner. Die Tooltips erklären es ausdrücklich als フォルダー.
- **review / reviewed → 確認 / 確認済み, „To review“ → 要確認:** Das ist die übliche Formulierung in japanischer Software.
- **Tax draft → 税務下書き:** Bewusst nicht 申告書 (Steuererklärung), weil das nach Abgabe klingt.
- **Audit log → 監査ログ:** Gängiger Softwarebegriff. Die Alternative wäre 操作履歴.
- **VAT / USt → 付加価値税:** Das ist der in Japan übliche Name für die europäische Mehrwertsteuer. Das wörtliche 売上税 wäre missverständlich. In den Prüfformeln steht kurz 税抜 + 税額 ≠ 税込 (netto/Steuer/brutto), was idiomatisch ist. Für Netto-, Steuer- und Bruttosumme stehen 税抜合計 / 付加価値税合計 / 税込合計.
- **VAT ID → „VAT ID“:** Kurz und bei EU-Bezug in Japan verständlich.
- **Steuernummer → 税番号.**
- **Kleinunternehmer → 小規模事業者、付加価値税なし（§ 19 UStG）:** Die Paragraphen § 4 Nr. 12/20/21 UStG sind unverändert übernommen.
- **reverse charge → リバースチャージ:** In Japan als Fachbegriff etabliert.
- **Finanzamt → 税務署（Finanzamt）** in DraftNotForFiling, wie es das Glossar vorsieht.
- **EÜR:** bleibt deutsch, mit der Erklärung „EÜR（収支計算書）“ im Willkommenstext.
- **e-invoice → 電子請求書:** XML, PDF, OCR, ZIP usw. sind unverändert.
- **Out of scope → 税務書類ではない** („kein Steuerbeleg“).
- **Belegarten:**
  - Royalty statement → 著作権使用料明細
  - Contribution notice (z. B. KSK) → 保険料決定通知
  - Premium notice → 保険料請求書
  - Policy schedule → 保険証券
  - Distribution statement → 分配金明細
  - Official letter → 公的機関の書簡
  - Credit note → クレジットノート（Gutschrift). Das Deutsche steht in Klammern, weil das Konzept „Gutschrift“ im deutschen Recht eigene Bedeutung hat.
  - Supplier credit note → 仕入先からのクレジットノート
- **Verwendungszweck / payment reference → 振込摘要.**
- **Opening/closing balance → 期首残高 / 期末残高.**
- **Service period → 役務提供期間（開始）/（終了）.**
- **Klasse / Subtyp → 分類 / 種別; score → スコア; confidence → 信頼度; calibrated → 較正済み.**
- **Placeholder:** `--models <dir>` wurde zu `--models <フォルダー>` (erlaubt).
- **Dateinamen:** ExportFileName → „書類一覧.xlsx“, BackupFileName → „アーカイブ-バックアップ.zip“. Bitte zurück auf ASCII ändern, falls japanische Dateinamen unerwünscht sind.

**Unklare oder auffällige Quelltexte:**
- **ReasonUncertain („Uncertain {0}“):** Laut Display.cs bekommt {0} den rohen englischen Schlüssel (z. B. ein unbekannter `low_margin`-Wert), keinen übersetzten Text. Ich habe „不確か: {0}“ gewählt, damit die Satzstellung bei jedem Einsatz funktioniert.
- **ExcludedOtherYear („paid or dated in {0}“):** {0} ist eine Jahreszahl. Übersetzt als „支払日または書類の日付が{0}年“. Falls {0} einmal kein Jahr ist, würde das „年“ nicht passen.
- **ExcludedNoPosition („no position for {0}“):** {0} ist der interne Zweck (item.Purpose), vermutlich ein englischer Rohwert. Übersetzt als „{0} に対応する項目なし“.
- **PaymentsMatched:** Laut Code zählt er Verknüpfungen (Links), im Text heißt es aber „transactions“. Ich habe 取引 verwendet, wie im englischen Text.
- **PaymentsUnpaid („{0} without a payment“):** Eine Zahl ohne Nomen. Übersetzt als „支払いなし {0}件“, das braucht keinen Plural.

**Prüfergebnis:** `check_lang.py ja` → OK
