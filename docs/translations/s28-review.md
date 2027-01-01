# S28: Unabhängige Prüfung der Texte für „Aus Sicherung wiederherstellen“

Datum: 2026-12-29. Geprüft wurden die 21 neuen Schlüssel in allen 14 Katalogen
`src/MusicianTax.Desktop/Localization/Languages/*.json` (`Restore`, `RestoreTip`, `DialogRestore`,
`DialogRestoreFilter`, `DialogRestoreTarget`, `BusyCheckingBackup`, `BusyRestoring`, `RestoreConfirmTitle`,
`RestoreConfirmText`, `DocumentCountUnknown`, `RestoreReplace`, `Cancel`, `RestoreCancelled`, `Restored`,
`RestoredSafetyCopy`, `RestoreFailed`, `BackupNotABackup`, `BackupNewerVersion`, `BackupDamagedDatabase`,
`BackupDamagedOriginal`, `RestoreTargetNotEmpty`). Zusätzlich wurden `BackupTip` und `BackedUp`
überarbeitet, weil eine Sicherung jetzt auch `profile.json` enthält. Grundlage: CONTRIBUTING.md
(Glossar, Klammerregel, RTL/Bidi, französische geschützte Leerzeichen, Layout), D35, D42,
`MainWindowViewModel.RestoreAsync`/`DescribeRestore`, der Übersetzerbericht `s28-restore.md` und die
früheren Prüfberichte. Nichts committet.

## Gesamturteil

Die Übersetzungen sind inhaltlich richtig, die Platzhalter stimmen, und die Anrede passt jeweils zum
Katalog. Die Belegzahlen kommen fertig aus `DocumentCount` („5 Belege“), deshalb gibt es in den neuen
Texten keine Pluralformen. `#{0}` steht im Arabischen in `\u2066 … \u2069`. Im Französischen stehen vor
`:` `;` `?` überall U+00A0 (geprüft). Für die Sicherung verwendet jeder Katalog dasselbe Wort wie in
`Backup`, `DialogBackup` und `BusyBackingUp`.

Zwei Probleme betrafen mehrere Sprachen:

1. **Das Wort für „Sicherheitskopie“ war in drei Sprachen ein gängiges Wort für „Sicherung/Backup“.**
   Das widerspricht der Vorgabe, zwei klar verschiedene Wörter zu verwenden. Bei der Rückfrage wäre es
   besonders schädlich: Der Nutzer könnte glauben, die Sicherung selbst werde verschoben oder
   überschrieben.
   - hbs *sigurnosna kopija* ist *der* Standardbegriff für Backup (z. B. in kroatischem Windows) → *zaštitna kopija*.
   - pl *kopia bezpieczeństwa* ist im Polnischen ein übliches Synonym für *kopia zapasowa* → *kopia ochronna*.
   - es *copia de resguardo* ist praktisch gleichbedeutend mit *copia de seguridad* (*resguardo* = Sicherung)
     → *copia preventiva* („vorsorgliche Kopie“).
2. **„in eine Sicherheitskopie verschoben“.** Die englische Quelle („moved … to a safety copy“) und
   fast alle Übersetzungen sagten, das Archiv werde *in* eine Sicherheitskopie verschoben, als wäre das
   ein Behälter. Tatsächlich wird der Archivordner umbenannt und bleibt *als* Sicherheitskopie im
   übergeordneten Ordner (D42). Quelle und Übersetzungen sagen jetzt „als Sicherheitskopie in denselben
   übergeordneten Ordner verschoben“. Deutsch war schon richtig.

Außerdem hieß es überall, die Version „kennt“ Archivversionen „bis {1}“ (en *knows up to*, fr *connaît*,
it *conosce*, es *conoce*, ru *знает*, pl *zna*, tr *bildiği*, hi *जानता है*, hbs *poznaje*, ar *يعرف*).
Das ist ungewohnt. Jetzt steht überall das übliche „unterstützt“, wie schon in zh/ja/ko.

### Sicherung enthält jetzt das Profil (`BackupTip`, `BackedUp`, alle 14)

Das Wort für das Profil wurde aus `ReasonNoProfile` übernommen, damit jeder Katalog dasselbe Wort verwendet:

| Sprache | Profilwort | `BackupTip` neu |
|---|---|---|
| en | user profile | A ZIP file with the database, the originals, the named copies and the user profile. |
| de | Nutzerprofil | Eine ZIP-Datei mit der Datenbank, den Originalen, den benannten Kopien und dem Nutzerprofil. |
| fr | profil d'utilisateur | Un fichier ZIP avec la base de données, les originaux, les copies renommées et le profil d'utilisateur. |
| it | profilo utente | Un file ZIP con il database, gli originali, le copie rinominate e il profilo utente. |
| es | perfil de usuario | Un ZIP con la base de datos, los originales, las copias renombradas y el perfil de usuario. |
| ru | профиль пользователя | ZIP-файл с базой данных, оригиналами, переименованными копиями и профилем пользователя. |
| pl | profil użytkownika | Plik ZIP z bazą danych, oryginałami, nazwanymi kopiami i profilem użytkownika. |
| tr | kullanıcı profili | Veritabanını, orijinalleri, adlandırılmış kopyaları ve kullanıcı profilini içeren bir ZIP dosyası. |
| zh | 用户资料 | 一个 ZIP 文件，包含数据库、原件、已命名的副本和用户资料。 |
| ja | ユーザープロファイル | データベース、原本、名前付きコピー、ユーザープロファイルを含むZIPファイルです。 |
| ko | 사용자 프로필 | 데이터베이스, 원본, 이름이 지정된 사본 및 사용자 프로필이 담긴 ZIP 파일입니다. |
| hi | उपयोगकर्ता प्रोफ़ाइल | डेटाबेस, मूल फ़ाइलों, नामित प्रतियों और उपयोगकर्ता प्रोफ़ाइल वाली एक ZIP फ़ाइल। |
| hbs | korisnički profil | ZIP datoteka s bazom podataka, originalima, imenovanim kopijama i korisničkim profilom. |
| ar | ملف المستخدم | ملف ZIP يضم قاعدة البيانات والملفات الأصلية والنسخ المسمّاة وملف المستخدم. |

`BackedUp` hängt das Profil genauso an die Liste in der Klammer an, zum Beispiel
de „Sicherung nach {0} geschrieben (Datenbank, Originale, benannte Kopien und Nutzerprofil).“

Damit sie zum geänderten `en.json` passen, wurden auch die `<summary>`-Texte in `Texts.cs` für `BackupTip`,
`BackedUp`, `RestoreConfirmText` und `BackupNewerVersion` angepasst. Der erwartete englische Text in
`tests/MusicianTax.Desktop.Tests/RestoreFlowTests.cs` (Rückfrage) wurde ebenfalls nachgezogen.

## Je Sprache

### en (Quelle)

- `RestoreConfirmText`: „it is first moved, unchanged, to a safety copy in the same parent folder“ →
  „it is first moved aside, unchanged, as a safety copy in the same parent folder“. *to a safety copy* klang,
  als werde das Archiv in etwas anderes hineinverschoben.
- `BackupNewerVersion`: *knows up to* → *supports up to*.
- Sonst gut. *Restore cancelled; nothing was changed.* und *Not restored, nothing was changed: {0}* sind klar.

### de

- `BackupDamagedDatabase`: „Die Sicherung ist beschädigt: Ihre Datenbank besteht …“ → „…: Die Datenbank
  darin besteht …“. Nach dem Doppelpunkt groß geschrieben, liest sich „Ihre“ als Anrede („Ihre
  Datenbank“ = die des Nutzers) und nicht als „deren“.
- `BackupNewerVersion`: „diese Version kennt bis {1}“ → „diese Version unterstützt bis {1}“.
- *Sicherung* gegenüber *Sicherheitskopie*: Die Wörter sind ähnlich, aber eindeutig zu unterscheiden,
  und `RestoreConfirmText` erklärt den Unterschied. Bleibt so.

### fr

- `RestoreConfirmText`: „elle est d'abord déplacée, inchangée, vers une copie de sécurité dans le même
  dossier parent“ → „elle est d'abord déplacée telle quelle, comme copie de sécurité, dans le même dossier parent“.
- `BackupNewerVersion`: *connaît jusqu'à la {1}* → *prend en charge jusqu'à la {1}*.
- `BackupDamagedDatabase`: *échoue au contrôle d'intégrité* (Anglizismus) → *ne passe pas le contrôle d'intégrité*.
- `BackupDamagedOriginal`: *manque ou a été modifié* → *est manquant ou a été modifié*. Beide Verben stehen
  so im selben Satzbau.
- *sauvegarde* und *copie de sécurité* sind klar unterscheidbar. *Annuler* ist der übliche Text für
  „Abbrechen“. Alle U+00A0 sind vorhanden.

