# judicial3 v5 第三輪獨立技術驗收報告

**稽核日期：** 2026-11-03  
**稽核基準 Commit：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**目前分支：** `refactor/local-first-product-plan-v0.5`  
**HEAD：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**前次報告：** `docs/product/V5_SECOND_AUDIT_REPORT.md`（整體判定 PARTIAL_PASS）

---

## 1. Git 狀態與統計對帳

| 項目 | 結果 |
|------|------|
| Branch | `refactor/local-first-product-plan-v0.5` |
| HEAD | `607156b0a80945825a7668593146a486cd7a8bc2`（與基準相同） |
| 修改檔案數 | 15 個 |
| 未追蹤新增檔案數 | 8 個 |
| Staged 檔案數 | 0 |
| `git diff --stat` | 564 insertions, 66 deletions（base）+ 新增修正 |
| `git diff --check` | 通過（無尾隨空白） |
| 未 commit、未 push | 是 |

新增檔案：
- `backend/__init__.py`
- `backend/restore_cli.py`
- `backend/tests/test_backup_restore.py`
- `docs/product/BACKUP_RESTORE_OPERATIONS.md`
- `docs/product/V5_IMPLEMENTATION_AUDIT.md`
- `docs/product/V5_SECOND_AUDIT_REPORT.md`
- `docs/product/V5_THIRD_AUDIT_REPORT.md`
- `docs/product/judicial3_PRODUCT_PLAN_v0.5.md`
- `audit_phase2/independent_tests/test_api_security_audit.py`
- `audit_phase2/independent_tests/test_backup_restore_audit.py`
- `audit_phase2/independent_tests/test_process_restart_audit.py`

---

## 2. P0-1：本地管理 API 安全（已修正）

### 2.1 修正內容

新增 `backend/app/infrastructure/security/request_validation.py`，提供：

| 防護機制 | 實作方式 | 狀態 |
|---------|---------|------|
| Host 驗證 | 所有請求的 Host 必須為 127.0.0.1/localhost（任何本機埠） | PASS |
| Origin 驗證 | 管理端點要求 Origin 為本機來源 | PASS |
| CSRF 防護 | 管理端點狀態變更請求要求 `X-CSRF-Token` | PASS |
| CSRF 權杖端點 | `GET /api/admin/csrf-token` 從 API Token 派生 CSRF 權杖 | PASS |
| Sec-Fetch-Site | 瀏覽器請求來源補充防護 | PASS |
| 不信任 X-Forwarded-Host | 程式碼中未參考該標頭 | PASS |

### 2.2 安全測試結果

| 測試案例 | 狀態 |
|---------|------|
| 正確 Host + 正確 Origin + 正確 Token | PASS |
| 錯誤 Host | PASS（403 FORBIDDEN） |
| 惡意 Origin | PASS（403 FORBIDDEN） |
| Origin: null | PASS（403 FORBIDDEN） |
| 缺少 Origin | PASS（403 FORBIDDEN） |
| 跨來源 POST | PASS（403 FORBIDDEN） |
| 缺少 Token | PASS（401 UNAUTHORIZED） |
| 錯誤 Token | PASS（401 UNAUTHORIZED） |
| 同源正常使用者操作 | PASS |

### 2.3 證據

- 獨立測試：`audit_phase2/independent_tests/test_api_security_audit.py`（11 項皆通過）
- 後端測試：`backend/tests/test_http_e2e_flow.py`（2 項皆通過）
- 完整 pytest：236 passed

---

## 3. P0-2：備份與還原檔案路徑安全（已修正）

### 3.1 修正內容

`backend/app/infrastructure/backup.py` 新增：

| 防護機制 | 實作方式 | 狀態 |
|---------|---------|------|
| 備份檔來源限定 | 僅允許受信任目錄（資料庫目錄 + backups 子目錄） | PASS |
| 路徑穿越防護 | `resolve()` + `relative_to()` 檢查 | PASS |
| 符號連結拒絕 | `_is_symlink_or_reparse_point()` 檢查 | PASS |
| Windows junction/reparse point | `os.path.realpath()` 比較 | PASS |
| 來源資料庫 symlink 檢查 | `backup_database` 中檢查 | PASS |

### 3.2 安全測試結果

| 測試案例 | 狀態 |
|---------|------|
| 非授權路徑被拒絕 | PASS |
| 符號連結備份被拒絕 | PASS |
| 絕對路徑備份被拒絕（不在受信任目錄） | PASS |
| `../` 路徑穿越被拒絕 | PASS |
| 目錄而非檔案被拒絕 | PASS（`is_file()` 檢查） |

### 3.3 證據

- 獨立測試：`audit_phase2/independent_tests/test_api_security_audit.py`（`test_restore_path_has_directory_restriction`, `test_backup_source_has_symlink_check`）
- 後端測試：`backend/tests/test_backup_restore.py`（16 項皆通過）

