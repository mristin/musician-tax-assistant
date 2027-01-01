# S30: Neue Texte für den „Profil“-Reiter

Datum: 2026-12-29. 25 neue Schlüssel in allen 14 Katalogen
(`src/MusicianTax.Desktop/Localization/Languages/*.json`), alle mit `check_lang.py` und
`LocalizationTests` geprüft; `ClippedTextTests` legt den neuen Reiter „Profil“ (mit dem Hinweis
auf ein fehlendes Profil, einem Fehler in jeder Liste und Warnungen, oben und bis zu den
Schaltflächen gescrollt) in jeder Sprache bei 1440×900 und 1000×640 aus. Noch nicht von einem
zweiten Agenten geprüft. Der vorhandene Schlüssel `UndoEdits` („Änderungen verwerfen“) wird für die
zweite Schaltfläche wiederverwendet.

Klammerbegriffe: „(USt‑IdNr.)“ (mit U+2011, wie `FieldIssuerVatId`) in `ProfileVatIds` und
`ProfileErrorVatId`, „(Steuernummer)“ in `ProfileTaxNumbers`, `ProfileErrorTaxNumber` und
`ProfileWarningTaxNumberDigits` (nicht im deutschen Katalog, keine Klammern auf Schaltflächen
und Reitern). „Steuer-IDs“ im englischen Hinweis meint USt‑IdNr. und Steuernummer, nicht die
persönliche Steuer-Identifikationsnummer; der deutsche Text nennt beide ausdrücklich.
Platzhalter: `{0}` ist ein Eintrag, wie getippt (Fehler) oder wie gespeichert (Warnungen),
daher die Form „Bezeichnung: {0}“; in `ProfileSaved` eine bloße Anzahl.
Zum Prüfen bitte vor allem: dieselben Wörter wie im übrigen Katalog für *Profil*
(`ReasonNoProfile`), *Beleg*, *geprüft*, *Einnahme/Ausgabe*, *Aussteller* und *Archiv*; Länge
der Kartenüberschriften (halbe Breite der Seite, sie dürfen umbrechen).

## Schlüssel (Bedeutung auf Deutsch)

| Schlüssel | Wo | Deutsch |
|---|---|---|
| `TabProfile` | Reiter (Tab) | Profil |
| `ProfileTitle` | Profilseite, Überschrift | Ihr Profil |
| `ProfileHint` | Profilseite, Hinweis | Ihre Namen, IBANs, USt‑IdNr. und Steuernummern unterscheiden Einnahmen von Ausgaben: Eine Rechnung, die Sie als Aussteller nennt, ist eine Einnahme. Das Profil liegt im Archivordner (profile.json) und bleibt auf diesem Computer. |
| `ProfileApplyHint` | Profilseite, Hinweis | Beim Speichern wird für die noch nicht geprüften Belege neu entschieden, ob Einnahme oder Ausgabe; geprüfte Belege bleiben, wie Sie sie bestätigt haben. |
| `ProfileMissing` | Profilseite, wenn das Archiv noch kein Profil hat | Dieses Archiv hat noch kein Profil. Geben Sie Ihre Angaben ein und speichern Sie, um es anzulegen. |
| `ProfileOnePerLine` | unter jeder Kartenüberschrift (klein) | Ein Eintrag pro Zeile. |
| `ProfileNames` | Kartenüberschrift (halbe Breite, darf umbrechen) | Namen (Ihr Name, Firmen- oder Bandnamen, wie gedruckt) |
| `ProfileIbans` | Kartenüberschrift (halbe Breite) | IBANs Ihrer Konten |
| `ProfileVatIds` | Kartenüberschrift (halbe Breite) | USt‑IdNr. |
| `ProfileTaxNumbers` | Kartenüberschrift (halbe Breite) | Steuernummern |
| `ProfileSave` | Schaltfläche | Profil speichern |
| `ProfileUnsaved` | Hinweis über den Schaltflächen | Änderungen noch nicht gespeichert. |
| `ProfileErrorName` | Fehler unter der Karte „Namen“ ({0} = Eintrag) | Kein Name (kein Buchstabe): {0} |
| `ProfileErrorIban` | Fehler unter der Karte „IBANs“ | Keine gültige IBAN (Prüfziffern, Länge oder Zeichen): {0} |
| `ProfileErrorVatId` | Fehler unter der Karte „USt‑IdNr.“ | Keine gültige USt‑IdNr.; eine deutsche ist DE und 9 Ziffern: {0} |
| `ProfileErrorTaxNumber` | Fehler unter der Karte „Steuernummern“ | Keine gültige Steuernummer; nur Ziffern, Leerzeichen, / und -: {0} |
| `ProfileErrorsBlock` | Fehler unter den Karten (Speichern gesperrt) | Korrigieren Sie die markierten Einträge, um das Profil zu speichern. |
| `ProfileWarningEmpty` | Warnung | Das Profil ist leer: Rechnungen lassen sich nicht als Einnahme oder Ausgabe unterscheiden. |
| `ProfileWarningNoName` | Warnung | Kein Name: Eine Rechnung wird nur an IBAN, USt‑IdNr. oder Steuernummer als Ihre erkannt. |
| `ProfileWarningDuplicate` | Warnung ({0} = Eintrag) | Doppelt eingegeben, einmal gespeichert: {0} |
| `ProfileWarningTaxNumberDigits` | Warnung ({0} = Steuernummer) | Eine Steuernummer hat meist 10 bis 13 Ziffern: {0} |
| `ProfileSaved` | Statuszeile nach dem Speichern ({0} = Anzahl, bloße Zahl) | Profil gespeichert. Ungeprüfte Belege neu entschieden: {0} |
| `BusySavingProfile` | Statuszeile während des Speicherns | Das Profil wird gespeichert… |
| `ActionProfileSaved` | Änderungsprotokoll, Aktion | Profil gespeichert |
| `ActionProfileApplied` | Änderungsprotokoll, Aktion je Beleg | mit dem Profil neu entschieden |

