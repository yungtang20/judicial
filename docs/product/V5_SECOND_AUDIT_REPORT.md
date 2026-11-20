# judicial3 v5 MVP A–C 第二輪獨立技術驗收報告

**稽核日期：** 2026-11-03  
**稽核基準 Commit：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**目前分支：** `refactor/local-first-product-plan-v0.5`  
**HEAD：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**稽核範圍：** P0（備份還原流程、本機 API 安全、SQLCipher 加密）、P1（程序重啟測試、備份一致性）、P2（跨平台資料目錄）

---

## 1. Git 狀態與統計對帳

| 項目 | 結果 |
|------|------|
| Branch | `refactor/local-first-product-plan-v0.5` |
| HEAD | `607156b0a80945825a7668593146a486cd7a8bc2`（與基準相同） |
| 修改檔案數 | 12 個 |
| 未追蹤新增檔案數 | 4 個 |
| Staged 檔案數 | 0 |
| `git diff --stat` | 564 insertions, 66 deletions (12 files) |
| `git diff --check` | 通過（無尾隨空白） |
| 未 commit、未 push | 是 |

修改檔案：README.md、TODO.md、config.py、main.py、main_routes_get.py、main_routes_post.py、test_phase1_ac_core.py、DATABASE_SCHEMA.md、app.js、index.html、project-management/README.md、backup.py  
未追蹤新檔案：test_backup_restore.py、BACKUP_RESTORE_OPERATIONS.md、V5_IMPLEMENTATION_AUDIT.md、judicial3_PRODUCT_PLAN_v0.5.md

**文件存在性確認：**
- `docs/product/V5_IMPLEMENTATION_AUDIT.md`：存在 ✅
- `docs/product/BACKUP_RESTORE_OPERATIONS.md`：存在 ✅

---

## 2. P0：Windows 備份還原流程

### 2.1 實際檢查結果

| 檢查項目 | 狀態 | 證據 |
|---------|------|------|
| `POST /api/admin/restore` 端點存在 | PASS | `main_routes_post.py:72-112` |
| 還原前 `validate_backup_file`（完整性 + 版本相容性） | PASS | `backup.py:290-316` |
| 還原前 `.pre-restore-*` 備份副本建立 | PASS | `backup.py:319-324` |
| 並存還原（`.restore-tmp` 後 `os.replace`） | PASS | `backup.py:327-346` |
| Windows `os.replace` 檔案鎖定錯誤處理 | PASS | `backup.py:339-345` |
| 還原後需重新啟動 Backend | PASS | API 回應訊息：`請重新啟動服務以載入還原後的資料` |
| 備份失敗/還原失敗時原始資料不遺失 | PASS | 獨立測試 `test_restore_corrupted_backup_keeps_original` 等通過 |

### 2.2 關鍵發現：Backend 運作中呼叫還原 API

**問題：** `/api/admin/restore` 由正在運行的 Backend 提供。`restore_database` 中的 `os.replace(dest)` 會嘗試替換正被 Backend 連線佔用的資料庫檔案。

**Windows 行為：** 在 Windows 上，若資料庫檔案被其他程序（如 Backend）開啟，`os.replace` 會拋出 `PermissionError`，被捕捉後拋出 `BackupError`：「無法替換目標資料庫：檔案可能正被其他程序（如後端服務）佔用。請先停止後端服務再進行還原。」

**結論：** Backend 運作中呼叫還原 API，**不會成功完成替換**。使用者必須先停止 Backend 服務，再呼叫還原 API（或透過獨立 CLI 工具），還原完成後重新啟動 Backend。

### 2.3 正式還原流程建議

1. 停止 Backend 服務（關閉所有資料庫連線）。
2. 呼叫 `POST /api/admin/restore` 並提供 `backup_path`。
3. 系統驗證備份檔完整性與版本相容性。
4. 建立 `.pre-restore-*` 備份副本。
5. 將備份複製到 `.restore-tmp` 並執行 `integrity_check`。
6. `os.replace` 替換目標資料庫。
7. 重新啟動 Backend 服務。
8. 驗證 `GET /api/health` 與案件資料。

---

## 3. P0：本機 API 安全

