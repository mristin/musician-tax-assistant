# S30: Prüfung der Texte für den „Profil“-Reiter

Datum: 2026-12-29. Zweite, unabhängige Prüfung der 25 neuen Schlüssel aus
[s30-profile.md](s30-profile.md) (`TabProfile` … `ActionProfileApplied`) in allen 14 Katalogen
unter `src/MusicianTax.Desktop/Localization/Languages/`.

## Geprüfte Sprachen

de, en, ar, es, fr, hbs, hi, it, ja, ko, pl, ru, tr, zh.

Geprüft wurden je Sprache: Bedeutung im Zusammenhang (Profil, Archiv, Speichern, Beleg, geprüft,
Einnahme/Ausgabe, Aussteller, Fehler/Warnungen), Übereinstimmung mit den im selben Katalog schon
verwendeten Begriffen (`ReasonNoProfile`, `FieldIssuerName`, `FieldIssuerVatId`,
`FieldIssuerTaxNumber`, `ShowReviewed`, `DraftIncludeUnreviewed`, `LineErrorsBlock`, `UndoEdits`),
Klammerbegriffe „(USt‑IdNr.)“ und „(Steuernummer)“ (mit U+2011, in zh/ja mit vollbreiten
Klammern, im Arabischen mit LRM nach „USt‑IdNr.“ wie in `FieldIssuerVatId`), Unterscheidung von
USt‑IdNr. und Steuernummer, Platzhalter, Typografie (französische geschützte Leerzeichen vor
: ; ? !, Anführungszeichen, Apostrophe wie im übrigen Katalog) und Länge.

Ergebnis: Die Begriffe sind in allen Sprachen mit dem übrigen Katalog stimmig (z. B. fr
„justificatif/vérifié/émetteur“, es „comprobante/revisado/emisor“, ru „отправитель/проверенный“,
zh „单据/已核对/开具方“, ja „書類/確認済み/発行者“). Platzhalter sind überall gleich (`{0}`), es gibt
keine Pluralformen in den neuen Schlüsseln. Französisch hat überall U+00A0 vor „:“ und „;“.

## Änderungen

### Englische Quelle und alle Übersetzungen: „tax IDs“ war mehrdeutig

`ProfileHint` und `ProfileWarningNoName` sprachen im Englischen von „tax IDs“ und wurden in fast
allen Sprachen entsprechend als „Steuer-Identifikatoren“ übersetzt. Für deutsche Nutzer liegt
damit die persönliche Steuer-Identifikationsnummer (Steuer-ID) nahe, die das Profil gerade **nicht**
enthält. Der deutsche Text nennt bereits ausdrücklich „USt‑IdNr. und Steuernummern“; die anderen
Sprachen nennen jetzt ebenfalls beide, mit denselben Wörtern wie die Kartenüberschriften
`ProfileVatIds` und `ProfileTaxNumbers` (ohne Klammern, weil die Überschriften darunter sie tragen).
Der deutsche Katalog blieb unverändert.