## Englisch (Quelle) (`en`)

| Schlüssel | Text |
|---|---|
| `TabProfile` | Profile |
| `ProfileTitle` | Your profile |
| `ProfileHint` | Your names, IBANs and tax IDs tell income from expenses: an invoice that names you as its issuer is income. The profile is kept in the archive folder (profile.json) and stays on this computer. |
| `ProfileApplyHint` | Saving decides income or expense again for the documents not yet reviewed; reviewed documents stay as you confirmed them. |
| `ProfileMissing` | This archive has no profile yet. Enter your details and save to create one. |
| `ProfileOnePerLine` | One entry per line. |
| `ProfileNames` | Names (your name, trading or band names, as printed) |
| `ProfileIbans` | IBANs of your accounts |
| `ProfileVatIds` | VAT IDs (USt‑IdNr.) |
| `ProfileTaxNumbers` | Tax numbers (Steuernummer) |
| `ProfileSave` | Save profile |
| `ProfileUnsaved` | Changes not saved yet. |
| `ProfileErrorName` | Not a name (no letter): {0} |
| `ProfileErrorIban` | Not a valid IBAN (check digits, length or characters): {0} |
| `ProfileErrorVatId` | Not a valid VAT ID (USt‑IdNr.); a German one is DE and 9 digits: {0} |
| `ProfileErrorTaxNumber` | Not a valid tax number (Steuernummer); only digits, spaces, / and -: {0} |
| `ProfileErrorsBlock` | Correct the marked entries to save the profile. |
| `ProfileWarningEmpty` | The profile is empty: invoices cannot be told apart as income or expenses. |
| `ProfileWarningNoName` | No name: an invoice is recognised as yours only by an IBAN or a tax ID. |
| `ProfileWarningDuplicate` | Entered twice, saved once: {0} |
| `ProfileWarningTaxNumberDigits` | A tax number (Steuernummer) usually has 10 to 13 digits: {0} |
| `ProfileSaved` | Profile saved. Unreviewed documents decided again: {0} |
| `BusySavingProfile` | Saving the profile… |
| `ActionProfileSaved` | profile saved |
| `ActionProfileApplied` | decided again with the profile |

## Französisch (`fr`)

*justificatif* wie `DocumentCount`, *vérifié* wie `ShowReviewed`, *recette/dépense* wie `DirectionIncome`/`DirectionExpense`; geschütztes Leerzeichen vor `:` `;` und zwischen Zahl und *chiffres*.