### 3.1 管理 API 安全檢查結果

| 檢查項目 | 狀態 | 證據 |
|---------|------|------|
| Host Header 檢查 | FAIL | `main_routes_post.py`、`main_routes_get.py` 中無 `require_same_origin` / `verify_csrf` / Origin / Host 檢查 |
| Origin 驗證 | FAIL | 同上 |
| 跨來源 POST 防護 | FAIL | 同上 |
| CSRF 防護 | FAIL | 同上 |
| CORS 開放 | PASS | `_json` 方法無 `Access-Control-Allow-Origin` |
| DNS Rebinding 防護 | NOT_VERIFIED | 後端僅綁定 127.0.0.1，但無 Host/Origin 檢查 |
| 還原檔案僅限允許本機目錄 | FAIL | `restore_database` 接受任意 `Path`，無目錄白名單 |
| `../` 路徑穿越防護 | FAIL | `restore_database` 無路徑穿越檢查 |
| 符號連結及特殊檔案 | FAIL | `backup_database`、`restore_database` 無 `is_symlink` 檢查 |
| 檔案大小限制 | PARTIAL_PASS | `MAX_BODY_BYTES = 256_000`（請求本文），但備份/還原檔案大小無額外限制 |
| 任意本機檔案讀取 | FAIL | `restore_database` 可讀取任何路徑的檔案 |
| 管理操作身分驗證 | PASS | `AUTH_REQUIRED=true` 預設，需 Bearer Token |

### 3.2 重大安全風險

1. **管理 API 無 Origin/Host/CSRF 防護**：`/api/admin/backup`、`/api/admin/restore`、`/api/admin/backup/status` 僅透過路徑字串比對分派，無來源驗證。若攻擊者誘使用戶在本機瀏覽器發送跨來源 POST，且 `AUTH_REQUIRED` 為 false 或 Token 已洩漏，可觸發備份/還原操作。

2. **`restore_database` 無備份檔目錄白名單**：接受任何絕對或相對路徑，可能讀取系統敏感檔案（如 `C:/Windows/System32/config/SAM`）。

3. **無符號連結檢查**：備份來源與目標未檢查是否為符號連結，可能被利用讀取/寫入非預期位置。

### 3.3 建議修正

- 新增 `require_same_origin` 與 `verify_csrf` 檢查於管理路由。
- 為 `restore_database` 新增備份檔目錄白名單（僅允許 `default_backup_dir()` 及使用者明確指定的受信任目錄）。
- 新增 `is_symlink` 檢查於備份來源與目標路徑。
- 新增備份檔案大小上限檢查。

---

## 4. P0：SQLCipher 實際加密驗證

### 4.1 實際檢查結果

| 檢查項目 | 狀態 | 證據 |
|---------|------|------|
| Python SQLite 套件 | 標準 `sqlite3` | `db_connect.py:53-55` |
| SQLCipher 函式庫 | `pysqlcipher3`（選用） | `db_connect.py:34` |
| `CASE_DB_PASSPHRASE` 作用於連線 | 條件成立時 | `db_connect.py:40-44` |
| 錯誤密碼辨識 | 依賴 `pysqlcipher3` | `db_connect.py:49-51`（異常時關閉連線並拋出） |
| 無加密支援時不錯誤宣稱已加密 | PASS | `encryption_status()` 回傳 `plaintext-sqlite` |
| 建立/讀取/備份/還原支援加密 | 條件成立 | 需 `pysqlcipher3` 安裝 |
| WAL/journal/暫存檔明文暴露 | 風險 | 預設明文 SQLite，WAL/journal 為明文 |
| 金鑰出現在 log/錯誤/設定檔 | 風險 | `CASE_DB_PASSPHRASE` 為環境變數，錯誤訊息未洩漏，但環境變數可能被記錄 |

### 4.2 關鍵發現：pysqlcipher3 未安裝

本環境 `pysqlcipher3` **未安裝**。`encryption_status()` 回傳：
```json
{
  "sqlcipher_available": false,
  "passphrase_configured": false,
  "mode": "plaintext-sqlite",
  "note": "標準 SQLite 明文；請依賴本機磁碟加密。"
}
```

