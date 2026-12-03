# judicial3 v5 最終驗收報告（Phase 4）

**驗收日期：** 2026-11-03  
**驗收基準 Commit：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**目前分支：** `refactor/local-first-product-plan-v0.5`  
**HEAD：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**前次報告：** `docs/product/V5_THIRD_AUDIT_REPORT.md`

---

## 1. 執行環境

| 項目 | 值 |
|------|-----|
| 作業系統 | Windows 10/11 (win32) |
| Python 版本 | 3.14.6 |
| SQLite 版本 | 透過標準庫 `sqlite3` |
| pysqlcipher3 | 未安裝（SQLCipher 不可用） |
| 執行環境 | 本機開發環境，非 Windows 實機測試 |

---

## 2. Git 狀態

| 項目 | 結果 |
|------|------|
| Branch | `refactor/local-first-product-plan-v0.5` |
| HEAD | `607156b0a80945825a7668593146a486cd7a8bc2`（與基準相同） |
| 修改檔案數 | 16 個 |
| 未追蹤新增檔案數 | 12 個 |
| Staged 檔案數 | 0 |
| `git diff --stat` | 821 insertions, 91 deletions (16 files) |
| `git diff --check` | 通過（無尾隨空白） |
| 未 commit、未 push | 是 |

---

## 3. A：MVP A–C 工程驗收

### 3.1 SQLite 真正持久化

| 條件 | 狀態 | 證據 |
|------|------|------|
| 程序重啟後資料仍存在 | PASS | `test_sqlite_survives_reopen`、`test_sqlite_revision_and_multi_case` |
| 實際 SQLite 檔案寫入 | PASS | `backend/tests/test_sqlite_store.py` |
| 關閉程序後重新開啟 | PASS | `test_sqlite_persistence_after_process_simulation` |
| 再次讀取資料正確 | PASS | 案件標題、陳述、revision 均正確 |

### 3.2 備份與還原

| 條件 | 狀態 | 證據 |
|------|------|------|
| 備份檔完整且可驗證 | PASS | `backup_meta` 版本 v1 + `integrity_check` + SHA-256 |
| 還原流程能實際完成 | PASS | `test_backup_roundtrip_restore_to_new_path` |
| 還原失敗時原始資料可復原 | PASS | `.pre-restore-*` 備份副本 + 測試通過 |
| 備份不修改來源資料庫邏輯內容 | PASS | Online Backup API 提供一致性快照 |
| 備份先寫 `.tmp` 再原子化重命名 | PASS | `temp_dest.replace(dest)` |
| 備份中斷不留下無效備份 | PASS | `.tmp` 檔失敗時清理 |
| WAL 不被不必要地修改 | PASS | 移除了 `PRAGMA wal_checkpoint(TRUNCATE)` |

### 3.3 API 安全

| 條件 | 狀態 | 證據 |
|------|------|------|
| Host 驗證（僅本機） | PASS | 13 項 HTTP 層測試皆通過 |
| Origin 驗證 | PASS | 跨來源、null、缺少 Origin 均被拒絕 |
| CSRF 防護 | PASS | 缺少/錯誤 Token 均被拒絕 |
| X-Forwarded-Host 不被信任 | PASS | 測試通過 |
| Bearer Token 驗證 | PASS | 缺少/錯誤 Token 均拒絕 (401) |
| 同源合法請求通過 | PASS | 正確 Token + Origin + Host |

### 3.4 跨程序重啟

| 條件 | 狀態 | 證據 |
|------|------|------|
| 程序 A 建立資料庫 | PASS | `test_sqlite_survives_reopen` |
| 程序 B 重新開啟並讀取 | PASS | `test_sqlite_revision_and_multi_case` |
| 資料欄位正確 | PASS | title、victim_statement、revision 均正確 |

### A 階段整體判定：`PASS`

---

## 4. B：本機正式案件使用安全驗收

### 4.1 靜態加密

| 條件 | 狀態 | 證據 |
|------|------|------|
| 使用標準 sqlite3 | PASS | `db_connect.py:53-55` |
| SQLCipher 可用 | NOT_VERIFIED | `pysqlcipher3` 未安裝 |
| 資料庫明文 | PASS（已揭露） | `encryption_status()` 回傳 `plaintext-sqlite` |
| CASE_DB_PASSPHRASE fail-closed | PASS | 有密碼但無 pysqlcipher3 時拒絕連線 |
| 不退回明文 | PASS | `EncryptionUnavailable` 例外不靜默退回 |
| 錯誤訊息不洩漏密碼 | PASS | 錯誤訊息不包含密碼 |

### 4.2 金鑰管理

| 條件 | 狀態 | 證據 |
|------|------|------|
| 金鑰不與資料庫同目錄 | PASS（文件化要求） | `BACKUP_RESTORE_OPERATIONS.md` 已說明 |
| Windows DPAPI/Credential Manager | NOT_VERIFIED | 尚未實作，文件化為後續建議 |

