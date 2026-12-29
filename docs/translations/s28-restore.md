# S28: Neue Texte für „Aus Sicherung wiederherstellen“

Datum: 2026-12-29. 21 neue Schlüssel in allen 14 Katalogen
(`src/MusicianTax.Desktop/Localization/Languages/*.json`), alle mit
`check_lang.py` und `LocalizationTests` geprüft; `ClippedTextTests` legt die Werkzeugleiste
und die neue Rückfrage (`ConfirmDialog`) in jeder Sprache aus, ohne abgeschnittenen Text.
Keiner der Texte enthält einen deutschen Steuerbegriff, daher keine Klammerbegriffe.
Platzhalter: Pfade und Dateinamen (`{0}`, `{2}` …), Belegzahlen als fertiger Text aus
`DocumentCount` (z. B. „5 Belege“) bzw. `DocumentCountUnknown`, Versionsnummern, eine
Belegnummer (`#{0}`). Zum Prüfen bitte vor allem: einheitliche Wörter für *Sicherung* (ZIP)
und *Sicherheitskopie* (der umbenannte alte Archivordner) – sie dürfen nicht dasselbe Wort sein;
Anrede wie im übrigen Katalog; Länge der Schaltflächen.

## Schlüssel (Bedeutung auf Deutsch)

| Schlüssel | Wo | Deutsch |
|---|---|---|
| `Restore` | Schaltfläche | Wiederherstellen… |
| `RestoreTip` | Tooltip | Stellt ein Archiv aus einer Sicherung (ZIP-Datei) wieder her. Die Sicherung wird zuerst geprüft; ein ersetztes Archiv bleibt als Sicherheitskopie erhalten. |
| `DialogRestore` | Dateidialog | Sicherung zum Wiederherstellen wählen |
| `DialogRestoreFilter` | Dateifilter | Sicherungen (ZIP) |
| `DialogRestoreTarget` | Ordnerdialog | Ordner für das wiederhergestellte Archiv (ein neuer oder leerer Ordner oder ein Archiv, das ersetzt wird) |
| `BusyCheckingBackup` | Statuszeile | Sicherung wird geprüft… |
| `BusyRestoring` | Statuszeile | Sicherung wird wiederhergestellt… |
| `RestoreConfirmTitle` | Rückfrage, Titel | Archiv ersetzen? |
| `RestoreConfirmText` | Rückfrage | Das Archiv in {0} ({1}) wird durch die Sicherung {2} ({3}) ersetzt. Das bisherige Archiv wird nicht gelöscht: Es wird zuerst unverändert als Sicherheitskopie in denselben übergeordneten Ordner verschoben. |
| `DocumentCountUnknown` | in der Rückfrage | Anzahl der Belege unbekannt |
| `RestoreReplace` | Schaltfläche | Ersetzen |
| `Cancel` | Schaltfläche | Abbrechen |
| `RestoreCancelled` | Statuszeile | Wiederherstellen abgebrochen; nichts wurde geändert. |
| `Restored` | Statuszeile | Sicherung {0} wiederhergestellt und geprüft: {1} in {2}. |
| `RestoredSafetyCopy` | Statuszeile | {0} Das bisherige Archiv liegt unverändert in {1}. |
| `RestoreFailed` | Statuszeile | Nicht wiederhergestellt, nichts wurde geändert: {0} |
| `BackupNotABackup` | Fehler | {0} ist keine Sicherung eines Archivs. |
| `BackupNewerVersion` | Fehler | Die Sicherung stammt aus einer neueren Version dieses Programms (Archivversion {0}; diese Version kennt bis {1}). Bitte aktualisieren Sie das Programm. |
| `BackupDamagedDatabase` | Fehler | Die Sicherung ist beschädigt: Ihre Datenbank besteht die Integritätsprüfung nicht. |
| `BackupDamagedOriginal` | Fehler | Die Sicherung ist beschädigt: Das Original von Beleg #{0} fehlt oder wurde verändert. |
| `RestoreTargetNotEmpty` | Fehler | {0} ist weder leer noch ein Archiv. Wählen Sie einen neuen oder leeren Ordner oder ein Archiv, das ersetzt werden soll. |

## Englisch (Quelle) (`en`)