若設定 `CASE_DB_PASSPHRASE` 但 `pysqlcipher3` 不可用，`db_connect` 會拋出 `EncryptionUnavailable`，連線與備份將失敗（fail-closed，不退回明文）。

### 4.3 結論

**目前不支援 SQLCipher 加密**（pysqlcipher3 未安裝）。預設為明文 SQLite。不得將一般 SQLite 的 `PRAGMA key` 當成加密完成。若需加密，必須安裝 `pysqlcipher3` 並設定 `CASE_DB_PASSPHRASE`，且金鑰不得與資料庫放在同一目錄。

---

## 5. P1：真正的程序重啟測試

### 5.1 獨立 subprocess 測試結果

| 測試項目 | 狀態 | 證據 |
|---------|------|------|
| 程序 A 建立 SQLite 資料庫 | PASS | `test_process_a_creates_and_exits` |
| 程序 A 寫入虛構案件 | PASS | 同上 |
| 程序 A 正常結束 | PASS | subprocess returncode = 0 |
| 確認程序 A 已終止 | PASS | subprocess 已返回 |
| 程序 B 重新開啟同一資料庫 | PASS | `test_process_b_reopens_and_reads` |
| 程序 B 讀取並驗證資料 | PASS | 案件標題、陳述、revision 正確 |
| 比對重要資料欄位 | PASS | title、victim_statement、revision 均正確 |
| 異常終止後重新啟動資料完整性 | PASS | `test_abnormal_termination_data_integrity` |

### 5.2 結論

程序重啟測試確實使用獨立 subprocess，並非僅在同一程序內重新實例化。SQLite 真正持久化，程序重啟後資料仍存在。

---

## 6. P1：備份一致性及復原能力

### 6.1 實際檢查結果

| 檢查項目 | 狀態 | 證據 |
|---------|------|------|
| SQLite Online Backup API 使用 | PASS | `backup.py:130-134` (`src_conn.backup(dst_conn)`) |
| WAL checkpoint 結果確認 | PASS | `_checkpoint_wal` 回傳 bool，寫入 `backup_meta.wal_checkpointed` |
| checkpoint 失敗處理 | PARTIAL_PASS | 異常時回傳 `False`，備份仍繼續（未中止備份） |
| 備份期間其他程序寫入 | 風險 | Online Backup API 提供一致性快照，但無鎖定機制防止寫入 |
| 備份檔先寫暫存檔再原子化 | PARTIAL_PASS | 直接寫入最終路徑，無暫存檔 + 原子化 rename |
| 備份中斷留下不完整檔案 | 風險 | 備份失敗時會 `dest.unlink()` 清除，但中斷點未處理 |
| `integrity_check` 驗證 | PASS | `validate_backup_file` 執行 `PRAGMA integrity_check` |
| 應用程式 schema 及 migration 版本 | NOT_VERIFIED | 僅驗證 `backup_meta` 版本，無 migration 版本檢查 |
| 不相容格式還原拒絕 | PASS | `validate_backup_file` 拒絕版本不相容 |
| 還原前副本足以復原 | PASS | `.pre-restore-*` 備份副本已驗證 |
| WAL/journal/附件備份策略 | PARTIAL_PASS | WAL 透過 checkpoint 併入備份；journal/-shm 未獨立備份；附件未涉及（MVP 無附件檔案） |
| SHA-256 比對 | PASS | `backup_meta.source_database_sha256` 記錄來源雜湊 |

### 6.2 關鍵發現：WAL checkpoint 會改變來源資料庫檔案系統狀態

`_checkpoint_wal` 執行 `PRAGMA wal_checkpoint(TRUNCATE)`，將 WAL 內容寫入主資料庫。這意味著：
- **資料內容沒有改變**（邏輯上一致）。
- **來源資料庫檔案系統狀態改變了**（WAL 被截斷，主檔案可能變更）。

這不符合「備份不應修改來源資料庫」的絕對解釋，但資料邏輯是一致的。測試 `test_backup_does_not_modify_source_hash` 確認 SHA-256 在備份前後可能改變（因 WAL checkpoint），但資料仍可正確讀取。

### 6.3 建議修正

