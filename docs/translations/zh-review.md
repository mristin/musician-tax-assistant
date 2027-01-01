# Prüfbericht zh (vereinfachtes Chinesisch)

Geprüfte Datei: `src/MusicianTax.Desktop/Localization/Languages/zh.json`, alle Einträge mit en.json und de.json verglichen. Wo der Kontext nötig war, habe ich im Code nachgesehen (PaymentsViewModel, TaxDraftViewModel, Display.cs, PaymentsView.axaml).

## Gesamturteil

**Mit Korrekturen veröffentlichungsreif.** Die Übersetzung ist durchgehend korrekt, im Stil gängiger Software aus Festlandchina gehalten, verwendet die Höflichkeitsform 您 und eine einheitliche Terminologie. Die deutschen Steuerbegriffe sind sauber von chinesischen Rechtsbegriffen getrennt: 小规模经营者 statt 小规模纳税人, 冲销发票 statt 红字发票, EÜR/Finanzamt/§-Angaben bleiben deutsch. Das Glossar wird eingehalten. Ich habe sechs Einträge korrigiert: einen sachlichen Fehler, zwei missverständliche Formulierungen und drei sprachliche Unebenheiten.

Die Begriffswahl des Übersetzers halte ich für tragfähig: 档案库 (Archiv), 单据 (Beleg), 核对/已核对 (vom Nutzer geprüft), 审核 nur für die Prüfung durch eine Fachperson, 非税务单据, 增值税/增值税识别号/税号, 进项发票/销项发票, 反向征收（Reverse Charge）, 税务局（Finanzamt）.

Den `language`-Block (yyyy/MM/dd, 1月…12月, €{0}, {1} {0}, {0}%, „.“ als Dezimal- und „,“ als Tausendertrennzeichen) halte ich für korrekt und in Festlandchina üblich.

## Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| MatchPartial | 分期付款 | 部分付款 | 分期付款 bedeutet Ratenzahlung nach Plan. Gemeint sind Teilzahlungen (MatchKind.Partial), also 部分付款. Diese Frage hatte der Übersetzer selbst offen gelassen. |
| VatSmallBusinessNoVat | 小规模经营者，不含增值税（§ 19 UStG） | 小规模经营者，不收增值税（§ 19 UStG） | 不含增值税 heißt im Chinesischen „Preis ohne/zuzüglich USt“ (netto) und wird damit leicht falsch verstanden. Gemeint ist, dass keine USt berechnet wird. |
| CheckVatStatement | 单据注明不含增值税，却收取了增值税 | 收取了增值税，但单据注明不收增值税 | Gleiche Mehrdeutigkeit von 不含增值税. Die neue Fassung folgt auch der Reihenfolge des Originals („USt berechnet, obwohl …“). |
| HintIllegible | 有打印但无法辨认 | 已印出但无法辨认 | 有打印 ist kein idiomatisches Chinesisch. |
| ExcludedOtherYear | 付款或日期在 {0} 年 | 付款日期或单据日期在 {0} 年 | Die alte Fassung war holprig und unklar („Zahlung oder Datum in …“). Laut Code ist {0} die Jahreszahl. |
| AuditHint | 每次添加、更正、导出和重复项，最新的在前。原件从不更改。 | 记录每次添加、更正、导出及重复项，最新的在前。原件绝不会被更改。 | Im ersten Satz fehlte das Verb. 每次…重复项 war grammatisch schief. |

## Offene Fragen und Probleme in der englischen Quelle

1. **PaymentsMatched**: Gezählt werden laut Code Zuordnungen (`links`), also Belege mit gefundener Zahlung. Die englische Quelle spricht dagegen von „transactions“, die deutsche von „Vorgänge“. Der chinesische Text 笔交易 folgt der Quelle. Wird die Quelle präzisiert (etwa „documents matched to payments“), sollte zh nachziehen, z. B. zu „{0} 份单据已匹配到付款“.
2. **PaymentsUnpaid** („{0} without a payment“) ist ein schlichter Text ohne Pluralform, und das Gezählte geht nur aus dem Kontext hervor. zh verwendet 份 und meint damit Belege, das passt zum Code. Eine eindeutigere Quelle wäre trotzdem besser.
3. **ReasonUncertain** („Uncertain {0}“): {0} ist ein unübersetzter interner Feldname, der in allen Sprachen englisch erscheinen kann. Das sollte im Code gelöst werden.
4. **DraftNotForFiling**: Den Halbgeviertstrich „–“ habe ich gemäß Übersetzerleitfaden beibehalten. In chinesischer Typografie wäre „——“ oder ein Komma üblich. Das ist eine Geschmacksfrage, ich habe nichts geändert.
5. Nur als Hinweis, nicht geändert: FieldGrossTotal 总额合计 ist verständlich, weil 净额合计 und die Prüfregel „净额 + 增值税 ≠ 总额“ den Sinn klarstellen. 含税总额 wäre noch eindeutiger. SubtypeTravelTicket 车船票 schließt Flugtickets streng genommen nicht ein, für Fahrkarten ist der Begriff aber üblich.

## Ergebnis des Prüfskripts

`check_lang.py zh` → **OK**
