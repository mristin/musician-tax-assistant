## Bericht: Koreanische Übersetzung (ko)

Die Datei `src/MusicianTax.Desktop/Localization/Languages/ko.json` ist fertig. Alle Schlüssel aus en.json stehen in derselben Reihenfolge darin und sind übersetzt. **Prüfergebnis:** `check_lang.py ko` meldet **OK**. dotnet habe ich nicht ausgeführt, nichts committet und nur ko.json bearbeitet.

### Block `language`
- name „한국어“
- Dezimaltrennzeichen „.“, Tausendertrennzeichen „,“
- Datum „yyyy. MM. dd.“ (übliche koreanische Schreibweise), 12 Monate „1월“ … „12월“
- money_eur „€{0}“, money_other „{0} {1}“ (z. B. „100 USD“), percent „{0}%“
- Pluralformen: überall nur „other“, als Zählwort-Konstruktion („서류 {0}건“, „품목 {0}개“)

### Stil
- Ich habe den förmlichen 합니다/하십시오-Stil gewählt, nicht 해요체. Windows, macOS und Programme aus Behörden- und Finanzumfeld verwenden ihn auf Koreanisch für Meldungen und Aufforderungen („저장했습니다“, „확인하십시오“). Für ein Steuerprogramm passt das.
- Beschriftungen sind knappe Nomen. Statusmeldungen enden auf „…하는 중…“.
- Das „…“ auf Schaltflächen, die einen Dialog öffnen, ist erhalten.

### Begriffe mit schwieriger Übersetzung
| Begriff | Koreanisch | Begründung |
|---|---|---|
| archive | 보관함 | „아카이브“ verbindet man auf Koreanisch oft mit Archivdateien (ZIP). 보관함 („Ablage, Aufbewahrungsort“) passt laut Glossar zum Ordner. |
| document | 서류 | Neutraler Begriff für Belege und Unterlagen. |
| invoice | 청구서 | „세금계산서“ ist ein koreanisches Rechtsinstitut und würde eine falsche Gleichsetzung erzeugen; daher habe ich es vermieden. Eingangs- und Ausgangsrechnung sind 매입/매출 청구서. |
| e-invoice | 전자 인보이스 | Nicht „전자세금계산서“, das ist ein koreanisches System. XRechnung und ZUGFeRD bleiben unübersetzt. |
| EÜR | EÜR(현금주의 이익 계산서) | Bleibt Deutsch, mit einer kurzen Erklärung im Begrüßungstext („Gewinnrechnung nach Zuflussprinzip“). |
| VAT / VAT ID / tax number | 부가가치세 / 부가가치세 번호 / 세금 번호 | Jeweils der Standardbegriff. |
| Kleinunternehmer | 소규모 사업자 (§ 19 UStG) | Die Gesetzesangabe bleibt erhalten, ebenso § 4 Nr. 12/20/21 UStG. |
| reverse charge | 역과세 (Reverse Charge) | Bewusst nicht „대리납부“, ein koreanisches Rechtsinstitut. Der englische Begriff steht zur Klarheit in Klammern. |
| tax office | 세무서(Finanzamt) | In DraftNotForFiling, gemäß Glossar. |
| out of scope | 세무 서류 아님 | Wörtlich „kein Steuerdokument“, gemäß Glossar. |
| review / reviewed | 검토 / 검토 완료 | |
| bank statement | 은행 거래내역서 | Der Subtyp account statement ist 계좌 거래내역서. |
| royalty statement | 저작권료 정산서 | |
| distribution statement | 분배금 정산서 | Ausschüttung, z. B. von der GEMA. |
| contribution notice | 분담금 고지서 | Beitragsbescheid, z. B. von der KSK. |
| premium notice | 보험료 고지서 | |
| policy schedule | 보험 증권 | |
| credit note | 크레딧 노트 | |
| cancellation | 취소 청구서 | Stornorechnung. |
| audit log | 감사 로그 | Üblicher Softwarebegriff. |
| calibrated | 보정됨 | |
| confidence / score | 신뢰도 / 점수 | |
| Official letter | 관공서 서신 | Schreiben einer Behörde. |
| Payment reference | 이체 메모 | Verwendungszweck. |
| tax draft | 세금 초안 | |

`--models <dir>` habe ich als `--models <폴더>` übersetzt (`<dir>` darf laut Leitfaden übersetzt werden). Auch die Dateinamen sind lokalisiert: „서류목록.xlsx“ und „보관함-백업.zip“.

### Mehrdeutige oder auffällige Ausgangstexte
- **ReasonUncertain** („Uncertain {0}“): {0} ist ein freies Argument. Ich habe „불확실: {0}“ gewählt, das passt für jeden eingesetzten Wert.
- **ReasonNotApplicableFound** („{0} found where none is expected“): umformuliert zu „{0}: 있어서는 안 되는 값이 발견됨“.
- **ExcludedOtherYear** („paid or dated in {0}“): Ich gehe davon aus, dass {0} eine Jahreszahl ist, und schreibe „{0}년“. Sollte dort ein anderer Wert stehen, wäre das „년“ falsch.
- **ClassChanged** („Document {0} is now: {1}“): wörtlich übersetzt klingt das holprig. Ich habe frei formuliert: „서류 {0}의 분류: {1}.“
- **TabReview** („To review: {0} of {1}“): auf Koreanisch kompakt als „{0}/{1}“ wiedergegeben.
- Wirklich falsche englische Texte habe ich keine gefunden.