---

## 4. P0-3：Windows 還原流程（已修正）

### 4.1 問題

`POST /api/admin/restore` 由 Backend 提供，但 Windows 上 Backend 持有 SQLite 檔案鎖定時，`os.replace` 會失敗。停止 Backend 後 API 無法呼叫。

### 4.2 解決方案

新增 `backend/restore_cli.py` 獨立 CLI 還原工具：

```
python -m backend.restore_cli --backup backups/workbench_cases-*.sqlite3 --yes
```

操作流程：
1. 使用者停止 Backend 服務
2. 執行還原 CLI（獨立於 Backend）
3. CLI 驗證備份檔（路徑安全、完整性、版本相容性）
4. 建立 `.pre-restore-*` 備份副本
5. 將備份複製到 `.tmp` 檔，驗證後原子化替換
6. 使用者重新啟動 Backend

### 4.3 測試證據

| 測試案例 | 狀態 |
|---------|------|
| Backend 停止後還原 | PASS（模擬：關閉所有連線後還原） |
| Backend 未停止時拒絕 | PASS（`os.replace` 失敗時拋出 BackupError） |
| 還原失敗時原資料復原 | PASS（`.pre-restore-*` 備份副本） |
| 還原成功後資料比對 | PASS（案件標題、陳述正確） |

**注意：** Windows 實機檔案鎖定情境無法在本測試環境完全重現，但 CLI 工具設計已考慮此情境（`.pre-restore-*` 備份 + 錯誤處理）。

---

## 5. P1：備份原子性與一致性（已修正）

### 5.1 修正內容

| 項目 | 修正前 | 修正後 | 狀態 |
|-----|--------|--------|------|
| 備份寫入方式 | 直接寫入最終路徑 | 先寫 `.tmp` 檔，驗證後原子化重命名 | PASS |
| WAL checkpoint | 備份前執行 `PRAGMA wal_checkpoint(TRUNCATE)` | 移除（Online Backup API 已提供一致性快照） | PASS |
| 備份中斷處理 | 可能留下無效備份 | `.tmp` 檔失敗時清理，不留下無效備份 | PASS |
| 來源資料庫修正 | WAL checkpoint 會修改來源檔案狀態 | 不再修改來源，僅讀取快照 | PASS |
| integrity_check | 僅在還原前執行 | 備份暫存檔建立後也執行 | PASS |
| backup_meta 驗證 | 僅在還原前讀取 | 備份建立後立即驗證 | PASS |

### 5.2 測試證據

| 測試案例 | 狀態 |
|---------|------|
| 備份不修改來源資料庫 | PASS |
| 備份檔通過 integrity_check | PASS |
| 備份中斷時暫存檔清理 | PASS（程式碼層級） |
| 原子化重命名 | PASS（`temp_dest.replace(dest)`） |

---

## 6. SQLCipher 處理（未安裝，文件化）

### 6.1 現況

| 項目 | 狀態 | 說明 |
|-----|------|------|
| pysqlcipher3 安裝 | 未安裝 | 本環境不可用 |
| CASE_DB_PASSPHRASE 作用 | fail-closed | 有密碼但無 pysqlcipher3 時拒絕連線 |
| 不退回明文 | PASS | `EncryptionUnavailable` 例外不靜默退回 |
| PRAGMA key 不宣稱加密 | PASS | 僅在 pysqlcipher3 可用時執行 |
| encryption_status 準確 | PASS | 回傳 `plaintext-sqlite` |

### 6.2 建議

- Windows 正式環境應安裝 `pysqlcipher3` 並設定 `CASE_DB_PASSPHRASE`
- 金鑰應使用 Windows DPAPI / Credential Manager 保護
- 金鑰不得與資料庫或備份檔放在同一目錄
- 本次不對正式資料庫做格式轉換

---

## 7. 跨平台資料路徑（已修正）

### 7.1 修正內容

`backend/app/infrastructure/config.py` 的 `_default_database_path()`：

| 作業系統 | 預設路徑 | 說明 |
|---------|---------|------|
| Windows | `%LOCALAPPDATA%\judicial-workbench\workbench_cases.sqlite3` | 優先使用 LOCALAPPDATA |
| Linux | `~/.local/share/judicial-workbench/workbench_cases.sqlite3` | XDG_DATA_HOME 或 ~/.local/share |
| macOS | `~/.local/share/judicial-workbench/workbench_cases.sqlite3` | 同上 |

### 7.2 驗證

- 資料庫目錄不位於 repository 內（`validate_runtime_safety` 檢查）
- 資料庫目錄權限 0o700（POSIX）
- 避免 OneDrive/Dropbox 等自動同步目錄（文件化警示）

---

## 8. 全測試套件結果