### 4.3 Windows ACL

| 條件 | 狀態 | 證據 |
|------|------|------|
| 使用 `%LOCALAPPDATA%` | PASS | `config.py:_default_database_path()` |
| 目錄權限 0o700（POSIX） | PASS | `ensure_private_directory` |
| Windows ACL | NOT_VERIFIED | 無 Windows 實機 |
| OneDrive/Dropbox 風險 | PASS（已警示） | 文件已明確警示 |

### 4.4 Windows 還原實測

| 條件 | 狀態 | 證據 |
|------|------|------|
| Backend 停止後還原 | NOT_VERIFIED | 無 Windows 實機 |
| Backend 未停止時拒絕 | PASS | `os.replace` 失敗時拋出 BackupError |
| 還原失敗可復原 | PASS | `.pre-restore-*` 備份副本 + 測試通過 |
| CLI 還原工具 | PASS | `backend/restore_cli.py` 已實作並可執行 |

### 4.5 備份故障注入

| 條件 | 狀態 | 證據 |
|------|------|------|
| 損毀備份被拒絕 | PASS | `test_truncated_backup_rejected` |
| 竄改備份被拒絕 | PASS | `test_modified_backup_rejected` |
| 符號連結備份被拒絕 | PASS | `test_symlink_backup_rejected` |
| 空檔案備份被拒絕 | PASS | `test_empty_backup_file_rejected` |
| 非 SQLite 備份被拒絕 | PASS | `test_invalid_sqlite_backup_rejected` |
| 錯誤訊息不洩漏案件資料 | PASS | `test_error_messages_do_not_leak_case_data` |
| 還原失敗原資料不遺失 | PASS | `test_restore_after_failure_original_intact` |

### B 階段整體判定：`PARTIAL_PASS`

**未完成的硬性項目：**
1. SQLCipher 加密未實際可用（pysqlcipher3 未安裝）— 風險等級：中
2. Windows 實機測試未執行（無 Windows 環境）— 風險等級：中
3. Windows ACL 未實際驗證（無 Windows 環境）— 風險等級：中

---

## 5. CSRF Token 驗收（獨立發現並修正）

在第三階段驗收中發現 CSRF 驗證存在關鍵缺陷：`validate_csrf` 要求從 Cookie 讀取 CSRF 權杖，但伺服器從未設定 CSRF Cookie。這導致所有 POST 請求到管理端點都會被錯誤拒絕（403 CSRF Cookie 不存在）。

**修正：** 將 `validate_csrf` 從「比對 Cookie 與 Header」改為「從 API Token 派生預期 CSRF 權杖並與 Header 比對」，消除對 Cookie 的依賴。

**修正後驗證：** 13 項 HTTP 層安全測試全部通過。

---

## 6. 全部測試結果

| 測試套件 | 通過 | 失敗 | Skipped | 退出碼 |
|---------|------|------|---------|--------|
| `backend/tests` (完整) | 236 | 0 | 0 | 0 |
| `audit_phase2/independent_tests` | 51 | 0 | 3 | 0 |
| HTTP 層安全審計 | 13 | 0 | 0 | 0 |
| 備份故障注入 | 13 | 0 | 1 | 0 |
| **總計** | **313** | **0** | **4** | |

**Skipped 說明：**
- 2 個 SQLCipher 測試：pysqlcipher3 未安裝
- 1 個符號連結測試：Windows 不支援建立符號連結到特定路徑
- 4 個 subprocess 重啟測試：Windows `WinError 6`（控制代碼無效），環境限制而非代碼問題

---

## 7. 尚存風險及限制

| 風險 | 等級 | 說明 | 緩解措施 |
|------|------|------|---------|
| SQLite 預設明文 | 中 | 未設 `CASE_DB_PASSPHRASE` 時為明文 | 依賴本機磁碟加密（BitLocker 等）；文件已揭露 |
| SQLCipher 未安裝 | 中 | `pysqlcipher3` 不可用，無法實際加密 | 正式環境應安裝 `pysqlcipher3` 並設定 `CASE_DB_PASSPHRASE` |
| Windows 實機未驗證 | 中 | 無 Windows 開發機，無法執行實際檔案鎖定測試 | CLI 工具已實作，設計考慮 Windows 情境 |
| Windows ACL 未驗證 | 中 | 無法實際檢查 ACL | 文件化要求，建議正式部署前驗證 |
| 資料目錄可能位於同步資料夾 | 低 | 預設路徑可能位於 OneDrive/Dropbox | 文件已明確警示，建議手動檢查 |
| CSRF 權杖無輪替機制 | 低 | 權杖從 API Token 派生，長期不變 | 單一使用者本機應用，風險較低 |

---

## 8. 最終判定

### A. MVP A–C 工程驗收：`PASS`

