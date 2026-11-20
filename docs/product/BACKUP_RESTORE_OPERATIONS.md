# 本機備份與還原操作手冊

備份包含敏感案件資料及文件。使用非雲端同步的私人目錄，並以作業系統磁碟加密保護；不要把金鑰與資料放在一起。本流程不執行任何雲端備份或外部 AI 呼叫。

## 儲存與格式

案件庫由 `CASE_DATABASE_PATH` 指定；文件根目錄固定為案件庫父目錄下的 `documents/`。預設備份目錄為同一父目錄的 `backups/`。

- v2 `workbench_cases-<UTC>-<random>.zip`：SQLite Online Backup 一致性快照、版本化清單，以及快照的案件目前 `documents` 中有儲存路徑的文件。備份會檢查每份文件的路徑、大小與 SHA-256，失敗不發布套件。未被目前案件參照的孤兒檔與歷史修訂內容不會被打包。
- 舊 v1 `.sqlite3`：僅含資料庫，不含文件位元組；仍可列出、驗證及還原資料庫。無論文件中繼資料是否有儲存路徑，均無法從 v1 備份還原文件內容。
- v2 清單的 `unavailable_documents` 列出沒有 `storage_path` 的舊文件中繼資料；這些內容並未備份或還原。清單中列出案件及文件 ID，亦屬敏感資料。

## 建立及檢查備份

已登入管理介面使用「建立備份」，或以已通過管理端點 Host、Origin、CSRF 與授權檢查的請求呼叫 `POST /api/admin/backup`；現在產生 v2 ZIP。只有實際使用 SQLite 的案件儲存可使用此端點，記憶體儲存會拒絕備份。回應 `integrity_check` 是對產生的套件進行完整性驗證，不代表已實際演練還原。`GET /api/admin/backup/status` 同時列出 v2 與舊 v1；清單中 `meta_readable` 僅表示可讀取元資料，不表示完整性驗證成功。

Python 維運命令（使用與後端相同的環境及 `CASE_DATABASE_PATH`）：

```bash
python -c "from backend.app.infrastructure.backup import backup_bundle; print(backup_bundle())"
```

若特別需要僅資料庫的舊格式：

```bash
python -c "from backend.app.infrastructure.backup import backup_database; print(backup_database())"
```

## 離線還原 v2

停止後端及所有使用資料庫的程序。備份須位於受信任備份目錄。準備 repository 外、已存在的私人父目錄，例如 `D:\recovery`；目標資料庫及 `documents` 目錄均不得存在，且不得存在目標資料庫 WAL、SHM 或 journal 側檔。不要自行刪除側檔。以下為 Windows 範例，請替換備份完整路徑：

```powershell
python -m backend.restore_cli --backup "D:\data\backups\workbench_cases-EXAMPLE.zip" --target "D:\recovery\workbench_cases.sqlite3" --document-root "D:\recovery\documents"
```

加入 `--yes` 可跳過互動確認。工具驗證整個 ZIP、資料庫完整性、快照參照和每份文件後，才建立全新目標；碰到已存在目標或任何不符即拒絕。CLI 明列無位元組的舊文件。若要以還原資料啟動應用，設定 `CASE_DATABASE_PATH` 為上列新資料庫：應用固定從該資料庫父目錄的 `documents` 讀取文件，因此 `--document-root` 必須選擇此位置。先在隔離環境核對案件、可用文件與缺失文件，再由授權人員決定後續處置；不要直接覆蓋正式資料。

## 離線還原 v1

舊格式維持原有行為（可覆蓋指定現有資料庫，並建立 `.pre-restore-*` 副本）；務必停止所有使用程序並保全主資料庫及側檔：

```powershell
python -m backend.restore_cli --backup "D:\data\backups\workbench_cases-EXAMPLE.sqlite3" --target "D:\recovery\legacy.sqlite3"
```

還原前，CLI 列出目前案件中所有文件的案件 ID 和文件 ID，並警告 v1 只還原資料庫、不還原任何文件位元組。清單包含有儲存路徑及只有舊中繼資料的文件，但不列出歷史修訂或孤兒檔；這些檔案也不在備份中。清單含敏感識別資料，應保護終端輸出。若無法讀取文件清單，CLI 會取消還原。

確認提示要求接受僅還原資料庫。輸入 `yes` 才繼續，拒絕或無法讀取輸入時不會還原。`--yes` 跳過互動確認，但仍會顯示相同的文件清單與警告，成功訊息也只表示資料庫已還原。使用此選項前，必須先確認可接受文件位元組無法由此備份還原；文件中繼資料不可視為文件已恢復。線上 `POST /api/admin/restore` 仍停用。

## 限制與驗收

SHA-256 可偵測意外損毀，但沒有簽章，無法證明備份未遭能修改整個套件者竄改。原子發布與不覆蓋依賴目的檔案系統支援硬連結；不支援時作業失敗。工具不能證明其他程序已停止，也未針對具備同一帳號權限、能同時竄改路徑的攻擊者提供完整競態防護。非預期系統斷電可能留下暫存或部分新目標；發生異常須保全資料並人工檢查，不可假定已自動回復。SQLCipher 備份還原需同一可用的密碼與驅動。正式案件還原、Windows 異常中斷與實際部署環境尚需授權人員以隔離合成資料驗證。