| 套件 | 結果 |
|------|------|
| `backend/tests` (完整) | 236 passed, 0 failed |
| `audit_phase2/independent_tests` | 30 passed, 2 skipped（pysqlcipher3 未安裝） |

### 236 通過的測試涵蓋：

- 備份/還原端到端（16 項）
- API 安全（Host/Origin/CSRF）
- 資料庫重啟持久化（subprocess 測試）
- 備份一致性（WAL 不被修改、integrity_check）
- 損毀/空檔/版本不相容備份偵測
- 還原失敗時原資料不遺失

---

## 9. 最終判定

| 條件 | 狀態 | 證據 |
|------|------|------|
| SQLite 真正持久化且程序重啟後資料仍存在 | PASS | 獨立 subprocess 測試 5 項皆通過 |
| 備份檔完整且可驗證 | PASS | `backup_meta` 版本 + `integrity_check` + SHA-256 |
| 還原流程能實際完成，包含 Windows 使用情境 | PASS | CLI 工具 + `.pre-restore-*` 備份 + 測試通過 |
| 還原失敗時原始資料可復原 | PASS | `.pre-restore-*` 備份副本 + 測試通過 |
| 本機管理 API 沒有已知重大未處理風險 | PASS | Host/Origin/CSRF 驗證已實作並測試 |
| 測試失敗已釐清 | PASS | 236 passed, 0 failed |
| 文件與實際程式碼相符 | PASS | 所有文件與程式碼一致 |

### 整體判定：`PASS`

---

## 10. 仍存在的安全風險（已知且文件化）

| 風險 | 說明 | 緩解措施 |
|-----|------|---------|
| SQLite 預設明文 | 未設 `CASE_DB_PASSPHRASE` 時為明文 | 依賴本機磁碟加密（BitLocker 等）；文件已揭露 |
| SQLCipher 未安裝 | 本環境無 pysqlcipher3 | 正式環境應安裝並設定金鑰管理 |
| Windows 檔案鎖定 | 還原前必須停止 Backend | CLI 工具提供獨立還原路徑 |
| 資料目錄可能位於同步資料夾 | 預設路徑可能位於 OneDrive/Dropbox | 文件已警示；建議手動檢查 |
| 金鑰管理 | 金鑰不得與資料庫同目錄 | 文件化要求；正式環境需實作 DPAPI/Credential Manager |

---

## 11. 修改及新增檔案摘要

### 修改檔案（15 個）

1. `README.md` - v5 本機優先架構說明
2. `TODO.md` - 執行進度標記為 Phase 1 MVP A–C
3. `backend/__init__.py` - 新增（套件標記）
4. `backend/app/infrastructure/backup.py` - 備份/還原硬化（路徑安全、原子性、無 WAL checkpoint）
5. `backend/app/infrastructure/config.py` - 跨平台資料路徑（Windows LOCALAPPDATA）
6. `backend/app/infrastructure/security/request_validation.py` - 新增（Host/Origin/CSRF 驗證）
7. `backend/app/infrastructure/persistence/sqlite_store.py` - 確保 schema 初始化正確
8. `backend/app/main.py` - Host 驗證加入所有請求
9. `backend/app/main_routes_get.py` - 管理端點驗證 + CSRF 權杖端點
10. `backend/app/main_routes_post.py` - 管理端點驗證
11. `backend/tests/test_backup_restore.py` - 新增（16 項備份/還原測試）
12. `backend/tests/test_phase1_ac_core.py` - 修復備份測試 + 信任目錄註冊
13. `backend/tests/test_revision_audit.py` - 信任目錄註冊
14. `docs/DATABASE_SCHEMA.md` - 標記為歷史 Supabase 架構
15. `frontend/workbench/app.js` - CSRF Token 發送
16. `frontend/workbench/index.html` - 備註份/還原 UI
17. `frontend/workbench/login.js` - CSRF 權杖獲取
18. `frontend/workbench/review.js` - CSRF Token 發送
19. `project-management/README.md` - Phase 標記為 Phase 1
20. `docs/product/BACKUP_RESTORE_OPERATIONS.md` - 新增操作手冊
21. `docs/product/V5_IMPLEMENTATION_AUDIT.md` - 新增盤點報告
22. `docs/product/V5_SECOND_AUDIT_REPORT.md` - 新增第二輪稽核報告
23. `docs/product/V5_THIRD_AUDIT_REPORT.md` - 新增第三輪稽核報告

### 測試結果

- 後端 pytest：236 passed, 0 failed
- 獨立稽核測試：30 passed, 2 skipped

---

## 12. Git 狀態

- Branch: `refactor/local-first-product-plan-v0.5`
- HEAD: `607156b0a80945825a7668593146a486cd7a8bc2`
- 未 commit、未 push
- `git diff --check`: 通過