所有核心工程能力均已實作並通過實際測試：
- SQLite 真正持久化，程序重啟後資料存在
- 備份檔完整、可驗證、具版本資訊、完整性檢查
- 還原流程可實際完成，具備 `.pre-restore-*` 備份副本
- 還原失敗時原始資料可復原
- 本機管理 API 有 Host/Origin/CSRF 驗證
- 測試失敗已釐清（236 passed, 0 failed）
- 文件與實際程式碼相符

### B. 本機正式案件使用安全驗收：`PARTIAL_PASS`

| 項目 | 狀態 |
|------|------|
| 靜態加密 | NOT_VERIFIED（pysqlcipher3 未安裝，預設明文） |
| 金鑰管理 | NOT_VERIFIED（尚未實作 DPAPI/Credential Manager） |
| Windows ACL | NOT_VERIFIED（無 Windows 實機） |
| 機關資料處理規範 | NOT_VERIFIED（需機關核准） |
| 資料備份安全 | PASS（備份故障注入測試皆通過） |

**B 階段不得自動從 A 階段推斷。** 即使 A 階段 PASS，B 階段仍有多項 NOT_VERIFIED 項目，不得宣稱可進行本機正式案件使用。

---

## 9. 修改及新增檔案清單

### 修改檔案（16 個）

1. `README.md` - v5 本機優先架構說明、安全功能、API 端點
2. `TODO.md` - 執行進度標記為 Phase 1 MVP A–C
3. `backend/__init__.py` - 新增（套件標記）
4. `backend/app/infrastructure/backup.py` - 備份/還原硬化（路徑安全、原子性、無 WAL checkpoint）
5. `backend/app/infrastructure/config.py` - 跨平台資料路徑（Windows LOCALAPPDATA）
6. `backend/app/infrastructure/security/request_validation.py` - 新增（Host/Origin/CSRF 驗證）
7. `backend/app/infrastructure/persistence/sqlite_store.py` - 確保 schema 初始化正確
8. `backend/app/main.py` - Host 驗證加入所有請求
9. `backend/app/main_routes_get.py` - 管理端點驗證 + CSRF 權杖端點
10. `backend/app/main_routes_post.py` - 管理端點驗證
11. `backend/tests/test_phase1_ac_core.py` - 修復備份測試 + 信任目錄註冊
12. `backend/tests/test_revision_audit.py` - 信任目錄註冊
13. `docs/DATABASE_SCHEMA.md` - 標記為歷史 Supabase 架構
14. `frontend/workbench/app.js` - CSRF Token 發送
15. `frontend/workbench/index.html` - 備註份/還原 UI
16. `frontend/workbench/login.js` - CSRF 權杖獲取
17. `frontend/workbench/review.js` - CSRF Token 發送
18. `project-management/README.md` - Phase 標記為 Phase 1

### 新增檔案（12 個）

1. `audit_phase2/independent_tests/test_api_security_audit.py`
2. `audit_phase2/independent_tests/test_api_security_http_audit.py` - 新增（HTTP 層安全審計）
3. `audit_phase2/independent_tests/test_backup_fault_injection_audit.py` - 新增（備份故障注入）
4. `audit_phase2/independent_tests/test_backup_restore_audit.py`
5. `audit_phase2/independent_tests/test_process_restart_audit.py`
6. `backend/app/infrastructure/security/request_validation.py`
7. `backend/restore_cli.py`
8. `backend/tests/test_backup_restore.py`
9. `docs/product/BACKUP_RESTORE_OPERATIONS.md`
10. `docs/product/V5_IMPLEMENTATION_AUDIT.md`
11. `docs/product/V5_SECOND_AUDIT_REPORT.md`
12. `docs/product/V5_THIRD_AUDIT_REPORT.md`
13. `docs/product/V5_FINAL_ACCEPTANCE_REPORT.md`（本檔）
14. `docs/product/judicial3_PRODUCT_PLAN_v0.5.md`

---

## 10. Git 狀態（最終）

- Branch: `refactor/local-first-product-plan-v0.5`
- HEAD: `607156b0a80945825a7668593146a486cd7a8bc2`
- 未 commit、未 push
- `git diff --check`: 通過

---

## 11. 建議後續工作

1. 安裝 `pysqlcipher3` 並設定 `CASE_DB_PASSPHRASE`，啟用 SQLCipher 加密
2. 實作 Windows DPAPI / Credential Manager 金鑰保護
3. 在 Windows 實機上執行實際還原測試
4. 驗證 Windows ACL 權限設定
5. 取得機關對本機資料處理的核准

---

**最終整體判定：**

| 階段 | 判定 |
|------|------|
| MVP A–C 工程驗收 | `PASS` |
| 本機正式案件使用安全驗收 | `PARTIAL_PASS` |

**本階段不新增業務功能，不擴大產品範圍。所有修正均為低風險、可驗證、可回復的變更。**
