**Bericht: Türkische Übersetzung (tr)**

Die Datei ist fertig: src/MusicianTax.Desktop/Localization/Languages/tr.json
Der Checker `check_lang.py tr` gibt **OK** aus. Die Schlüssel stehen in derselben Reihenfolge wie in en.json; das habe ich per Skript geprüft. dotnet habe ich nicht ausgeführt und nichts committet. Geändert habe ich nur tr.json.

**Was übersetzt ist**
- Alle Texte aus en.json, in der Sie-Form (siz). Die „…“ an Knöpfen, die einen Dialog öffnen, sind geblieben, ebenso die Zeichen `–`, `·`, `≠`, `×`, `#{0}` und `--models <klasör>`.
- `language`-Block:
  - Name „Türkçe“
  - Zahlen: Dezimaltrennzeichen „,“, Tausendertrennzeichen „.“
  - Datum „dd.MM.yyyy“
  - Monate: Oca, Şub, Mar, Nis, May, Haz, Tem, Ağu, Eyl, Eki, Kas, Ara
  - Beträge: „{0} €“ bzw. „{0} {1}“
  - Prozent: „%{0}“
- Pluralformen: `one` und `other` sind jeweils gleich, weil im Türkischen nach Zahlwörtern der Singular steht („{0} belge“). Einzige Ausnahme ist `PaymentsMatched`: „bir ödemeyle“ / „ödemelerle“.

**Vokalharmonie**
An keinem Platzhalter hängt ein Suffix. Wo nötig, habe ich auf Doppelpunkt-Formen umgestellt:
- „Arşiv açıldı: {0}.“
- „Belge listesi dışa aktarıldı: {0}.“
- „Taslak kaydedildi: {0}.“
- „Yedek yazıldı: {0} …“
- „ödemesiz: {0}“
- „dahil edilmeyen: {1}“

Wo ein Suffix nötig ist, sitzt es an einem festen Wort:
- Postpositionen ohne Suffix: „{0} için“, „#{0} ile“
- Suffix am Nomen: „{0} yılında“, „{0} banka hesap özetinden“
- Apostroph an festen Abkürzungen: „XML'den“, „PDF'te“

**Begriffe und Gründe**
- Beleg/document → **belge**; archive → **arşiv** (Ordner, kein ZIP).
- review/reviewed → **kontrol edilecek / kontrol edildi**. Das ist der übliche, verständliche Ausdruck für „vom Nutzer geprüft und bestätigt“. Für automatische Prüfungen (checks) nehme ich **denetim**, damit beides nicht verwechselt wird.
- Tax draft → **vergi taslağı**.
- EÜR → bleibt Deutsch; beim ersten Vorkommen im Willkommenstext steht „EÜR (gelir-gider farkı hesabı)“ = „Rechnung des Einnahmenüberschusses“.
- VAT/USt → **KDV**: Das ist die gängige türkische Abkürzung für Umsatzsteuer und jedem Leser vertraut. Das Glossar verlangt, „VAT“ zu übersetzen.
- VAT ID → **KDV kimlik no.**; tax number → **vergi numarası**; IBAN bleibt (mit Apostroph: „IBAN'ı“).
- Kleinunternehmer → **küçük işletme, KDV yok (§ 19 UStG)**. Die Paragraphen § 4 Nr. 12/20/21 UStG sind unverändert, mit **vergiden muaf …** (steuerfrei).
- Reverse charge → **vergi borcu alıcıda (reverse charge)** („Steuerschuld beim Empfänger“). Das türkische Fachwort „sorumlu sıfatıyla KDV“ beschreibt ein anderes, türkisches Verfahren; deshalb habe ich es nicht verwendet (Glossarregel: kein fremdes Konzept gleichsetzen).
- Finanzamt → **vergi dairesi (Finanzamt)** in `DraftNotForFiling`.
- Out of scope → **Vergi belgesi değil** („kein Steuerbeleg“), wie im Glossar vorgegeben.
- Audit log → **İşlem kaydı** („Vorgangsprotokoll“). „Denetim kaydı“ klänge nach behördlicher Betriebsprüfung.
- Bank statement → **banka hesap özeti**; statement line → **hesap özeti satırı**.
- Royalty statement → **telif ücreti dökümü**; distribution statement → **dağıtım dökümü**.
- Line item → **kalem**; credit note → **alacak dekontu**; cancellation → **iptal faturası**.
- Till receipt → **kasa fişi**; receipt → **makbuz**.
- Contribution notice → **katkı payı bildirimi**; premium notice → **prim bildirimi**; policy schedule → **sigorta poliçesi**.
- Official letter → **Resmî yazı**.
- Payment reference (Verwendungszweck) → **ödeme açıklaması**.
- Score → **puan**; confidence → **güven**; calibrated → **kalibre edilmiş**.
- Dateinamen in ASCII: „belgeler.xlsx“, „arsiv-yedegi.zip“.

**Unklare oder auffällige Quelltexte**
- `ExcludedNoPosition` („no position for {0}“): Im Code (TaxDraftBuilder.cs:147) ist das die EÜR-Position für einen Zweck, keine Rechnungsposition. Übersetzt als „{0} için EÜR satırı yok“ („keine EÜR-Zeile für {0}“). Im Englischen ist „position“ mehrdeutig.
- `ReasonUncertain` („Uncertain {0}“): {0} ist ein roher interner Bezeichner, keine übersetzte Feldbezeichnung (Display.cs:262, `arg` wird ohne `Display.Field` eingesetzt). Darum „Belirsiz: {0}“. Der Text könnte auf Englisch erscheinen.
- `PaymentsPaidBy` („Paid by (bank statement)“) ist knapp formuliert; übersetzt als „Ödeme (hesap özeti)“.
- `HintAmbiguous`/`ReasonAmbiguous`: übersetzt als „birden çok okuma“ („mehrere Lesarten“), wie im Deutschen, statt wörtlich „mehrdeutig“.
