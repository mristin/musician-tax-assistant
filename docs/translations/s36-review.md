# S36: Prüfung der Texte für den betrieblichen Anteil

Datum: 2026-12-29. Zweitprüfung der sieben neuen Schlüssel (`BusinessShareLabel`,
`BusinessShareHint`, `BusinessShareError`, `ReasonMixedUse`, `WarningBusinessShare`,
`WarningBusinessShareNoInputVat`, `ExcludedPrivateShare`) aus
[s36-mixed-use.md](s36-mixed-use.md), unabhängig vom übersetzenden Agenten.

Geprüfte Sprachen: de, en, ar, es, fr, hbs, hi, it, ja, ko, pl, ru, tr, zh (alle 14).

Geprüft wurden: steuerliche Bedeutung (betrieblicher statt privater Anteil, Vorsteuer statt
Umsatzsteuer, Nettobetrag und Vorsteuer anteilig, unter 10 % keine Vorsteuer und der Anteil des
Bruttobetrags als Ausgabe, 0 % = privat), Übereinstimmung mit den Wörtern des Katalogs (Zweck
„gemischt“ = `PurposeMixed`, „privat“ = `PurposePrivate`, Steuerentwurf, Positionen, Beleg,
Netto/Brutto aus `FieldNetTotal`/`FieldGrossTotal`), deutsche Begriffe in Klammern (zh/ja
vollbreit), Platzhalter `{0}`/`{1}`, Prozentschreibweise nach dem Format `percent` der Sprache
(fr/de/es/hbs/ru „10 %“ mit Leerzeichen, tr „%10“, sonst „10%“), Arabisch (unpersönliche
Höflichkeitsform „يُرجى“, `#{0}` und „10%“ in LRI…PDI, arabisches Komma und Semikolon; `{1}`
wird von `Display.Percent` bereits als Links-nach-rechts-Einschub geliefert), geschützte
Leerzeichen im Französischen (vor „:“, „;“, „%“ und in « … »), keine englischen Reste. Deutsche
und englische Quelltexte sind klar und steuerlich richtig; Englisch wurde nicht geändert, daher
keine Änderung an `Texts.cs` oder an Testerwartungen.

## Änderungen

| Sprache | Schlüssel | Alt | Neu | Grund |
|---|---|---|---|---|
| fr | `BusinessShareHint` | … Un justificatif d'objet « mixte » nécessite aussi … | … Un justificatif dont l'objet est « mixte » nécessite aussi … | „justificatif d'objet“ ist mehrdeutig (liest sich als „Beleg über einen Gegenstand“); gemeint ist der Zweck des Belegs |
| ja | `BusinessShareHint` | …の場合：事業… / 空欄：全額… | …の場合: 事業… / 空欄: 全額… | Der Katalog verwendet durchweg „: “ (ASCII-Doppelpunkt mit Leerzeichen); die vollbreiten Doppelpunkte kamen nur in den neuen Texten vor |
| ja | `ReasonMixedUse` | …（gemischte Nutzung）：事業… | …（gemischte Nutzung）: 事業… | wie oben |
| ja | `WarningBusinessShareNoInputVat` | …10%未満：仕入税額なし… | …10%未満: 仕入税額なし… | wie oben; im selben Satz stand zuvor schon „#{0}: “ |
| ja | `ExcludedPrivateShare` | 事業使用割合なし（betrieblicher Anteil）：私用 | 事業使用割合（betrieblicher Anteil）なし: 私用 | Der deutsche Begriff gehört direkt hinter „事業使用割合“, nicht hinter die Verneinung; Doppelpunkt wie oben |
| ko | `ExcludedPrivateShare` | 사업용 비율 없음 (betrieblicher Anteil): 개인 용도 | 사업용 비율 (betrieblicher Anteil) 없음: 개인 용도 | Klammer direkt hinter den Begriff, nicht hinter „없음“ |
| hi | `ExcludedPrivateShare` | कोई व्यावसायिक हिस्सा नहीं (betrieblicher Anteil): निजी | कोई व्यावसायिक हिस्सा (betrieblicher Anteil) नहीं: निजी | Klammer direkt hinter den Begriff, nicht hinter „नहीं“ |
| tr | `ExcludedPrivateShare` | işletme payı yok (betrieblicher Anteil): özel kullanım | işletme payı (betrieblicher Anteil) yok: özel kullanım | Klammer direkt hinter den Begriff, nicht hinter „yok“ |

Ohne Änderung für richtig befunden: de, en, ar, es, hbs, it, pl, ru, zh sowie die übrigen
Schlüssel von fr, ja, ko, hi, tr.

## Anmerkungen

- Die Vorsteuer-Wörter (fr *TVA déductible*, es *IVA soportado*, it *IVA detraibile*, ru
  *входящий НДС*, pl *VAT naliczony*, hbs *pretporez*, tr *indirilecek KDV*, ar *ضريبة
  المدخلات*, zh *进项税*, ja *仕入税額*, ko *매입세액*, hi *इनपुट VAT*) sind die üblichen
  Fachwörter und unterscheiden sich klar von den Katalogwörtern für die Umsatzsteuer; der
  Katalog hatte bisher kein eigenes Wort für Vorsteuer.
- Das Wort für „privat“ in `ExcludedPrivateShare` folgt in ru, ar, zh, ja, ko, tr, hi und fr
  `PurposePrivate`. In es/it/hbs/pl ist das Geschlecht anders als bei `PurposePrivate` (dort
  auf „Zweck“ bezogen, hier auf den Kauf); das ist grammatisch richtig und wurde belassen.
- `ko` setzt vor halbbreiten Klammern teils ein Leerzeichen, teils nicht; das entspricht dem
  bestehenden Katalog und wurde nicht vereinheitlicht.
- `check_lang.py` meldet für alle 14 Sprachen „OK“; `dotnet test tests/MusicianTax.Desktop.Tests`
  (u. a. `ClippedTextTests`, `LocalizationTests`, `BusinessShareFlowTests`): 29 bestanden,
  0 fehlgeschlagen.