| Sprache | `ProfileHint` (Anfang) alt → neu | `ProfileWarningNoName` (Ende) alt → neu |
|---|---|---|
| en | „Your names, IBANs and tax IDs tell …“ → „Your names, IBANs, VAT IDs and tax numbers tell …“ | „… only by an IBAN or a tax ID.“ → „… only by an IBAN, a VAT ID or a tax number.“ |
| ar | „… وأرقام IBAN والأرقام الضريبية …“ → „… وأرقام IBAN وأرقام ضريبة القيمة المضافة والأرقام الضريبية …“ | „… من رقم IBAN أو رقم ضريبي.“ → „… من رقم IBAN أو رقم ضريبة القيمة المضافة أو الرقم الضريبي.“ |
| es | „Sus nombres, IBAN e identificadores fiscales …“ → „Sus nombres, IBAN, n.º de IVA y números fiscales …“ | „… por un IBAN o un identificador fiscal.“ → „… por un IBAN, un n.º de IVA o un número fiscal.“ |
| fr | „Vos noms, IBAN et identifiants fiscaux …“ → „Vos noms, IBAN, n° de TVA et n° fiscaux …“ | „… par un IBAN ou un identifiant fiscal.“ → „… par un IBAN, un n° de TVA ou un n° fiscal.“ |
| hbs | „Vaša imena, IBAN-ovi i porezni identifikatori …“ → „Vaša imena, IBAN-ovi, PDV ID brojevi i porezni brojevi …“ | „… po IBAN-u ili poreznom identifikatoru.“ → „… po IBAN-u, PDV ID broju ili poreznom broju.“ |
| hi | „आपके नाम, IBAN और टैक्स ID से …“ → „आपके नाम, IBAN, VAT ID और टैक्स नंबर से …“ | „… केवल IBAN या टैक्स ID से …“ → „… केवल IBAN, VAT ID या टैक्स नंबर से …“ |
| it | „I Suoi nomi, IBAN e identificativi fiscali …“ → „I Suoi nomi, IBAN, identificativi IVA e numeri fiscali …“ | „… da un IBAN o da un identificativo fiscale.“ → „… da un IBAN, un identificativo IVA o un numero fiscale.“ |
| ja | „氏名、IBAN、税務IDで …“ → „氏名、IBAN、付加価値税ID、税番号で …“ | „… IBANまたは税務IDでしか …“ → „… IBAN、付加価値税ID、税番号でしか …“ |
| ko | „이름, IBAN, 세금 식별번호로 …“ → „이름, IBAN, 부가가치세 식별번호, 세금 번호로 …“ | „… IBAN이나 세금 식별번호로만 …“ → „… IBAN, 부가가치세 식별번호 또는 세금 번호로만 …“ |
| pl | „Nazwy, numery IBAN i identyfikatory podatkowe …“ → „Nazwy, numery IBAN, numery VAT-UE i numery podatkowe …“ | „… po numerze IBAN lub identyfikatorze podatkowym.“ → „… po numerze IBAN, numerze VAT-UE lub numerze podatkowym.“ |
| ru | „Ваши имена, IBAN и налоговые номера …“ → „Ваши имена, IBAN, номера НДС и налоговые номера …“ | „… по IBAN или налоговому номеру.“ → „… по IBAN, номеру НДС или налоговому номеру.“ |
| tr | „Adlarınız, IBAN'larınız ve vergi kimlikleriniz …“ → „Adlarınız, IBAN'larınız, KDV kimlik numaralarınız ve vergi numaralarınız …“ | „… IBAN veya vergi kimliğiyle …“ → „… IBAN, KDV kimlik numarası veya vergi numarasıyla …“ |
| zh | „您的姓名、IBAN 和税务识别号 …“ → „您的姓名、IBAN、增值税识别号和税号 …“ | „… 通过 IBAN 或税务识别号 …“ → „… 通过 IBAN、增值税识别号或税号 …“ |

Der Rest beider Texte blieb gleich. Mitgeändert: die `<summary>`-Kommentare der beiden Schlüssel in
`src/MusicianTax.Desktop/Localization/Texts.cs` und der erwartete englische Warnungstext in
`tests/MusicianTax.Desktop.Tests/ProfileFlowTests.cs`.

### Französisch

| Schlüssel | alt → neu | Grund |
|---|---|---|
| `ProfileSaved` | „Profil enregistré. Justificatifs non vérifiés redécidés : {0}“ → „Profil enregistré. Justificatifs non vérifiés réévalués : {0}“ | „redécider“ ist kaum gebräuchlich; „réévaluer“ ist das übliche Wort. |
| `ActionProfileApplied` | „redécidé avec le profil“ → „réévalué avec le profil“ | dito, gleiches Wort wie in `ProfileSaved`. |

### Arabisch

| Schlüssel | alt → neu | Grund |
|---|---|---|
| `ProfileMissing` | „… أدخل بياناتك واحفظها لإنشائه.“ → „… يُرجى إدخال بياناتك وحفظها لإنشائه.“ | Höfliche Form mit „يُرجى“ statt Imperativ, wie in `LineErrorsBlock` und dem neuen `ProfileErrorsBlock`. |

## Weitere Hinweise

- Russisch übersetzt *Aussteller* als „отправитель“ und *Rechnung* als „счёт“; das folgt dem
  übrigen Katalog (`FieldIssuerName`) und wurde daher nicht geändert.
- Polnisch spricht den Nutzer unpersönlich an („użytkownika“, „Proszę …“), wie der übrige Katalog.
- Japanisch und Koreanisch sagen im Hinweis, die Datei „verlässt diesen Computer nicht“; das ist
  sinngemäß gleich zu „bleibt auf diesem Computer“.
- Arabisch: `RestoreTargetNotEmpty` (aus S28, nicht Teil dieser Prüfung) steht noch im Imperativ
  („اختر …“); bei Gelegenheit an „يُرجى اختيار …“ angleichen.
- Die Übersetzerliste [s30-profile.md](s30-profile.md) zeigt noch die alten Texte der oben
  geänderten Schlüssel; maßgeblich sind die Kataloge.
- Die englische Quelle ist sonst klar; „decided again“ in `ProfileSaved`/`ActionProfileApplied`
  ist knapp, aber im Zusammenhang verständlich.

## Prüfungen

- `check_lang.py` für alle 14 Sprachen: OK.
- `dotnet test tests/MusicianTax.Desktop.Tests` (mit `ClippedTextTests`, `LocalizationTests`,
  `ProfileFlowTests`): 25 von 25 bestanden, 0 fehlgeschlagen.