- 為 `restore_database` 新增備份檔目錄白名單。
- 考慮將備份先寫入 `.tmp` 檔，驗證後再重新命名為最終路徑。
- 新增 migration 版本檢查於 `validate_backup_file`。

---

## 7. P1：基準測試失敗驗證

### 7.1 獨立查證結果

`test_http_e2e_flow.py::test_http_public_legal_research_route` 在目前工作目錄**實際通過**（`PASSED`），與第一輪報告宣稱的「1 failed」不符。

可能原因：第一輪測試時 MCP gateway 未正確 mock，或環境設定差異。目前完整測試套件結果為 **236 passed, 0 failed**（與第一輪的 235 passed, 1 failed 不同）。

### 7.2 結論

基準測試失敗宣稱**不成立**。目前環境下所有測試皆通過。不存在與第一輪變更相關的測試失敗。

---

## 8. P2：跨平台資料目錄

### 8.1 資料庫路徑檢查

| 項目 | 結果 | 證據 |
|------|------|------|
| 預設路徑 | `~/.local/share/judicial-workbench/workbench_cases.sqlite3` | `config.py:20-26` |
| Windows 適當性 | 需檢查 | Windows 上 `Path.home() / ".local" / "share"` 可用，但非慣例路徑 |
| 不位於 repository 內 | PASS | `validate_runtime_safety` 檢查 |
| 資料目錄 ACL | PASS（POSIX） | `ensure_private_directory` 建立 0o700 目錄 |
| OneDrive/Dropbox 風險 | 風險 | 預設路徑可能位於同步目錄，文件已警示但無自動檢查 |

### 8.2 Windows 路徑建議

Windows 優先應使用 `LOCALAPPDATA`（如 `%LOCALAPPDATA%\judicial-workbench\`），而非直接沿用 Unix `~/.local/share` 慣例。目前 `_default_database_path()` 在 Windows 上會回傳 `C:\Users\<user>\.local\share\judicial-workbench\`，可用但非慣例。

---

## 9. 文件與程式碼相符性

| 文件 | 存在性 | 與程式碼相符 |
|------|--------|-------------|
| `docs/product/V5_IMPLEMENTATION_AUDIT.md` | 是 | 相符 |
| `docs/product/BACKUP_RESTORE_OPERATIONS.md` | 是 | 相符 |
| `README.md`（v5 本機優先） | 是 | 相符（Phase 1、127.0.0.1、備份 API） |
| `project-management/README.md`（Phase 1） | 是 | 相符 |
| `config.py`（phase-1-mvp-ac） | 是 | 相符 |
| `DATABASE_SCHEMA.md`（標記為歷史 Supabase 架構） | 是 | 相符 |

---

## 10. 最終判定

| 條件 | 狀態 | 證據 |
|------|------|------|
| SQLite 真正持久化且程序重啟後資料仍存在 | PASS | 獨立 subprocess 測試 5 項皆通過 |
| 備份檔完整且可驗證 | PASS | `backup_meta` 版本 + `integrity_check` + SHA-256 |
| 還原流程能實際完成，包含 Windows 使用情境 | PARTIAL_PASS | 還原 API 正常，但 Backend 運作中 `os.replace` 會失敗，需先停止服務 |
| 還原失敗時原始資料可復原 | PASS | `.pre-restore-*` 備份副本 + 測試通過 |
| 本機管理 API 沒有已知重大未處理風險 | FAIL | 無 Origin/Host/CSRF 防護、無備份檔目錄白名單、無符號連結檢查 |
| 測試失敗已釐清 | PASS | 236 passed, 0 failed；基準失敗宣稱不成立 |
| 文件與實際程式碼相符 | PASS | 所有文件與程式碼一致 |

### 整體判定：`PARTIAL_PASS`

**未完成的硬性項目：**
1. 本機管理 API 安全防護（Origin/Host/CSRF、備份檔目錄白名單、符號連結檢查）— 風險等級：高
2. Windows 還原需先停止 Backend 服務— 風險等級：中（已文件化）
3. SQLCipher 加密未實際可用（pysqlcipher3 未安裝）— 風險等級：中（預設明文，已文件化）

**建議：** 在修正管理 API 安全防護前，整體判定維持 PARTIAL_PASS。