| Schlüssel | Text |
|---|---|
| `TabProfile` | Profil |
| `ProfileTitle` | Votre profil |
| `ProfileHint` | Vos noms, IBAN et identifiants fiscaux distinguent les recettes des dépenses : une facture qui vous nomme comme émetteur est une recette. Le profil est conservé dans le dossier de l'archive (profile.json) et reste sur cet ordinateur. |
| `ProfileApplyHint` | L'enregistrement décide à nouveau recette ou dépense pour les justificatifs pas encore vérifiés ; les justificatifs vérifiés restent tels que vous les avez confirmés. |
| `ProfileMissing` | Cette archive n'a pas encore de profil. Saisissez vos données et enregistrez pour le créer. |
| `ProfileOnePerLine` | Une entrée par ligne. |
| `ProfileNames` | Noms (votre nom, nom commercial ou de groupe, tels qu'imprimés) |
| `ProfileIbans` | IBAN de vos comptes |
| `ProfileVatIds` | N° de TVA (USt‑IdNr.) |
| `ProfileTaxNumbers` | N° fiscaux (Steuernummer) |
| `ProfileSave` | Enregistrer le profil |
| `ProfileUnsaved` | Modifications pas encore enregistrées. |
| `ProfileErrorName` | Pas un nom (aucune lettre) : {0} |
| `ProfileErrorIban` | IBAN non valide (chiffres de contrôle, longueur ou caractères) : {0} |
| `ProfileErrorVatId` | N° de TVA (USt‑IdNr.) non valide ; un n° allemand est DE suivi de 9 chiffres : {0} |
| `ProfileErrorTaxNumber` | N° fiscal (Steuernummer) non valide ; uniquement chiffres, espaces, / et - : {0} |
| `ProfileErrorsBlock` | Corrigez les entrées signalées pour enregistrer le profil. |
| `ProfileWarningEmpty` | Le profil est vide : les factures ne peuvent pas être classées en recettes ou dépenses. |
| `ProfileWarningNoName` | Aucun nom : une facture n'est reconnue comme la vôtre que par un IBAN ou un identifiant fiscal. |
| `ProfileWarningDuplicate` | Saisi deux fois, enregistré une fois : {0} |
| `ProfileWarningTaxNumberDigits` | Un n° fiscal (Steuernummer) compte en général 10 à 13 chiffres : {0} |
| `ProfileSaved` | Profil enregistré. Justificatifs non vérifiés redécidés : {0} |
| `BusySavingProfile` | Enregistrement du profil… |
| `ActionProfileSaved` | profil enregistré |
| `ActionProfileApplied` | redécidé avec le profil |

## Spanisch (`es`)

*comprobante* wie `ShowReviewed`, *revisado*, *ingreso/gasto* wie `DirectionIncome`/`DirectionExpense`; Anrede *usted*.

| Schlüssel | Text |
|---|---|
| `TabProfile` | Perfil |
| `ProfileTitle` | Su perfil |
| `ProfileHint` | Sus nombres, IBAN e identificadores fiscales distinguen los ingresos de los gastos: una factura que le nombra como emisor es un ingreso. El perfil se guarda en la carpeta del archivo (profile.json) y permanece en este ordenador. |
| `ProfileApplyHint` | Al guardar se vuelve a decidir si es ingreso o gasto para los comprobantes aún no revisados; los revisados quedan como usted los confirmó. |
| `ProfileMissing` | Este archivo aún no tiene perfil. Introduzca sus datos y guarde para crearlo. |
| `ProfileOnePerLine` | Una entrada por línea. |
| `ProfileNames` | Nombres (su nombre, nombre comercial o de grupo, tal como aparecen impresos) |
| `ProfileIbans` | IBAN de sus cuentas |
| `ProfileVatIds` | N.º de IVA (USt‑IdNr.) |
| `ProfileTaxNumbers` | Números fiscales (Steuernummer) |
| `ProfileSave` | Guardar perfil |
| `ProfileUnsaved` | Cambios aún no guardados. |
| `ProfileErrorName` | No es un nombre (sin letras): {0} |
| `ProfileErrorIban` | IBAN no válido (dígitos de control, longitud o caracteres): {0} |
| `ProfileErrorVatId` | N.º de IVA (USt‑IdNr.) no válido; uno alemán es DE y 9 dígitos: {0} |
| `ProfileErrorTaxNumber` | Número fiscal (Steuernummer) no válido; solo dígitos, espacios, / y -: {0} |
| `ProfileErrorsBlock` | Corrija las entradas marcadas para guardar el perfil. |
| `ProfileWarningEmpty` | El perfil está vacío: las facturas no pueden distinguirse como ingresos o gastos. |
| `ProfileWarningNoName` | Sin nombre: una factura solo se reconoce como suya por un IBAN o un identificador fiscal. |
| `ProfileWarningDuplicate` | Introducido dos veces, guardado una vez: {0} |
| `ProfileWarningTaxNumberDigits` | Un número fiscal (Steuernummer) suele tener de 10 a 13 dígitos: {0} |
| `ProfileSaved` | Perfil guardado. Comprobantes no revisados decididos de nuevo: {0} |
| `BusySavingProfile` | Guardando el perfil… |
| `ActionProfileSaved` | perfil guardado |
| `ActionProfileApplied` | decidido de nuevo con el perfil |

## Italienisch (`it`)

*documento verificato* wie `ShowReviewed`, *entrata/uscita*; Anrede *Lei* (großgeschrieben wie im Katalog).

| Schlüssel | Text |
|---|---|
| `TabProfile` | Profilo |
| `ProfileTitle` | Il Suo profilo |
| `ProfileHint` | I Suoi nomi, IBAN e identificativi fiscali distinguono le entrate dalle uscite: una fattura che La indica come emittente è un'entrata. Il profilo è conservato nella cartella dell'archivio (profile.json) e resta su questo computer. |
| `ProfileApplyHint` | Al salvataggio si decide di nuovo entrata o uscita per i documenti non ancora verificati; quelli verificati restano come li ha confermati. |
| `ProfileMissing` | Questo archivio non ha ancora un profilo. Inserisca i Suoi dati e salvi per crearlo. |
| `ProfileOnePerLine` | Una voce per riga. |
| `ProfileNames` | Nomi (il Suo nome, nomi commerciali o di gruppo, come stampati) |
| `ProfileIbans` | IBAN dei Suoi conti |
| `ProfileVatIds` | Identificativi IVA (USt‑IdNr.) |
| `ProfileTaxNumbers` | Numeri fiscali (Steuernummer) |
| `ProfileSave` | Salva profilo |
| `ProfileUnsaved` | Modifiche non ancora salvate. |
| `ProfileErrorName` | Non è un nome (nessuna lettera): {0} |
| `ProfileErrorIban` | IBAN non valido (cifre di controllo, lunghezza o caratteri): {0} |
| `ProfileErrorVatId` | Identificativo IVA (USt‑IdNr.) non valido; uno tedesco è DE e 9 cifre: {0} |
| `ProfileErrorTaxNumber` | Numero fiscale (Steuernummer) non valido; solo cifre, spazi, / e -: {0} |
| `ProfileErrorsBlock` | Corregga le voci segnalate per salvare il profilo. |
| `ProfileWarningEmpty` | Il profilo è vuoto: le fatture non si possono distinguere come entrate o uscite. |
| `ProfileWarningNoName` | Nessun nome: una fattura è riconosciuta come Sua solo da un IBAN o da un identificativo fiscale. |
| `ProfileWarningDuplicate` | Inserito due volte, salvato una volta: {0} |
| `ProfileWarningTaxNumberDigits` | Un numero fiscale (Steuernummer) ha di solito da 10 a 13 cifre: {0} |
| `ProfileSaved` | Profilo salvato. Documenti non verificati decisi di nuovo: {0} |
| `BusySavingProfile` | Salvataggio del profilo… |
| `ActionProfileSaved` | profilo salvato |
| `ActionProfileApplied` | deciso di nuovo con il profilo |

## Polnisch (`pl`)

unpersönlich bzw. *proszę* wie im Katalog; *sprawdzony*, *przychód/wydatek*, *numer VAT-UE* wie `FieldIssuerVatId`.

| Schlüssel | Text |
|---|---|
| `TabProfile` | Profil |
| `ProfileTitle` | Profil użytkownika |
| `ProfileHint` | Nazwy, numery IBAN i identyfikatory podatkowe użytkownika odróżniają przychody od wydatków: faktura, na której użytkownik figuruje jako wystawca, to przychód. Profil jest przechowywany w folderze archiwum (profile.json) i pozostaje na tym komputerze. |
| `ProfileApplyHint` | Zapisanie ponownie rozstrzyga, czy to przychód, czy wydatek, dla dokumentów jeszcze niesprawdzonych; sprawdzone dokumenty pozostają tak, jak je zatwierdzono. |
| `ProfileMissing` | To archiwum nie ma jeszcze profilu. Proszę wpisać dane i zapisać, aby go utworzyć. |
| `ProfileOnePerLine` | Jeden wpis w wierszu. |
| `ProfileNames` | Nazwy (imię i nazwisko, nazwa firmy lub zespołu, jak w druku) |
| `ProfileIbans` | Numery IBAN kont |
| `ProfileVatIds` | Numery VAT-UE (USt‑IdNr.) |
| `ProfileTaxNumbers` | Numery podatkowe (Steuernummer) |
| `ProfileSave` | Zapisz profil |
| `ProfileUnsaved` | Zmiany nie są jeszcze zapisane. |
| `ProfileErrorName` | To nie jest nazwa (brak liter): {0} |
| `ProfileErrorIban` | Nieprawidłowy IBAN (cyfry kontrolne, długość lub znaki): {0} |
| `ProfileErrorVatId` | Nieprawidłowy numer VAT-UE (USt‑IdNr.); niemiecki to DE i 9 cyfr: {0} |
| `ProfileErrorTaxNumber` | Nieprawidłowy numer podatkowy (Steuernummer); tylko cyfry, spacje, / i -: {0} |
| `ProfileErrorsBlock` | Proszę poprawić zaznaczone wpisy, aby zapisać profil. |
| `ProfileWarningEmpty` | Profil jest pusty: faktur nie da się rozróżnić na przychody i wydatki. |
| `ProfileWarningNoName` | Brak nazwy: faktura zostanie rozpoznana jako własna tylko po numerze IBAN lub identyfikatorze podatkowym. |
| `ProfileWarningDuplicate` | Wpisano dwa razy, zapisano raz: {0} |
| `ProfileWarningTaxNumberDigits` | Numer podatkowy (Steuernummer) ma zwykle od 10 do 13 cyfr: {0} |
| `ProfileSaved` | Profil zapisany. Niesprawdzone dokumenty rozstrzygnięte ponownie: {0} |
| `BusySavingProfile` | Zapisywanie profilu… |
| `ActionProfileSaved` | zapisano profil |
| `ActionProfileApplied` | ponownie rozstrzygnięto wg profilu |

## Russisch (`ru`)

Anrede *вы*; *отправитель* für den Aussteller wie `FieldIssuerVatId`; *счёт* für Rechnung.

| Schlüssel | Text |
|---|---|
| `TabProfile` | Профиль |
| `ProfileTitle` | Ваш профиль |
| `ProfileHint` | Ваши имена, IBAN и налоговые номера позволяют отличить доходы от расходов: счёт, в котором вы указаны как отправитель, — это доход. Профиль хранится в папке архива (profile.json) и остаётся на этом компьютере. |
| `ProfileApplyHint` | При сохранении для ещё не проверенных документов заново определяется, доход это или расход; проверенные документы остаются такими, как вы их подтвердили. |
| `ProfileMissing` | У этого архива ещё нет профиля. Введите свои данные и сохраните, чтобы создать его. |
| `ProfileOnePerLine` | Одна запись в строке. |
| `ProfileNames` | Имена (ваше имя, название фирмы или группы, как напечатано) |
| `ProfileIbans` | IBAN ваших счетов |
| `ProfileVatIds` | Номера НДС (USt‑IdNr.) |
| `ProfileTaxNumbers` | Налоговые номера (Steuernummer) |
| `ProfileSave` | Сохранить профиль |
| `ProfileUnsaved` | Изменения ещё не сохранены. |
| `ProfileErrorName` | Не имя (нет букв): {0} |
| `ProfileErrorIban` | Недействительный IBAN (контрольные цифры, длина или символы): {0} |
| `ProfileErrorVatId` | Недействительный номер НДС (USt‑IdNr.); немецкий — это DE и 9 цифр: {0} |
| `ProfileErrorTaxNumber` | Недействительный налоговый номер (Steuernummer); только цифры, пробелы, / и -: {0} |
| `ProfileErrorsBlock` | Исправьте отмеченные записи, чтобы сохранить профиль. |
| `ProfileWarningEmpty` | Профиль пуст: счета нельзя разделить на доходы и расходы. |
| `ProfileWarningNoName` | Нет имени: счёт будет распознан как ваш только по IBAN или налоговому номеру. |
| `ProfileWarningDuplicate` | Введено дважды, сохранено один раз: {0} |
| `ProfileWarningTaxNumberDigits` | Налоговый номер (Steuernummer) обычно содержит от 10 до 13 цифр: {0} |
| `ProfileSaved` | Профиль сохранён. Непроверенных документов определено заново: {0} |
| `BusySavingProfile` | Сохранение профиля… |
| `ActionProfileSaved` | профиль сохранён |
| `ActionProfileApplied` | заново определено по профилю |

## Türkisch (`tr`)

Anrede *siz*; *düzenleyen* wie `FieldIssuerVatId`, *kontrol edilmiş* wie `ShowReviewed`.

| Schlüssel | Text |
|---|---|
| `TabProfile` | Profil |
| `ProfileTitle` | Profiliniz |
| `ProfileHint` | Adlarınız, IBAN'larınız ve vergi kimlikleriniz geliri giderden ayırır: sizi düzenleyen olarak gösteren bir fatura gelirdir. Profil arşiv klasöründe (profile.json) saklanır ve bu bilgisayarda kalır. |
| `ProfileApplyHint` | Kaydettiğinizde henüz kontrol edilmemiş belgeler için gelir mi gider mi yeniden belirlenir; kontrol edilmiş belgeler onayladığınız gibi kalır. |
| `ProfileMissing` | Bu arşivin henüz profili yok. Oluşturmak için bilgilerinizi girip kaydedin. |
| `ProfileOnePerLine` | Her satıra bir giriş. |
| `ProfileNames` | Adlar (adınız, ticari ad veya grup adı, basıldığı gibi) |
| `ProfileIbans` | Hesaplarınızın IBAN'ları |
| `ProfileVatIds` | KDV kimlik numaraları (USt‑IdNr.) |
| `ProfileTaxNumbers` | Vergi numaraları (Steuernummer) |
| `ProfileSave` | Profili kaydet |
| `ProfileUnsaved` | Değişiklikler henüz kaydedilmedi. |
| `ProfileErrorName` | Ad değil (harf yok): {0} |
| `ProfileErrorIban` | Geçersiz IBAN (kontrol basamakları, uzunluk veya karakterler): {0} |
| `ProfileErrorVatId` | Geçersiz KDV kimlik no. (USt‑IdNr.); Alman numarası DE ve 9 rakamdır: {0} |
| `ProfileErrorTaxNumber` | Geçersiz vergi numarası (Steuernummer); yalnızca rakam, boşluk, / ve -: {0} |
| `ProfileErrorsBlock` | Profili kaydetmek için işaretli girişleri düzeltin. |
| `ProfileWarningEmpty` | Profil boş: faturalar gelir veya gider olarak ayrılamaz. |
| `ProfileWarningNoName` | Ad yok: bir fatura yalnızca IBAN veya vergi kimliğiyle sizin olarak tanınır. |
| `ProfileWarningDuplicate` | İki kez girildi, bir kez kaydedildi: {0} |
| `ProfileWarningTaxNumberDigits` | Bir vergi numarası (Steuernummer) genellikle 10 ila 13 rakamdır: {0} |
| `ProfileSaved` | Profil kaydedildi. Yeniden belirlenen kontrol edilmemiş belgeler: {0} |
| `BusySavingProfile` | Profil kaydediliyor… |
| `ActionProfileSaved` | profil kaydedildi |
| `ActionProfileApplied` | profille yeniden belirlendi |

## Bosnisch/Kroatisch/Serbisch (`hbs`)

Anrede *vi*; *folder*, *kompjuter* wie `WelcomeArchive`/`WelcomeText`; *provjeren*, *prihod/rashod*.

| Schlüssel | Text |
|---|---|
| `TabProfile` | Profil |
| `ProfileTitle` | Vaš profil |
| `ProfileHint` | Vaša imena, IBAN-ovi i porezni identifikatori razlikuju prihode od rashoda: račun koji vas navodi kao izdavatelja je prihod. Profil se čuva u folderu arhive (profile.json) i ostaje na ovom kompjuteru. |
| `ProfileApplyHint` | Pri čuvanju se za još neprovjerene dokumente ponovo odlučuje je li riječ o prihodu ili rashodu; provjereni dokumenti ostaju kako ste ih potvrdili. |
| `ProfileMissing` | Ova arhiva još nema profil. Unesite svoje podatke i sačuvajte da ga napravite. |
| `ProfileOnePerLine` | Jedan unos po redu. |
| `ProfileNames` | Imena (vaše ime, poslovno ime ili ime benda, kako je odštampano) |
| `ProfileIbans` | IBAN-ovi vaših računa |
| `ProfileVatIds` | PDV ID brojevi (USt‑IdNr.) |
| `ProfileTaxNumbers` | Porezni brojevi (Steuernummer) |
| `ProfileSave` | Sačuvaj profil |
| `ProfileUnsaved` | Izmjene još nisu sačuvane. |
| `ProfileErrorName` | Nije ime (nema slova): {0} |
| `ProfileErrorIban` | Nevažeći IBAN (kontrolne cifre, dužina ili znakovi): {0} |
| `ProfileErrorVatId` | Nevažeći PDV ID broj (USt‑IdNr.); njemački je DE i 9 cifara: {0} |
| `ProfileErrorTaxNumber` | Nevažeći porezni broj (Steuernummer); samo cifre, razmaci, / i -: {0} |
| `ProfileErrorsBlock` | Ispravite označene unose da biste sačuvali profil. |
| `ProfileWarningEmpty` | Profil je prazan: računi se ne mogu razvrstati na prihode i rashode. |
| `ProfileWarningNoName` | Nema imena: račun se prepoznaje kao vaš samo po IBAN-u ili poreznom identifikatoru. |
| `ProfileWarningDuplicate` | Uneseno dvaput, sačuvano jednom: {0} |
| `ProfileWarningTaxNumberDigits` | Porezni broj (Steuernummer) obično ima 10 do 13 cifara: {0} |
| `ProfileSaved` | Profil sačuvan. Neprovjereni dokumenti ponovo odlučeni: {0} |
| `BusySavingProfile` | Čuvanje profila… |
| `ActionProfileSaved` | profil sačuvan |
| `ActionProfileApplied` | ponovo odlučeno prema profilu |

## Hindi (`hi`)

*इनवॉइस*, *आर्काइव*, *जाँचे गए* wie im Katalog.

| Schlüssel | Text |
|---|---|
| `TabProfile` | प्रोफ़ाइल |
| `ProfileTitle` | आपकी प्रोफ़ाइल |
| `ProfileHint` | आपके नाम, IBAN और टैक्स ID से आय और व्यय में फ़र्क किया जाता है: जिस इनवॉइस में आप जारीकर्ता के रूप में दर्ज हैं, वह आय है। प्रोफ़ाइल आर्काइव फ़ोल्डर (profile.json) में रखी जाती है और इसी कंप्यूटर पर रहती है। |
| `ProfileApplyHint` | सहेजने पर अभी तक न जाँचे गए दस्तावेज़ों के लिए आय या व्यय फिर से तय किया जाता है; जाँचे गए दस्तावेज़ वैसे ही रहते हैं जैसे आपने उनकी पुष्टि की थी। |
| `ProfileMissing` | इस आर्काइव में अभी कोई प्रोफ़ाइल नहीं है। प्रोफ़ाइल बनाने के लिए अपना विवरण भरें और सहेजें। |
| `ProfileOnePerLine` | हर पंक्ति में एक प्रविष्टि। |
| `ProfileNames` | नाम (आपका नाम, व्यापारिक या बैंड का नाम, जैसा छपा है) |
| `ProfileIbans` | आपके खातों के IBAN |
| `ProfileVatIds` | VAT ID (USt‑IdNr.) |
| `ProfileTaxNumbers` | टैक्स नंबर (Steuernummer) |
| `ProfileSave` | प्रोफ़ाइल सहेजें |
| `ProfileUnsaved` | बदलाव अभी सहेजे नहीं गए। |
| `ProfileErrorName` | नाम नहीं (कोई अक्षर नहीं): {0} |
| `ProfileErrorIban` | अमान्य IBAN (चेक अंक, लंबाई या वर्ण): {0} |
| `ProfileErrorVatId` | अमान्य VAT ID (USt‑IdNr.); जर्मन ID में DE और 9 अंक होते हैं: {0} |
| `ProfileErrorTaxNumber` | अमान्य टैक्स नंबर (Steuernummer); केवल अंक, स्पेस, / और -: {0} |
| `ProfileErrorsBlock` | प्रोफ़ाइल सहेजने के लिए चिह्नित प्रविष्टियाँ ठीक करें। |
| `ProfileWarningEmpty` | प्रोफ़ाइल खाली है: इनवॉइस को आय या व्यय में अलग नहीं किया जा सकता। |
| `ProfileWarningNoName` | कोई नाम नहीं: इनवॉइस को केवल IBAN या टैक्स ID से आपका पहचाना जाता है। |
| `ProfileWarningDuplicate` | दो बार दर्ज, एक बार सहेजा गया: {0} |
| `ProfileWarningTaxNumberDigits` | टैक्स नंबर (Steuernummer) में आमतौर पर 10 से 13 अंक होते हैं: {0} |
| `ProfileSaved` | प्रोफ़ाइल सहेजी गई। फिर से तय किए गए बिना जाँचे दस्तावेज़: {0} |
| `BusySavingProfile` | प्रोफ़ाइल सहेजी जा रही है… |
| `ActionProfileSaved` | प्रोफ़ाइल सहेजी गई |
| `ActionProfileApplied` | प्रोफ़ाइल से फिर तय किया गया |

## Arabisch (`ar`)

„ملف المستخدم“ wie `ReasonNoProfile`; `USt‑IdNr.` mit U+200E nach dem Punkt wie `FieldIssuerVatId`; `/` und `-` in `ProfileErrorTaxNumber` als LTR-Isolate (U+2066 … U+2069). Keine Pluralformen nötig (keine Zähltexte).

| Schlüssel | Text |
|---|---|
| `TabProfile` | ملف المستخدم |
| `ProfileTitle` | ملف المستخدم الخاص بك |
| `ProfileHint` | تميّز أسماؤك وأرقام IBAN والأرقام الضريبية الخاصة بك الإيرادات من المصروفات: الفاتورة التي تذكرك بصفتك مُصدِرها هي إيراد. يُحفظ الملف في مجلد الأرشيف (profile.json) ويبقى على هذا الحاسوب. |
| `ProfileApplyHint` | عند الحفظ يُعاد تحديد الإيراد أو المصروف للمستندات التي لم تُراجَع بعد؛ أما المستندات التي تمت مراجعتها فتبقى كما أكدتها. |
| `ProfileMissing` | لا يوجد ملف مستخدم لهذا الأرشيف بعد. أدخل بياناتك واحفظها لإنشائه. |
| `ProfileOnePerLine` | إدخال واحد في كل سطر. |
| `ProfileNames` | الأسماء (اسمك أو الاسم التجاري أو اسم الفرقة كما هو مطبوع) |
| `ProfileIbans` | أرقام IBAN لحساباتك |
| `ProfileVatIds` | أرقام ضريبة القيمة المضافة (USt‑IdNr.‎) |
| `ProfileTaxNumbers` | الأرقام الضريبية (Steuernummer) |
| `ProfileSave` | حفظ ملف المستخدم |
| `ProfileUnsaved` | لم تُحفظ التغييرات بعد. |
| `ProfileErrorName` | ليس اسمًا (لا يحتوي على أي حرف): {0} |
| `ProfileErrorIban` | رقم IBAN غير صالح (أرقام التحقق أو الطول أو الأحرف): {0} |
| `ProfileErrorVatId` | رقم ضريبة القيمة المضافة (USt‑IdNr.‎) غير صالح؛ الرقم الألماني هو DE يليه 9 أرقام: {0} |
| `ProfileErrorTaxNumber` | الرقم الضريبي (Steuernummer) غير صالح؛ يُسمح فقط بالأرقام والمسافات و⁦/⁩ و⁦-⁩: {0} |
| `ProfileErrorsBlock` | يُرجى تصحيح الإدخالات المميَّزة لحفظ ملف المستخدم. |
| `ProfileWarningEmpty` | ملف المستخدم فارغ: لا يمكن تمييز الفواتير إيراداتٍ أو مصروفات. |
| `ProfileWarningNoName` | لا يوجد اسم: لا تُعرَف الفاتورة على أنها لك إلا من رقم IBAN أو رقم ضريبي. |
| `ProfileWarningDuplicate` | أُدخل مرتين وحُفظ مرة واحدة: {0} |
| `ProfileWarningTaxNumberDigits` | يتكون الرقم الضريبي (Steuernummer) عادةً من 10 إلى 13 رقمًا: {0} |
| `ProfileSaved` | تم حفظ ملف المستخدم. المستندات غير المراجَعة التي أُعيد تحديدها: {0} |
| `BusySavingProfile` | جارٍ حفظ ملف المستخدم… |
| `ActionProfileSaved` | تم حفظ ملف المستخدم |
| `ActionProfileApplied` | أُعيد التحديد وفق ملف المستخدم |

## Chinesisch (`zh`)

„用户资料“ wie `ReasonNoProfile`, „档案库“ wie `WelcomeArchive`, „已核对“ wie `ShowReviewed`; volle Klammern（…）.

| Schlüssel | Text |
|---|---|
| `TabProfile` | 用户资料 |
| `ProfileTitle` | 您的用户资料 |
| `ProfileHint` | 您的姓名、IBAN 和税务识别号用于区分收入与支出：将您列为开具方的发票即为收入。用户资料保存在档案库文件夹中（profile.json），不会离开本机。 |
| `ProfileApplyHint` | 保存后，尚未核对的单据会重新判定是收入还是支出；已核对的单据保持您确认时的状态。 |
| `ProfileMissing` | 此档案库还没有用户资料。请输入您的信息并保存以创建。 |
| `ProfileOnePerLine` | 每行一项。 |
| `ProfileNames` | 姓名（您的姓名、商号或乐队名，与印刷的一致） |
| `ProfileIbans` | 您账户的 IBAN |
| `ProfileVatIds` | 增值税识别号（USt‑IdNr.） |
| `ProfileTaxNumbers` | 税号（Steuernummer） |
| `ProfileSave` | 保存用户资料 |
| `ProfileUnsaved` | 更改尚未保存。 |
| `ProfileErrorName` | 不是姓名（没有字母）：{0} |
| `ProfileErrorIban` | IBAN 无效（校验位、长度或字符）：{0} |
| `ProfileErrorVatId` | 增值税识别号（USt‑IdNr.）无效；德国的识别号为 DE 加 9 位数字：{0} |
| `ProfileErrorTaxNumber` | 税号（Steuernummer）无效；只能包含数字、空格、/ 和 -：{0} |
| `ProfileErrorsBlock` | 请更正标出的条目以保存用户资料。 |
| `ProfileWarningEmpty` | 用户资料为空：无法区分发票是收入还是支出。 |
| `ProfileWarningNoName` | 没有姓名：只能通过 IBAN 或税务识别号识别出您的发票。 |
| `ProfileWarningDuplicate` | 输入了两次，只保存一次：{0} |
| `ProfileWarningTaxNumberDigits` | 税号（Steuernummer）通常有 10 到 13 位数字：{0} |
| `ProfileSaved` | 用户资料已保存。重新判定的未核对单据：{0} |
| `BusySavingProfile` | 正在保存用户资料… |
| `ActionProfileSaved` | 已保存用户资料 |
| `ActionProfileApplied` | 按用户资料重新判定 |

## Japanisch (`ja`)

„プロファイル“ wie `ReasonNoProfile`, „確認済み“ wie `ShowReviewed`; volle Klammern（…）.

| Schlüssel | Text |
|---|---|
| `TabProfile` | プロファイル |
| `ProfileTitle` | ユーザープロファイル |
| `ProfileHint` | 氏名、IBAN、税務IDで収入と支出を区別します。あなたが発行者として記載された請求書は収入です。プロファイルはアーカイブフォルダー（profile.json）に保存され、このコンピューターの外に出ることはありません。 |
| `ProfileApplyHint` | 保存すると、まだ確認していない書類について収入か支出かを判定し直します。確認済みの書類は確定したときのままです。 |
| `ProfileMissing` | このアーカイブにはまだプロファイルがありません。情報を入力して保存すると作成されます。 |
| `ProfileOnePerLine` | 1行に1項目。 |
| `ProfileNames` | 名前（氏名、屋号、バンド名など、印刷どおりに） |
| `ProfileIbans` | 口座のIBAN |
| `ProfileVatIds` | 付加価値税ID（USt‑IdNr.） |
| `ProfileTaxNumbers` | 税番号（Steuernummer） |
| `ProfileSave` | プロファイルを保存 |
| `ProfileUnsaved` | 変更はまだ保存されていません。 |
| `ProfileErrorName` | 名前ではありません（文字がありません）: {0} |
| `ProfileErrorIban` | 無効なIBAN（チェックディジット、長さ、文字）: {0} |
| `ProfileErrorVatId` | 無効な付加価値税ID（USt‑IdNr.）。ドイツのIDはDEと9桁の数字です: {0} |
| `ProfileErrorTaxNumber` | 無効な税番号（Steuernummer）。使えるのは数字、スペース、/、- のみです: {0} |
| `ProfileErrorsBlock` | プロファイルを保存するには、印の付いた項目を修正してください。 |
| `ProfileWarningEmpty` | プロファイルが空です。請求書を収入と支出に区別できません。 |
| `ProfileWarningNoName` | 名前がありません。請求書はIBANまたは税務IDでしかあなたのものと認識されません。 |
| `ProfileWarningDuplicate` | 2回入力されています。1回だけ保存します: {0} |
| `ProfileWarningTaxNumberDigits` | 税番号（Steuernummer）は通常10～13桁です: {0} |
| `ProfileSaved` | プロファイルを保存しました。判定し直した未確認の書類: {0} |
| `BusySavingProfile` | プロファイルを保存しています… |
| `ActionProfileSaved` | プロファイルを保存 |
| `ActionProfileApplied` | プロファイルで再判定 |

## Koreanisch (`ko`)

„프로필“ wie `ReasonNoProfile`, „보관함“ wie `WelcomeArchive`, „검토 완료“ wie `ShowReviewed`.

| Schlüssel | Text |
|---|---|
| `TabProfile` | 프로필 |
| `ProfileTitle` | 사용자 프로필 |
| `ProfileHint` | 이름, IBAN, 세금 식별번호로 수입과 지출을 구분합니다. 귀하가 발행자로 기재된 청구서는 수입입니다. 프로필은 보관함 폴더(profile.json)에 저장되며 이 컴퓨터를 떠나지 않습니다. |
| `ProfileApplyHint` | 저장하면 아직 검토하지 않은 서류의 수입/지출을 다시 판정합니다. 검토 완료된 서류는 확인한 그대로 유지됩니다. |
| `ProfileMissing` | 이 보관함에는 아직 프로필이 없습니다. 정보를 입력하고 저장하면 프로필이 만들어집니다. |
| `ProfileOnePerLine` | 한 줄에 하나씩 입력하세요. |
| `ProfileNames` | 이름 (본인 이름, 상호 또는 밴드 이름, 인쇄된 그대로) |
| `ProfileIbans` | 계좌의 IBAN |
| `ProfileVatIds` | 부가가치세 식별번호 (USt‑IdNr.) |
| `ProfileTaxNumbers` | 세금 번호 (Steuernummer) |
| `ProfileSave` | 프로필 저장 |
| `ProfileUnsaved` | 변경 사항이 아직 저장되지 않았습니다. |
| `ProfileErrorName` | 이름이 아닙니다(문자 없음): {0} |
| `ProfileErrorIban` | 유효하지 않은 IBAN(검증 숫자, 길이 또는 문자): {0} |
| `ProfileErrorVatId` | 유효하지 않은 부가가치세 식별번호 (USt‑IdNr.). 독일 번호는 DE와 숫자 9자리입니다: {0} |
| `ProfileErrorTaxNumber` | 유효하지 않은 세금 번호 (Steuernummer). 숫자, 공백, /, -만 사용할 수 있습니다: {0} |
| `ProfileErrorsBlock` | 프로필을 저장하려면 표시된 항목을 수정하세요. |
| `ProfileWarningEmpty` | 프로필이 비어 있습니다. 청구서를 수입과 지출로 구분할 수 없습니다. |
| `ProfileWarningNoName` | 이름 없음: 청구서는 IBAN이나 세금 식별번호로만 귀하의 것으로 인식됩니다. |
| `ProfileWarningDuplicate` | 두 번 입력됨, 한 번만 저장: {0} |
| `ProfileWarningTaxNumberDigits` | 세금 번호 (Steuernummer)는 보통 10~13자리입니다: {0} |
| `ProfileSaved` | 프로필을 저장했습니다. 다시 판정한 미검토 서류: {0} |
| `BusySavingProfile` | 프로필을 저장하는 중… |
| `ActionProfileSaved` | 프로필 저장 |
| `ActionProfileApplied` | 프로필로 다시 판정 |