| Schlüssel | Text |
|---|---|
| `Restore` | Restore… |
| `RestoreTip` | Restores an archive from a backup ZIP file. The backup is checked first; an archive that is replaced is kept as a safety copy. |
| `DialogRestore` | Choose the backup to restore |
| `DialogRestoreFilter` | Backups (ZIP) |
| `DialogRestoreTarget` | Folder for the restored archive (a new or empty folder, or an archive to replace) |
| `BusyCheckingBackup` | Checking the backup… |
| `BusyRestoring` | Restoring the backup… |
| `RestoreConfirmTitle` | Replace the archive? |
| `RestoreConfirmText` | The archive in {0} ({1}) will be replaced by the backup {2} ({3}). The current archive is not deleted: it is first moved, unchanged, to a safety copy in the same parent folder. |
| `DocumentCountUnknown` | number of documents unknown |
| `RestoreReplace` | Replace |
| `Cancel` | Cancel |
| `RestoreCancelled` | Restore cancelled; nothing was changed. |
| `Restored` | Backup {0} restored and checked: {1} in {2}. |
| `RestoredSafetyCopy` | {0} The previous archive is kept unchanged in {1}. |
| `RestoreFailed` | Not restored, nothing was changed: {0} |
| `BackupNotABackup` | {0} is not a backup of an archive. |
| `BackupNewerVersion` | The backup was made by a newer version of this program (archive version {0}; this version knows up to {1}). Please update the program. |
| `BackupDamagedDatabase` | The backup is damaged: its database fails the integrity check. |
| `BackupDamagedOriginal` | The backup is damaged: the original of document #{0} is missing or changed. |
| `RestoreTargetNotEmpty` | {0} is neither empty nor an archive. Choose a new or empty folder, or an archive to replace. |

## Französisch (`fr`)

*sauvegarde* = Sicherung (wie `Backup`), *copie de sécurité* = Sicherheitskopie; *justificatif* wie in `DocumentCount`; geschütztes Leerzeichen vor `:` `;` `?`; *vous*.

| Schlüssel | Text |
|---|---|
| `Restore` | Restaurer… |
| `RestoreTip` | Restaure une archive à partir d'une sauvegarde ZIP. La sauvegarde est d'abord vérifiée ; une archive remplacée est conservée comme copie de sécurité. |
| `DialogRestore` | Choisir la sauvegarde à restaurer |
| `DialogRestoreFilter` | Sauvegardes (ZIP) |
| `DialogRestoreTarget` | Dossier de l'archive restaurée (un dossier nouveau ou vide, ou une archive à remplacer) |
| `BusyCheckingBackup` | Vérification de la sauvegarde… |
| `BusyRestoring` | Restauration de la sauvegarde… |
| `RestoreConfirmTitle` | Remplacer l'archive ? |
| `RestoreConfirmText` | L'archive dans {0} ({1}) sera remplacée par la sauvegarde {2} ({3}). L'archive actuelle n'est pas supprimée : elle est d'abord déplacée, inchangée, vers une copie de sécurité dans le même dossier parent. |
| `DocumentCountUnknown` | nombre de justificatifs inconnu |
| `RestoreReplace` | Remplacer |
| `Cancel` | Annuler |
| `RestoreCancelled` | Restauration annulée ; rien n'a été modifié. |
| `Restored` | Sauvegarde {0} restaurée et vérifiée : {1} dans {2}. |
| `RestoredSafetyCopy` | {0} L'ancienne archive est conservée telle quelle dans {1}. |
| `RestoreFailed` | Restauration non effectuée, rien n'a été modifié : {0} |
| `BackupNotABackup` | {0} n'est pas une sauvegarde d'archive. |
| `BackupNewerVersion` | La sauvegarde a été créée par une version plus récente de ce programme (version d'archive {0} ; cette version connaît jusqu'à la {1}). Veuillez mettre à jour le programme. |
| `BackupDamagedDatabase` | La sauvegarde est endommagée : sa base de données échoue au contrôle d'intégrité. |
| `BackupDamagedOriginal` | La sauvegarde est endommagée : l'original du justificatif #{0} manque ou a été modifié. |
| `RestoreTargetNotEmpty` | {0} n'est ni vide ni une archive. Choisissez un dossier nouveau ou vide, ou une archive à remplacer. |

## Italienisch (`it`)

*backup* wie in `Backup`; *copia di sicurezza*; unpersönlicher Infinitiv bei Aufforderungen („Aggiornare“, „Scegliere“), weil der Katalog sonst kurze Befehlsformen nutzt; bei `RestoreTargetNotEmpty` „La cartella {0}“, damit „vuota“ nicht mit dem Pfad kongruieren muss.