### it

- `RestoreConfirmText`: „prima viene spostato, invariato, in una copia di sicurezza“ → „viene prima
  spostato, invariato, come copia di sicurezza nella stessa cartella superiore“.
- `BackupNewerVersion`: *conosce* → *supporta*.
- Im Titel des Dateidialogs steht der Imperativ in der Du-Form *Scegli* wie in den übrigen Dialogtiteln
  (*Apri*, *Importa*). In Hinweisen steht der Infinitiv (*Scegliere*, *Aggiornare*) wie in `ModelsMissing`.
  Das ist im Katalog so üblich. *backup* und *copia di sicurezza* sind klar unterscheidbar. *Annulla* passt.

### es

- *copia de resguardo* → *copia preventiva* in `RestoreTip` und `RestoreConfirmText` (siehe oben).
- `RestoreTip`: „Primero se comprueba la copia“ → „… la copia de seguridad“. Nachdem zwei Arten von
  Kopie genannt werden, war „la copia“ allein nicht eindeutig.
- `RestoreConfirmText`: „a una copia de resguardo en la misma carpeta“ → „como copia preventiva a la misma
  carpeta superior“.
- `BackupNewerVersion`: *conoce* → *admite*.
- Restzweifel: *archivo* (Archiv) ist auch das Wort für „Datei“. Das galt schon im ganzen Katalog und
  wurde nicht geändert.

### ru

- `RestoreTip`: „Сначала копия проверяется“ → „Сначала проверяется резервная копия“, weil „копия“ allein
  nicht eindeutig war.
- `RestoreConfirmText`: „переносится в страховочную копию в той же родительской папке“ → „переносится как
  страховочная копия в ту же родительскую папку“.
- `BackupNewerVersion`: *знает* → *поддерживает*.
- *страховочная копия* ist ungewohnt, aber verständlich und klar von *резервная копия* verschieden. Bleibt.
  *Отмена* entspricht der Konvention unter Windows.

### pl

- *kopia bezpieczeństwa* → *kopia ochronna* in `RestoreTip` und `RestoreConfirmText` (siehe oben).
- `RestoreTip`: „Kopia jest najpierw sprawdzana“ → „Kopia zapasowa jest najpierw sprawdzana“.
- `RestoreConfirmText`: „przeniesione bez zmian do kopii bezpieczeństwa w tym samym folderze“ →
  „przeniesione bez zmian jako kopia ochronna do tego samego folderu nadrzędnego“.
- `BackupNewerVersion`: *zna* → *obsługuje*.
- *Anuluj* passt.

### tr

- `RestoreConfirmText`: „aynı üst klasördeki bir güvenlik kopyasına taşınır“ („in eine Sicherheitskopie
  verschoben“) → „güvenlik kopyası olarak aynı üst klasöre taşınır“.
- `BackupNewerVersion`: *bildiği* → *desteklediği*.
- Die Formulierungen „Etikett: {0}“ (`Restored`, `BackupNotABackup`, `RestoreTargetNotEmpty`) vermeiden
  Kasusendungen an Pfaden. Gut.
- Restzweifel: *güvenlik kopyası* wird gelegentlich auch für „Backup“ gebraucht. Der Katalog verwendet
  dafür aber durchgehend *yedek*, deshalb ist der Unterschied in der Oberfläche klar. Bleibt.
- *İptal* entspricht der Konvention unter Windows.

### zh

- `RestoreConfirmText`: „它会先原样移入同一上级文件夹中的安全副本“ (es wird in eine Sicherheitskopie
  hineinverschoben) → „它会先原样移到同一上级文件夹中，作为安全副本保留。“
- *备份* und *安全副本* sind klar unterscheidbar. *取消* und *替换* passen. Die Vollbreitenklammern
  sind richtig.

### ja

- `RestoreConfirmText`: „まず変更されないまま、同じ親フォルダー内の安全用コピーに移動されます“ →
  „まずそのままの状態で、安全用コピーとして同じ親フォルダー内に移動されます。“
- Für *安全用コピー* wäre *退避コピー* in der Fachsprache üblicher. Laien verstehen aber *安全用コピー*
  leichter, und es ist klar von *バックアップ* verschieden. Bleibt.
- *置き換える* als Schaltflächentext entspricht der macOS-Konvention für „Ersetzen“. *キャンセル* passt.
  Der halbbreite Doppelpunkt mit Leerzeichen entspricht dem Katalog.

