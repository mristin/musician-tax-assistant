# Review: Koreanische Übersetzung (ko)

**Gesamturteil: mit Korrekturen veröffentlichungsreif.**

Ich habe alle Einträge mit en.json und de.json verglichen und den Kontext der Platzhalter im Code nachgesehen. Geprüft habe ich Bedeutung, Steuerbegriffe, Terminologie, Register, Abstände, Partikel nach Platzhaltern, den Block `language` und das Glossar. Die Übersetzung ist insgesamt sauber, idiomatisch und einheitlich im förmlichen 합니다체/하십시오체. Deutsche Steuerbegriffe werden konsequent nicht mit koreanischen Rechtsinstituten gleichgesetzt: kein 세금계산서, kein 간이과세자, kein 대리납부. Ich habe nur sieben Stellen geändert: zwei Mehrdeutigkeiten, eine missverständliche Wortwahl, zwei holprige Konstruktionen und zwei Begriffe, die präziser sein sollten.

## Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| SubtypeCancellation | 취소 청구서 | 청구 취소서 | „취소 청구서“ lässt sich als „Rechnung über eine Absage“ lesen, also eine Ausfallhonorar-Rechnung. Gerade bei Musikern ist das eine reale Verwechslung. „청구 취소서“ heißt eindeutig „Stornierung der Rechnung“. |
| EditHint | … (비워 두면 = 서류에 없음) … | … (빈칸 = 서류에 없음) … | „비워 두면 =“ mischt einen Nebensatz mit dem Gleichheitszeichen und ist grammatisch schief. „빈칸 = …“ entspricht dem Original „empty = …“. |
| PaymentsNoPaymentHint | 미결제, 현금 또는 다른 계좌로 결제, 또는 거래내역서가 없습니다. | 미결제이거나, 현금 또는 다른 계좌로 결제되었거나, 거래내역서가 없습니다. | In der Aufzählung waren Nomen und ein Satzende vermischt, das war ungrammatisch. Jetzt steht eine parallele „-거나“-Reihe. |
| DraftDatedByPayments | {0}. 확인된 결제일 기준. | {0}. 찾은 결제일 기준. | „확인“ ist in der App der feste Begriff für „bestätigen“ (Confirm). „확인된 결제“ klang deshalb nach „vom Nutzer bestätigten Zahlungen“; gemeint ist „gefundene Zahlungen“. |
| DraftDateByPayments | 확인된 결제일 기준 | 찾은 결제일 기준 | Wie oben; das Kontrollkästchen bleibt damit einheitlich mit der Statuszeile. |
| FieldIssuerVatId | 발행자 부가가치세 번호 | 발행자 부가가치세 식별번호 | USt-IdNr. bzw. VAT ID heißt auf Koreanisch üblicherweise „부가가치세 식별번호“. „부가가치세 번호“ grenzt sich zu schwach von der Steuernummer (세금 번호) ab. |
| ExcludedNoPosition | {0}에 해당하는 항목 없음 | {0}에 해당하는 EÜR 항목 없음 | {0} ist ein Zweck (Purpose), gemeint ist die fehlende EÜR-Position. „항목“ steht in der Datei auch für Rechnungs- und Kontoauszugszeilen (품목, 거래 항목). Mit „EÜR“ ist der Text eindeutig. |

## Bewertung der Begriffswahl im Übersetzerbericht

- **합니다체/하십시오체**: richtig. Das ist das Register koreanischer Betriebssysteme sowie von Finanz- und Behördensoftware, und es wird durchgehend eingehalten. Statusmeldungen „…하는 중…“ und Beschriftungen als Nomen sind korrekt.
- **보관함 für archive**: gut. Das Wort ist geläufig (z. B. E-Mail-Archiv) und vermeidet die ZIP-Assoziation von „아카이브“. Das entspricht dem Glossar.
- **청구서 für invoice**: angemessen. Das koreanische Rechtsinstitut 세금계산서 wird richtig vermieden. 매입/매출 청구서 für Eingangs- und Ausgangsrechnung ist fachlich korrekt.
- **전자 인보이스 für e-invoice**: Neben 청구서 ist das formal uneinheitlich. „전자 청구서“ bezeichnet auf Koreanisch aber eher elektronische Verbrauchsrechnungen (Strom, Telefon). Für EU-E-Rechnungen ist „전자 인보이스“ gebräuchlich. Ich lasse es deshalb bewusst so; jeder koreanische Leser versteht 인보이스 = 청구서.
- **소규모 사업자 (§ 19 UStG)**, **면세 … (§ 4 Nr. … UStG)**, **역과세 (Reverse Charge)**, **세무서(Finanzamt)**, **EÜR(현금주의 이익 계산서)**: entsprechen dem Glossar und sind fachlich richtig. 면세 (steuerfrei) ist korrekt von 영세율 (Nullsatz) abgegrenzt.
- **분담금 고지서** (Beitragsbescheid, z. B. KSK): vertretbar. Möglich wäre auch „보험료 부과 고지서“. Das ist Geschmackssache, deshalb unverändert.
- **크레딧 노트** (Gutschrift): im Handelsverkehr üblich; unverändert.
- **감사 로그** (Audit log): üblicher Softwarebegriff; unverändert.

## Weitere Prüfpunkte

- **Partikel nach Platzhaltern**: korrekt gelöst, mit „을(를)“, „(으)로“, „와(과)“ oder Partikeln, die nicht vom Wert abhängen („에“, „의“). Bei ExcludedOtherYear ist {0} laut TaxDraftBuilder.cs:126 tatsächlich eine Jahreszahl, „{0}년“ ist also richtig. PaymentsUnpaid bekommt eine reine Zahl, Counts eine fertige DocumentCount-Form. Beides passt zu den Zählwörtern (건/개).
- **Pluralformen**: nur „other“, mit Zählwort-Konstruktion. Korrekt.
- **Block `language`**: Datum „yyyy. MM. dd.“, Trennzeichen „.“/„,“, „€{0}“, „{0}%“ und die Monate „1월…12월“ entsprechen der koreanischen Konvention (CLDR ko).
- **Abstand vor Klammern**: Vor Klammern steht teils ein Leerzeichen („…없습니다 (models/reconciler)“), teils keins („…발생했습니다({0})“). Das ist uneinheitlich, aber beides ist im Koreanischen verbreitet und kein Fehler. Ich habe es nicht vereinheitlicht, um keine unnötigen Änderungen zu erzeugen.
- **Geschmacksfragen ohne Änderung**: ReasonNotApplicableFound („있어서는 안 되는 값“) ist etwas stärker als „where none is expected“, aber sinngemäß korrekt. SummaryBestGuess („최선의 추정“) ist verständlich.

## Offene Fragen / Ausgangstext

- **ReasonUncertain** („Uncertain {0}“): Das freie Argument verhindert eine natürliche Satzstellung. „불확실: {0}“ ist die richtige Lösung.
- **ClassChanged** („Document {0} is now: {1}.“) und **TabReview**: Die Übersetzung ist frei, aber korrekt.
- Im englischen Ausgangstext habe ich keine Fehler gefunden.

## Prüfergebnis

`check_lang.py ko` → **OK**. Geändert habe ich nur `src/MusicianTax.Desktop/Localization/Languages/ko.json`. dotnet habe ich nicht ausgeführt und nichts committet.
