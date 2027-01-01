# Review: Bosnisch/Kroatisch/Serbisch (`hbs`)

**Gesamturteil: mit Korrekturen veröffentlichungsreif**

Ich habe die Übersetzung zuerst selbst geprüft, Eintrag für Eintrag gegen en.json und de.json. Erst danach habe ich den Bericht des Übersetzers gelesen. Für den Kontext habe ich die Views, die ViewModels und die Screenshots angesehen.

Die Übersetzung ist sehr sorgfältig:
- Die Bedeutung stimmt durchgehend.
- Die deutschen Steuerbegriffe sind nicht mit Begriffen aus dem kroatischen, bosnischen oder serbischen Steuerrecht vermischt. EÜR, Finanzamt, § 19 UStG und § 4 Nr. … UStG bleiben deutsch.
- Die Lautung ist durchgehend ijekavisch. Ich habe keine ekavische Form gefunden.
- Die Diakritika sind korrekt.
- Die Anrede ist konsequent „Vi“, in direkter Anrede großgeschrieben.

Die Pluralformen habe ich mit 1, 2, 5, 11, 12, 21, 22 und 25 gegen die Regel in `PluralText.cs` durchgespielt (one: n%10=1 außer 11; few: 2–4 außer 12–14; other). Alle Formen stimmen, auch die Kongruenz der Partizipien:
- „21 dokument uračunat / 22 dokumenta uračunata / 25 dokumenata uračunato“
- „transakcija uparena / transakcije uparene / transakcija upareno“

Die Präposition mit Paukal stimmt ebenfalls („iz 2 bankovna izvoda“, „iz 5 bankovnih izvoda“).

## Änderungen

| Schlüssel | vorher | nachher | Begründung |
|---|---|---|---|
| VatExemptRent | izdavanje prostora oslobođeno PDV-a (§ 4 Nr. 12 UStG) | iznajmljivanje prostora oslobođeno PDV-a (§ 4 Nr. 12 UStG) | „izdavanje“ für Vermietung ist bosnisch und serbisch. Im Kroatischen bedeutet es eher „Herausgabe“, und es kollidiert mit „izdavatelj“ (Aussteller) im selben Formular. „iznajmljivanje“ ist in allen drei Standards üblich. |
| WelcomeText | … priprema nacrt EÜR (obračun prihoda i rashoda) … | … priprema nacrt EÜR-a (obračun prihoda i rashoda) … | Die Abkürzung muss im Genitiv dekliniert werden. Die Datei macht das sonst überall (PDV-a, OCR-a, XML-a). |
| HintAmbiguous | dvosmisleno: {0} | višeznačno: {0} | „dvosmisleno“ heißt „mit zwei Bedeutungen“. Gemeint sind aber mehrere mögliche Lesarten („several readings“), dafür passt „višeznačno“ in allen drei Standards. |

Weitere Änderungen habe ich nicht vorgenommen. Alles andere ist korrekt oder eine vertretbare Geschmacksfrage.

## Bewertung der Variantenentscheidungen des Übersetzers

- **račun statt faktura:** Richtig. „račun“ ist der Rechtsbegriff im kroatischen und im serbischen PDV-Gesetz und in Bosnien gut verständlich. Auch die Doppelbedeutung „Konto“ ist im Kontext eindeutig („IBAN računa“, „s drugog računa“ stehen jeweils bei Zahlungen bzw. Kontoauszügen). Einzig in Bosnien ist „faktura“ häufiger, „račun“ wirkt dort aber nicht falsch.
- **datoteka:** Neutral und korrekt; in Serbien ebenfalls Standard.
- **folder:** Vertretbar. „mapa“ (HR) und „fascikla“ (RS) wären einseitig.
- **kompjuter:** Für Kroaten etwas umgangssprachlich („računalo“), aber verständlich und nicht falsch. Es gibt kein neutraleres Wort. Belassen.
- **porezni statt poreski:** Ein Mehrheitskompromiss (HR/BA). Für Serben ist „porezni“ nicht falsch, nur ungewohnt. Belassen.
- **sačuvati / čuvanje:** In Kroatien ist „spremiti“ üblicher, „sačuvati“ ist aber verständlich und korrekt. Belassen.
- **izdavatelj / primatelj:** Für Serben hörbar kroatisch-bosnisch („izdavalac/primalac“), aber in Bosnien normgerecht. Ein für alle neutrales Wort gibt es nicht. Belassen.
- **devizni kurs:** Für Kroaten hörbar bosnisch-serbisch („tečaj“), aber verständlich. Ein neutrales Wort gibt es auch hier nicht, und der Text erscheint nur in einem seltenen Ausschlussgrund. Belassen.
- **Römische Monatszahlen:** Gut gelöst und in allen drei Standards üblich. Das Datumsformat `dd.MM.yyyy.` verwendet `MMM` ohnehin nicht.
- **Imperativ 2. Person Singular auf Buttons bei Vi-Anrede:** Das ist die übliche Softwarekonvention (Windows, Office u. a. in HR/BA/RS) und wirkt nicht wie Duzen. Korrekt.
- **mali poduzetnik (§ 19 UStG):** Für Serben „preduzetnik“; auch hier gibt es keine neutrale Form. Gut ist, dass kein lokaler Rechtsbegriff wie „paušalist“ oder „mali obveznik“ verwendet wurde. Die Gesetzesangabe stellt klar, dass das deutsche Recht gemeint ist.
- **Kleine Geschmacksfragen, nicht geändert:**
  - „ispravka“ ist im Kroatischen eher „ispravak/ispravci“.
  - „Ponovo upari“ hieße im Kroatischen eher „ponovno“.
  - „stavki“ hieße im Kroatischen normativ eher „stavaka“.
  - Alle drei Formen sind verständlich und in Bosnien normgerecht.
- **„Rezervna kopija…“ als Button:** Ein Substantiv statt eines Imperativs. „Napravi rezervnu kopiju…“ wäre zu lang für die Werkzeugleiste. Belassen.

## Offene Fragen und Hinweise zum englischen Quelltext

- **PaymentsMatched / PaymentsUnmatched:** Das Englische sagt „transactions matched to payments“ und „Transfers without a document“. Was eine „transaction“ gegenüber einem „payment“ ist, bleibt unscharf. Im hbs heißen beide „transakcija“, was leicht doppeldeutig wirkt. Eine Klärung im Englischen würde allen Sprachen helfen.
- **PaymentsUnpaid** („{0} without a payment“) bekommt die Zahl als einfachen String ohne Pluralform. Die pluralfreie Form „bez plaćanja: {0}“ ist korrekt. Mitten in der Aufzählung von PaymentsSummary liest sie sich aber etwas holprig. Eine Pluralform im Quelltext wäre sauberer.
- **DraftMapping:** „porezni savjetnik“ steht nur in der maskulinen Form, die deutsche Fassung nennt beide Formen. Das ist als generisches Maskulinum im hbs üblich und akzeptabel.

## Checker

`check_lang.py hbs` → **OK**

Geändert habe ich nur `src/MusicianTax.Desktop/Localization/Languages/hbs.json`. dotnet habe ich nicht ausgeführt, nichts committet.