### ko

- `RestoreConfirmText`: „같은 상위 폴더의 안전 사본으로 이동됩니다“ → „안전 사본으로서 같은 상위 폴더로
  이동됩니다“.
- Die Endungen *-십시오* entsprechen dem Katalog. Partikeln nach Platzhaltern stehen als *을(를)*,
  *은(는)*, *(으)로*. *백업* und *안전 사본* sind klar unterscheidbar. *취소* und *교체* passen.

### hi

- `RestoreConfirmText`: Die Zeitform ist jetzt durchgehend Futur, denn nach dem Bestätigen geschieht das
  erst noch: „मिटाया नहीं जाता … ले जाया जाता है“ → „मिटाया नहीं जाएगा … एक सुरक्षा प्रति के रूप में उसी
  पैरेंट फ़ोल्डर में ले जाया जाएगा“.
- `BackupNewerVersion`: „{1} तक जानता है“ → „{1} तक का समर्थन करता है“.
- Restzweifel: *रिस्टोर करें* ist ein Lehnwort. Windows auf Hindi sagt *पुनर्स्थापित करें*. Der Katalog
  verwendet aber durchgehend Lehnwörter (*बैकअप*, *आर्काइव*, *फ़ोल्डर*), deshalb bleibt es. *बदलें* (Titel und
  Schaltfläche) heißt sowohl „ändern“ als auch „ersetzen“. Der Rückfragetext („… से बदल दिया जाएगा“) macht
  die Bedeutung „ersetzen“ eindeutig. *प्रतिस्थापित करें* wäre genauer, aber steif. Bleibt.
- *सुरक्षा प्रति* und *बैकअप* sind klar unterscheidbar. *रद्द करें* passt.

### hbs

- *sigurnosna kopija* → *zaštitna kopija* in `RestoreTip` und `RestoreConfirmText` (siehe oben). Das war
  der schwerste Fehler dieser Runde.
- `RestoreTip`: „Kopija se prvo provjerava“ → „Rezervna kopija se prvo provjerava“.
- `RestoreConfirmText`: „premješta u sigurnosnu kopiju u istom nadređenom folderu“ → „premješta kao zaštitna
  kopija u isti nadređeni folder“.
- `BackupNewerVersion`: *poznaje* → *podržava*.
- *Odustani* ist der übliche Text für „Abbrechen“ im Kroatischen und Bosnischen (serbisch eher
  *Otkaži*). Das passt zur ijekavischen Grundlage des Katalogs (*bit će*, *mješovita*). Restzweifel: Für
  serbische Nutzer ist es ungewohnt, aber verständlich.

### ar

- `RestoreConfirmText`: „يُنقل أولًا دون تغيير إلى نسخة أمان“ (in eine Sicherheitskopie) → „يُنقل أولًا دون
  تغيير بوصفه نسخة أمان إلى المجلد الأب نفسه“.
- `BackupNewerVersion`: *يعرف* → *يدعم*.
- `#{0}` in `BackupDamagedOriginal` steht in U+2066 … U+2069 (geprüft). Die Pfade und Dateinamen in `{0}`
  isoliert der Code. Das arabische Komma „،“ wird verwendet. *نسخة احتياطية* und *نسخة أمان* sind klar
  unterscheidbar. *إلغاء* und *استبدال* passen.
- Restzweifel: Für das Profil verwendet der Katalog *ملف المستخدم* (aus `ReasonNoProfile`). In
  `BackupTip`/`BackedUp` steht es neben *الملفات الأصلية* („Originaldateien“) und könnte als „Datei des
  Nutzers“ gelesen werden. *ملف تعريف المستخدم* wäre eindeutiger. Ändern sollte man das dann aber in
  beiden Schlüsseln und in `ReasonNoProfile` zugleich, deshalb ist es hier nur vermerkt.

## Prüfergebnisse

- `python3 check_lang.py <code>` für alle 14 Sprachen: OK (Schlüssel, Platzhalter, Pluralformen).
- `dotnet test tests/MusicianTax.Desktop.Tests` (nach allen Änderungen, mit `LocalizationTests`,
  `ClippedTextTests` über alle Sprachen und `RestoreFlowTests`): bestanden, 23 von 23, 0 fehlgeschlagen.
- Per Suche geprüft: *copia de resguardo*, *kopia bezpieczeństwa* und *sigurnosna kopija* kommen in den
  Katalogen nicht mehr vor.
