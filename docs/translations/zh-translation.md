# Übersetzungsbericht zh (vereinfachtes Chinesisch)

Datei: src/MusicianTax.Desktop/Localization/Languages/zh.json; Prüfskript: OK.

## Entscheidungen
- archive → 档案库 (Ordner, nicht ZIP); document/Beleg → 单据; review → 核对 / 已核对 (审核 nur bei WarningMappingUnreviewed)
- out of scope → 非税务单据; EÜR → „EÜR（收支盈余计算表）“ beim ersten Vorkommen
- VAT → 增值税, VAT ID → 增值税识别号, tax number → 税号, IBAN bleibt
- Kleinunternehmer → „小规模经营者，不含增值税（§ 19 UStG）“ (nicht 小规模纳税人, chinesischer Rechtsbegriff)
- Finanzamt → „税务局（Finanzamt）“; Gutschrift → „贷记单（Gutschrift）“; Stornorechnung → 冲销发票
- Eingangs-/Ausgangsrechnung → 进项发票 / 销项发票; reverse charge → „反向征收（Reverse Charge）“
- Royalty statement → 版税结算单; distribution statement → 分配结算单; Audit log → 操作日志
- Tax draft → 税务草稿; tax mapping → 税务映射; reconciler → 对账模型; Verwendungszweck → 付款用途; statement line → 流水
- Dateinamen: 单据.xlsx, 档案库备份.zip
- Datum yyyy/MM/dd, Monate 1月…12月, Geld €{0}, money_other {1} {0}, Prozent {0}%

## Fragwürdige englische Quellen
1. PaymentsMatched zählt im Code Verknüpfungen (Belege), nicht „transactions“.
2. PaymentsUnpaid: wer gezählt wird, nur aus dem Kontext.
3. MatchPartial: 分期付款 gewählt; bei Teilzahlungen ohne Ratenplan wäre 部分付款 genauer.
4. ReasonUncertain: Feldname kommt ohne Übersetzung herein (kann englisch erscheinen).
5. ExcludedOtherYear: {0} als Jahreszahl angenommen.