| Schlüssel | Text |
|---|---|
| `Restore` | Ripristina… |
| `RestoreTip` | Ripristina un archivio da un file ZIP di backup. Il backup viene prima verificato; un archivio sostituito viene conservato come copia di sicurezza. |
| `DialogRestore` | Scegli il backup da ripristinare |
| `DialogRestoreFilter` | Backup (ZIP) |
| `DialogRestoreTarget` | Cartella per l'archivio ripristinato (una cartella nuova o vuota, oppure un archivio da sostituire) |
| `BusyCheckingBackup` | Verifica del backup… |
| `BusyRestoring` | Ripristino del backup… |
| `RestoreConfirmTitle` | Sostituire l'archivio? |
| `RestoreConfirmText` | L'archivio in {0} ({1}) sarà sostituito dal backup {2} ({3}). L'archivio attuale non viene eliminato: prima viene spostato, invariato, in una copia di sicurezza nella stessa cartella superiore. |
| `DocumentCountUnknown` | numero di documenti sconosciuto |
| `RestoreReplace` | Sostituisci |
| `Cancel` | Annulla |
| `RestoreCancelled` | Ripristino annullato; non è stato modificato nulla. |
| `Restored` | Backup {0} ripristinato e verificato: {1} in {2}. |
| `RestoredSafetyCopy` | {0} L'archivio precedente è conservato invariato in {1}. |
| `RestoreFailed` | Ripristino non eseguito, non è stato modificato nulla: {0} |
| `BackupNotABackup` | {0} non è un backup di un archivio. |
| `BackupNewerVersion` | Il backup è stato creato da una versione più recente di questo programma (versione dell'archivio {0}; questa versione conosce fino alla {1}). Aggiornare il programma. |
| `BackupDamagedDatabase` | Il backup è danneggiato: il suo database non supera il controllo di integrità. |
| `BackupDamagedOriginal` | Il backup è danneggiato: l'originale del documento #{0} manca o è stato modificato. |
| `RestoreTargetNotEmpty` | La cartella {0} non è vuota e non è un archivio. Scegliere una cartella nuova o vuota, oppure un archivio da sostituire. |

## Spanisch (`es`)

*copia de seguridad* = Sicherung; für die Sicherheitskopie bewusst *copia de resguardo*, damit sie sich von der Sicherung unterscheidet; *archivo* = Archiv (wie im Katalog); *usted*.

| Schlüssel | Text |
|---|---|
| `Restore` | Restaurar… |
| `RestoreTip` | Restaura un archivo a partir de una copia de seguridad ZIP. Primero se comprueba la copia; un archivo reemplazado se conserva como copia de resguardo. |
| `DialogRestore` | Elegir la copia de seguridad que restaurar |
| `DialogRestoreFilter` | Copias de seguridad (ZIP) |
| `DialogRestoreTarget` | Carpeta para el archivo restaurado (una carpeta nueva o vacía, o un archivo que reemplazar) |
| `BusyCheckingBackup` | Comprobando la copia de seguridad… |
| `BusyRestoring` | Restaurando la copia de seguridad… |
| `RestoreConfirmTitle` | ¿Reemplazar el archivo? |
| `RestoreConfirmText` | El archivo de {0} ({1}) se reemplazará por la copia de seguridad {2} ({3}). El archivo actual no se elimina: antes se mueve, sin cambios, a una copia de resguardo en la misma carpeta superior. |
| `DocumentCountUnknown` | número de comprobantes desconocido |
| `RestoreReplace` | Reemplazar |
| `Cancel` | Cancelar |
| `RestoreCancelled` | Restauración cancelada; no se ha cambiado nada. |
| `Restored` | Copia de seguridad {0} restaurada y comprobada: {1} en {2}. |
| `RestoredSafetyCopy` | {0} El archivo anterior se conserva sin cambios en {1}. |
| `RestoreFailed` | No se ha restaurado nada ni se ha cambiado nada: {0} |
| `BackupNotABackup` | {0} no es una copia de seguridad de un archivo. |
| `BackupNewerVersion` | La copia de seguridad se creó con una versión más reciente de este programa (versión del archivo {0}; esta versión conoce hasta la {1}). Actualice el programa. |
| `BackupDamagedDatabase` | La copia de seguridad está dañada: su base de datos no supera la comprobación de integridad. |
| `BackupDamagedOriginal` | La copia de seguridad está dañada: falta el original del comprobante #{0} o se ha modificado. |
| `RestoreTargetNotEmpty` | La carpeta {0} no está vacía ni es un archivo. Elija una carpeta nueva o vacía, o un archivo que reemplazar. |

## Russisch (`ru`)

*резервная копия* = Sicherung, *страховочная копия* = Sicherheitskopie; *вы*-Form.

| Schlüssel | Text |
|---|---|
| `Restore` | Восстановить… |
| `RestoreTip` | Восстанавливает архив из резервной копии (ZIP-файла). Сначала копия проверяется; заменяемый архив сохраняется как страховочная копия. |
| `DialogRestore` | Выберите резервную копию для восстановления |
| `DialogRestoreFilter` | Резервные копии (ZIP) |
| `DialogRestoreTarget` | Папка для восстановленного архива (новая или пустая папка либо архив, который будет заменён) |
| `BusyCheckingBackup` | Проверка резервной копии… |
| `BusyRestoring` | Восстановление из резервной копии… |
| `RestoreConfirmTitle` | Заменить архив? |
| `RestoreConfirmText` | Архив в {0} ({1}) будет заменён резервной копией {2} ({3}). Текущий архив не удаляется: сначала он без изменений переносится в страховочную копию в той же родительской папке. |
| `DocumentCountUnknown` | число документов неизвестно |
| `RestoreReplace` | Заменить |
| `Cancel` | Отмена |
| `RestoreCancelled` | Восстановление отменено; ничего не изменено. |
| `Restored` | Резервная копия {0} восстановлена и проверена: {1} в {2}. |
| `RestoredSafetyCopy` | {0} Прежний архив без изменений сохранён в {1}. |
| `RestoreFailed` | Не восстановлено, ничего не изменено: {0} |
| `BackupNotABackup` | {0} — не резервная копия архива. |
| `BackupNewerVersion` | Резервная копия создана более новой версией этой программы (версия архива {0}; эта версия знает версии до {1}). Обновите программу. |
| `BackupDamagedDatabase` | Резервная копия повреждена: её база данных не проходит проверку целостности. |
| `BackupDamagedOriginal` | Резервная копия повреждена: оригинал документа #{0} отсутствует или изменён. |
| `RestoreTargetNotEmpty` | Папка {0} не пуста и не является архивом. Выберите новую или пустую папку либо архив для замены. |

## Polnisch (`pl`)

*kopia zapasowa* = Sicherung, *kopia bezpieczeństwa* = Sicherheitskopie; Imperativ wie im übrigen Katalog.

| Schlüssel | Text |
|---|---|
| `Restore` | Przywróć… |
| `RestoreTip` | Przywraca archiwum z kopii zapasowej (pliku ZIP). Kopia jest najpierw sprawdzana; zastępowane archiwum zostaje zachowane jako kopia bezpieczeństwa. |
| `DialogRestore` | Wybierz kopię zapasową do przywrócenia |
| `DialogRestoreFilter` | Kopie zapasowe (ZIP) |
| `DialogRestoreTarget` | Folder na przywrócone archiwum (nowy lub pusty folder albo archiwum do zastąpienia) |
| `BusyCheckingBackup` | Sprawdzanie kopii zapasowej… |
| `BusyRestoring` | Przywracanie kopii zapasowej… |
| `RestoreConfirmTitle` | Zastąpić archiwum? |
| `RestoreConfirmText` | Archiwum w {0} ({1}) zostanie zastąpione kopią zapasową {2} ({3}). Obecne archiwum nie zostanie usunięte: najpierw zostanie przeniesione bez zmian do kopii bezpieczeństwa w tym samym folderze nadrzędnym. |
| `DocumentCountUnknown` | liczba dokumentów nieznana |
| `RestoreReplace` | Zastąp |
| `Cancel` | Anuluj |
| `RestoreCancelled` | Przywracanie anulowano; nic nie zostało zmienione. |
| `Restored` | Kopia zapasowa {0} przywrócona i sprawdzona: {1} w {2}. |
| `RestoredSafetyCopy` | {0} Poprzednie archiwum zachowano bez zmian w {1}. |
| `RestoreFailed` | Nie przywrócono, nic nie zostało zmienione: {0} |
| `BackupNotABackup` | {0} nie jest kopią zapasową archiwum. |
| `BackupNewerVersion` | Kopia zapasowa pochodzi z nowszej wersji tego programu (wersja archiwum {0}; ta wersja zna wersje do {1}). Zaktualizuj program. |
| `BackupDamagedDatabase` | Kopia zapasowa jest uszkodzona: jej baza danych nie przechodzi kontroli integralności. |
| `BackupDamagedOriginal` | Kopia zapasowa jest uszkodzona: brak oryginału dokumentu #{0} lub został on zmieniony. |
| `RestoreTargetNotEmpty` | Folder {0} nie jest pusty ani nie jest archiwum. Wybierz nowy lub pusty folder albo archiwum do zastąpienia. |

## Chinesisch (`zh`)

档案库 = Archiv, 备份 = Sicherung, 安全副本 = Sicherheitskopie; Vollbreiten-Klammern und -Satzzeichen.

| Schlüssel | Text |
|---|---|
| `Restore` | 恢复… |
| `RestoreTip` | 从备份 ZIP 文件恢复档案库。先检查备份；被替换的档案库会保留为安全副本。 |
| `DialogRestore` | 选择要恢复的备份 |
| `DialogRestoreFilter` | 备份（ZIP） |
| `DialogRestoreTarget` | 恢复后档案库所在的文件夹（新的或空的文件夹，或要替换的档案库） |
| `BusyCheckingBackup` | 正在检查备份… |
| `BusyRestoring` | 正在恢复备份… |
| `RestoreConfirmTitle` | 替换档案库？ |
| `RestoreConfirmText` | {0} 中的档案库（{1}）将被备份 {2}（{3}）替换。当前档案库不会被删除：它会先原样移入同一上级文件夹中的安全副本。 |
| `DocumentCountUnknown` | 单据数量未知 |
| `RestoreReplace` | 替换 |
| `Cancel` | 取消 |
| `RestoreCancelled` | 已取消恢复，未做任何更改。 |
| `Restored` | 备份 {0} 已恢复并通过检查：{1}，位于 {2}。 |
| `RestoredSafetyCopy` | {0} 原档案库原样保留在 {1}。 |
| `RestoreFailed` | 未恢复，未做任何更改：{0} |
| `BackupNotABackup` | {0} 不是档案库的备份。 |
| `BackupNewerVersion` | 该备份由本程序的较新版本创建（档案库版本 {0}；本版本最高支持 {1}）。请更新程序。 |
| `BackupDamagedDatabase` | 备份已损坏：其数据库未通过完整性检查。 |
| `BackupDamagedOriginal` | 备份已损坏：单据 #{0} 的原件缺失或已被更改。 |
| `RestoreTargetNotEmpty` | {0} 既不是空文件夹，也不是档案库。请选择新的或空的文件夹，或要替换的档案库。 |

## Japanisch (`ja`)

アーカイブ, バックアップ, 安全用コピー; Vollbreiten-Klammern; `Restored` umgestellt („Sicherung {0} nach {2} wiederhergestellt und geprüft ({1})“).

| Schlüssel | Text |
|---|---|
| `Restore` | 復元… |
| `RestoreTip` | バックアップのZIPファイルからアーカイブを復元します。最初にバックアップを検査し、置き換えられるアーカイブは安全用コピーとして残します。 |
| `DialogRestore` | 復元するバックアップを選択 |
| `DialogRestoreFilter` | バックアップ（ZIP） |
| `DialogRestoreTarget` | 復元先のフォルダー（新しいフォルダーか空のフォルダー、または置き換えるアーカイブ） |
| `BusyCheckingBackup` | バックアップを検査しています… |
| `BusyRestoring` | バックアップを復元しています… |
| `RestoreConfirmTitle` | アーカイブを置き換えますか？ |
| `RestoreConfirmText` | {0} のアーカイブ（{1}）をバックアップ {2}（{3}）で置き換えます。現在のアーカイブは削除されません。まず変更されないまま、同じ親フォルダー内の安全用コピーに移動されます。 |
| `DocumentCountUnknown` | 書類数不明 |
| `RestoreReplace` | 置き換える |
| `Cancel` | キャンセル |
| `RestoreCancelled` | 復元を取り消しました。何も変更されていません。 |
| `Restored` | バックアップ {0} を {2} に復元し、検査しました（{1}）。 |
| `RestoredSafetyCopy` | {0} 以前のアーカイブは {1} にそのまま残っています。 |
| `RestoreFailed` | 復元されませんでした。何も変更されていません: {0} |
| `BackupNotABackup` | {0} はアーカイブのバックアップではありません。 |
| `BackupNewerVersion` | このバックアップは、このプログラムの新しいバージョンで作成されています（アーカイブのバージョン {0}、このバージョンは {1} まで対応）。プログラムを更新してください。 |
| `BackupDamagedDatabase` | バックアップが破損しています: データベースが整合性チェックに合格しません。 |
| `BackupDamagedOriginal` | バックアップが破損しています: 書類 #{0} の原本がないか、変更されています。 |
| `RestoreTargetNotEmpty` | {0} は空のフォルダーでもアーカイブでもありません。新しいフォルダーか空のフォルダー、または置き換えるアーカイブを選択してください。 |

## Koreanisch (`ko`)

보관함 = Archiv, 백업 = Sicherung, 안전 사본 = Sicherheitskopie; Partikel nach Platzhaltern als 을(를)/은(는)/(으)로 wie im Katalog; höfliche Form -십시오.

| Schlüssel | Text |
|---|---|
| `Restore` | 복원… |
| `RestoreTip` | 백업 ZIP 파일에서 보관함을 복원합니다. 먼저 백업을 검사하며, 교체되는 보관함은 안전 사본으로 보존됩니다. |
| `DialogRestore` | 복원할 백업 선택 |
| `DialogRestoreFilter` | 백업 (ZIP) |
| `DialogRestoreTarget` | 복원할 보관함의 폴더 (새 폴더 또는 빈 폴더, 또는 교체할 보관함) |
| `BusyCheckingBackup` | 백업을 검사하는 중… |
| `BusyRestoring` | 백업을 복원하는 중… |
| `RestoreConfirmTitle` | 보관함을 교체하시겠습니까? |
| `RestoreConfirmText` | {0}의 보관함({1})이 백업 {2}({3})(으)로 교체됩니다. 현재 보관함은 삭제되지 않으며, 먼저 변경 없이 같은 상위 폴더의 안전 사본으로 이동됩니다. |
| `DocumentCountUnknown` | 서류 수 알 수 없음 |
| `RestoreReplace` | 교체 |
| `Cancel` | 취소 |
| `RestoreCancelled` | 복원을 취소했습니다. 아무것도 변경되지 않았습니다. |
| `Restored` | 백업 {0}을(를) 복원하고 검사했습니다: {2}에 {1}. |
| `RestoredSafetyCopy` | {0} 이전 보관함은 {1}에 변경 없이 보존되어 있습니다. |
| `RestoreFailed` | 복원되지 않았으며 아무것도 변경되지 않았습니다: {0} |
| `BackupNotABackup` | {0}은(는) 보관함의 백업이 아닙니다. |
| `BackupNewerVersion` | 이 백업은 이 프로그램의 더 새로운 버전으로 만들어졌습니다 (보관함 버전 {0}, 이 버전은 {1}까지 지원). 프로그램을 업데이트하십시오. |
| `BackupDamagedDatabase` | 백업이 손상되었습니다: 데이터베이스가 무결성 검사를 통과하지 못합니다. |
| `BackupDamagedOriginal` | 백업이 손상되었습니다: 서류 #{0}의 원본이 없거나 변경되었습니다. |
| `RestoreTargetNotEmpty` | {0}은(는) 빈 폴더도 보관함도 아닙니다. 새 폴더 또는 빈 폴더, 또는 교체할 보관함을 선택하십시오. |

## Hindi (`hi`)

„रिस्टोर“ als Lehnwort wie „बैकअप“ im Katalog; सुरक्षा प्रति = Sicherheitskopie.

| Schlüssel | Text |
|---|---|
| `Restore` | रिस्टोर करें… |
| `RestoreTip` | बैकअप ZIP फ़ाइल से आर्काइव रिस्टोर करता है। पहले बैकअप की जाँच होती है; बदला जाने वाला आर्काइव सुरक्षा प्रति के रूप में रखा जाता है। |
| `DialogRestore` | रिस्टोर करने के लिए बैकअप चुनें |
| `DialogRestoreFilter` | बैकअप (ZIP) |
| `DialogRestoreTarget` | रिस्टोर किए गए आर्काइव का फ़ोल्डर (नया या खाली फ़ोल्डर, या बदला जाने वाला आर्काइव) |
| `BusyCheckingBackup` | बैकअप की जाँच हो रही है… |
| `BusyRestoring` | बैकअप रिस्टोर हो रहा है… |
| `RestoreConfirmTitle` | आर्काइव बदलें? |
| `RestoreConfirmText` | {0} में मौजूद आर्काइव ({1}) को बैकअप {2} ({3}) से बदल दिया जाएगा। मौजूदा आर्काइव मिटाया नहीं जाता: पहले उसे बिना बदलाव के उसी पैरेंट फ़ोल्डर में एक सुरक्षा प्रति के रूप में ले जाया जाता है। |
| `DocumentCountUnknown` | दस्तावेज़ों की संख्या अज्ञात |
| `RestoreReplace` | बदलें |
| `Cancel` | रद्द करें |
| `RestoreCancelled` | रिस्टोर रद्द किया गया; कुछ भी नहीं बदला। |
| `Restored` | बैकअप {0} रिस्टोर किया गया और जाँचा गया: {2} में {1}। |
| `RestoredSafetyCopy` | {0} पिछला आर्काइव बिना बदलाव के {1} में रखा गया है। |
| `RestoreFailed` | रिस्टोर नहीं हुआ, कुछ भी नहीं बदला: {0} |
| `BackupNotABackup` | {0} किसी आर्काइव का बैकअप नहीं है। |
| `BackupNewerVersion` | यह बैकअप इस प्रोग्राम के नए संस्करण से बनाया गया है (आर्काइव संस्करण {0}; यह संस्करण {1} तक जानता है)। कृपया प्रोग्राम अपडेट करें। |
| `BackupDamagedDatabase` | बैकअप क्षतिग्रस्त है: इसका डेटाबेस अखंडता जाँच में विफल है। |
| `BackupDamagedOriginal` | बैकअप क्षतिग्रस्त है: दस्तावेज़ #{0} की मूल फ़ाइल गायब है या बदली गई है। |
| `RestoreTargetNotEmpty` | {0} न तो खाली है, न ही आर्काइव। कोई नया या खाली फ़ोल्डर, या बदला जाने वाला आर्काइव चुनें। |

## Türkisch (`tr`)

„Etikett: {0}“-Form wegen der Suffixe nach Platzhaltern (CONTRIBUTING); daher Satzbau in `RestoreConfirmText`, `Restored`, `BackupNotABackup`, `RestoreTargetNotEmpty` umgestellt; *güvenlik kopyası* = Sicherheitskopie.

| Schlüssel | Text |
|---|---|
| `Restore` | Geri yükle… |
| `RestoreTip` | Bir arşivi yedek ZIP dosyasından geri yükler. Önce yedek denetlenir; yerine yedek konan arşiv bir güvenlik kopyası olarak saklanır. |
| `DialogRestore` | Geri yüklenecek yedeği seçin |
| `DialogRestoreFilter` | Yedekler (ZIP) |
| `DialogRestoreTarget` | Geri yüklenen arşivin klasörü (yeni veya boş bir klasör ya da değiştirilecek bir arşiv) |
| `BusyCheckingBackup` | Yedek denetleniyor… |
| `BusyRestoring` | Yedek geri yükleniyor… |
| `RestoreConfirmTitle` | Arşiv değiştirilsin mi? |
| `RestoreConfirmText` | Değiştirilecek arşiv: {0} ({1}). Yerine gelecek yedek: {2} ({3}). Mevcut arşiv silinmez: önce hiç değiştirilmeden aynı üst klasördeki bir güvenlik kopyasına taşınır. |
| `DocumentCountUnknown` | belge sayısı bilinmiyor |
| `RestoreReplace` | Değiştir |
| `Cancel` | İptal |
| `RestoreCancelled` | Geri yükleme iptal edildi; hiçbir şey değiştirilmedi. |
| `Restored` | Yedek geri yüklendi ve denetlendi: {0}. Arşiv: {2} ({1}). |
| `RestoredSafetyCopy` | {0} Önceki arşiv değiştirilmeden saklanıyor: {1}. |
| `RestoreFailed` | Geri yüklenmedi, hiçbir şey değiştirilmedi: {0} |
| `BackupNotABackup` | Bu dosya bir arşiv yedeği değil: {0}. |
| `BackupNewerVersion` | Yedek, bu programın daha yeni bir sürümüyle oluşturulmuş (arşiv sürümü: {0}; bu sürümün bildiği en yüksek: {1}). Lütfen programı güncelleyin. |
| `BackupDamagedDatabase` | Yedek bozuk: veritabanı bütünlük denetiminden geçemiyor. |
| `BackupDamagedOriginal` | Yedek bozuk: #{0} numaralı belgenin orijinali eksik veya değiştirilmiş. |
| `RestoreTargetNotEmpty` | Klasör ne boş ne de bir arşiv: {0}. Yeni veya boş bir klasör ya da değiştirilecek bir arşiv seçin. |

## Bosnisch/Kroatisch/Serbisch (`hbs`)

„Obnovi…“ statt „Vrati…“ (das als „Rückgängig“ missverstanden werden kann); *rezervna kopija* = Sicherung, *sigurnosna kopija* = Sicherheitskopie; ijekavisch wie der Katalog; *folder* wie im Katalog.

| Schlüssel | Text |
|---|---|
| `Restore` | Obnovi… |
| `RestoreTip` | Obnavlja arhivu iz rezervne kopije (ZIP datoteke). Kopija se prvo provjerava; zamijenjena arhiva čuva se kao sigurnosna kopija. |
| `DialogRestore` | Odaberite rezervnu kopiju za obnovu |
| `DialogRestoreFilter` | Rezervne kopije (ZIP) |
| `DialogRestoreTarget` | Folder za obnovljenu arhivu (novi ili prazan folder ili arhiva koja se zamjenjuje) |
| `BusyCheckingBackup` | Provjera rezervne kopije… |
| `BusyRestoring` | Obnova iz rezervne kopije… |
| `RestoreConfirmTitle` | Zamijeniti arhivu? |
| `RestoreConfirmText` | Arhiva u {0} ({1}) bit će zamijenjena rezervnom kopijom {2} ({3}). Trenutna arhiva se ne briše: prvo se nepromijenjena premješta u sigurnosnu kopiju u istom nadređenom folderu. |
| `DocumentCountUnknown` | broj dokumenata nepoznat |
| `RestoreReplace` | Zamijeni |
| `Cancel` | Odustani |
| `RestoreCancelled` | Obnova otkazana; ništa nije promijenjeno. |
| `Restored` | Rezervna kopija {0} obnovljena i provjerena: {1} u {2}. |
| `RestoredSafetyCopy` | {0} Prethodna arhiva čuva se nepromijenjena u {1}. |
| `RestoreFailed` | Nije obnovljeno, ništa nije promijenjeno: {0} |
| `BackupNotABackup` | {0} nije rezervna kopija arhive. |
| `BackupNewerVersion` | Rezervnu kopiju napravila je novija verzija ovog programa (verzija arhive {0}; ova verzija poznaje do {1}). Ažurirajte program. |
| `BackupDamagedDatabase` | Rezervna kopija je oštećena: njena baza podataka ne prolazi provjeru integriteta. |
| `BackupDamagedOriginal` | Rezervna kopija je oštećena: original dokumenta #{0} nedostaje ili je izmijenjen. |
| `RestoreTargetNotEmpty` | Folder {0} nije prazan, a nije ni arhiva. Odaberite novi ili prazan folder ili arhivu koju treba zamijeniti. |

## Arabisch (`ar`)

نسخة احتياطية = Sicherung, نسخة أمان = Sicherheitskopie; arabische Satzzeichen (، ؟); `#{0}` in `\u2066 … \u2069` (CONTRIBUTING); Pfade und Zahlen in `{0}` isoliert `Localizer.Format` selbst.

| Schlüssel | Text |
|---|---|
| `Restore` | استعادة… |
| `RestoreTip` | يستعيد أرشيفًا من ملف ZIP للنسخة الاحتياطية. تُفحص النسخة الاحتياطية أولًا، ويُحتفظ بالأرشيف المستبدَل نسخةَ أمان. |
| `DialogRestore` | اختيار النسخة الاحتياطية المراد استعادتها |
| `DialogRestoreFilter` | نسخ احتياطية (ZIP) |
| `DialogRestoreTarget` | مجلد الأرشيف المستعاد (مجلد جديد أو فارغ، أو أرشيف سيُستبدل) |
| `BusyCheckingBackup` | جارٍ فحص النسخة الاحتياطية… |
| `BusyRestoring` | جارٍ استعادة النسخة الاحتياطية… |
| `RestoreConfirmTitle` | استبدال الأرشيف؟ |
| `RestoreConfirmText` | سيُستبدل الأرشيف الموجود في {0} ({1}) بالنسخة الاحتياطية {2} ({3}). لا يُحذف الأرشيف الحالي، بل يُنقل أولًا دون تغيير إلى نسخة أمان في المجلد الأب نفسه. |
| `DocumentCountUnknown` | عدد المستندات غير معروف |
| `RestoreReplace` | استبدال |
| `Cancel` | إلغاء |
| `RestoreCancelled` | أُلغيت الاستعادة، ولم يتغيّر شيء. |
| `Restored` | استُعيدت النسخة الاحتياطية {0} وفُحصت: {1} في {2}. |
| `RestoredSafetyCopy` | {0} الأرشيف السابق محفوظ دون تغيير في {1}. |
| `RestoreFailed` | لم تتم الاستعادة، ولم يتغيّر شيء: {0} |
| `BackupNotABackup` | {0} ليس نسخة احتياطية لأرشيف. |
| `BackupNewerVersion` | أُنشئت النسخة الاحتياطية بإصدار أحدث من هذا البرنامج (إصدار الأرشيف {0}، وهذا الإصدار يعرف حتى {1}). يُرجى تحديث البرنامج. |
| `BackupDamagedDatabase` | النسخة الاحتياطية تالفة: قاعدة بياناتها لا تجتاز فحص السلامة. |
| `BackupDamagedOriginal` | النسخة الاحتياطية تالفة: الملف الأصلي للمستند \u2066#{0}\u2069 مفقود أو مُعدَّل. |
| `RestoreTargetNotEmpty` | {0} ليس مجلدًا فارغًا وليس أرشيفًا. اختر مجلدًا جديدًا أو فارغًا، أو أرشيفًا لاستبداله. |
