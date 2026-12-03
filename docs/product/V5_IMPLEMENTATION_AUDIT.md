# judicial3 v5 本機優先架構 — 專案現況盤點報告

**盤點日期：** 2026-11-03  
**盤點基準 Commit：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**目前分支：** `refactor/local-first-product-plan-v0.5`  
**HEAD：** `607156b0a80945825a7668593146a486cd7a8bc2`  
**對應產品規格：** `docs/product/judicial3_PRODUCT_PLAN_v0.5.md` (v0.5.0)  
**審查範圍：** MVP A–C（Phase 1）與備份/還原硬門檻 S-02、S-03

---

## 1. 盤點方法與來源

每項結論均依據實際檔案路徑、程式碼位置或測試結果，未僅依 README 或文件宣稱推斷。

| 來源檔案 | 用途 |
|---|---|
| `AGENTS.md` | 代理行為、資安、Git 與工作流程規則 |
| `1.AGENT.md` | 產品架構、領域邊界與架構決策準則 |
| `docs/product/judicial3_PRODUCT_PLAN_v0.5.md` | v5 產品規格（本盤點的主要依據） |
| `docs/product/MVP_SCOPE.md` | MVP A–C 範圍基線 |
| `docs/product/IMPLEMENTATION_ROADMAP.md` | 實施階段與驗收順序 |
| `docs/MVP_ACCEPTANCE_MATRIX.md` | MVP 驗收矩陣 |
| `docs/product/AC_IMPLEMENTATION_GAP_MATRIX.md` | A–C 缺口矩陣 |
| `project-management/README.md` | 目前 Phase 權威宣告 |
| `project-management/migration/MIGRATION_STATUS.md` | 遷移狀態 |
| `OPEN_ISSUES.md` | 未完成事項與風險 |
| `backend/app/main.py` | 後端啟動入口、HTTP 路由分派 |
| `backend/app/infrastructure/config.py` | 執行環境設定（Host/Port/Storage/Phase） |
| `backend/app/infrastructure/persistence/sqlite_store.py` | SQLite 多案件儲存、Revision、Audit |
| `backend/app/infrastructure/persistence/memory.py` | 記憶體儲存（僅開發/測試） |
| `backend/app/infrastructure/persistence/factory.py` | 儲存後端工廠（fail-closed） |
| `backend/app/infrastructure/persistence/db_connect.py` | SQLite/SQLCipher 連線 |
| `backend/app/infrastructure/backup.py` | 備份/還原/完整性檢查 |
| `backend/app/domain/cases/service.py` | CaseService（案件、事實、分析、確認、STALE） |
| `backend/app/domain/legal/candidate_review.py` | 人工確認狀態機 |
| `backend/app/domain/legal/candidate_quality.py` | 候選分析品質契約 |
| `backend/app/infrastructure/security/auth.py` | 認證邊界（共用 Token / 個人操作者） |
| `backend/app/infrastructure/security/bff_session.py` | BFF Session（Fernet 加密 Cookie、CSRF、Origin） |
| `backend/app/infrastructure/security/filesystem.py` | 檔案系統私有權限（0o700/0o600） |
| `frontend/workbench/index.html` | 前端入口（CSP、無外部 CDN） |
| `frontend/workbench/app.js` | 前端 API 呼叫與 UI 邏輯 |
| `frontend/workbench/review.js` | 人工確認 UI 綁定 |
| `backend/tests/` | 後端測試套件（217 通過、3 失敗） |
| `backend/requirements.txt` | Python 依賴清單 |
| `package.json` | 前端/Node 歷史原型依賴（非 Python 主線 Runtime） |

---

## 2. 現有功能清單

### 2.1 已實作（符合 v5 MVP A–C 範圍）

| 功能 | 實作位置 | 狀態 |
|---|---|---|
| 案件建立（含被害人姓名、原始陳述） | `backend/app/domain/cases/service.py:create_case` | 已實作 |
| 原始陳述不可覆寫（僅可補充，保留原文） | `service.py:update_case` (victim_statement_supplement) | 已實作 |
| 補充陳述以新 SourceRecord 追加，不改寫原始 | `service.py:update_case` | 已實作 |
| 案件列表查詢 | `SqliteCaseStore.list_cases` | 已實作 |
| 案件讀取（含 Revision 歷史） | `SqliteCaseStore.get` / `get_revision` | 已實作 |
| 案件修改（樂觀鎖、RevisionConflict） | `SqliteCaseStore.save` | 已實作 |
| 參與人管理（Person / CaseParticipant） | `service.py:add_participant` | 已實作 |
| 事實主張登錄（含來源 ID 追溯） | `service.py:add_fact` | 已實作 |
| 證據項目登錄 | `service.py:add_evidence` | 已實作 |
| 法律分析登錄（候選罪名、來源 Revision） | `service.py:add_legal_analysis` | 已實作 |
| 候選分析品質契約（支持/反向/未知/缺口/CANDIDATE_ONLY） | `backend/app/domain/legal/candidate_quality.py` | 已實作 |
| 人工確認狀態機（PENDING_REVIEW → ACCEPTED/PROVISIONALLY_ACCEPTED/REJECTED/ON_HOLD） | `backend/app/domain/legal/candidate_review.py` | 已實作 |
| 人工確認須填理由（ACCEPTED/REJECTED）及待補事項（PROVISIONALLY_ACCEPTED） | `candidate_review.py:transition` | 已實作 |
| STALE 標記（上游來源變更標記下游 Artefact） | `backend/app/domain/revisions/stale.py` | 已實作 |
| SQLite 持久化（重啟後資料可回復） | `backend/tests/test_sqlite_store.py:test_sqlite_survives_reopen` | 已實作，有測試 |
| SQLite Online Backup API 備份（不使用 shutil.copy2 on live DB） | `backend/app/infrastructure/backup.py:backup_database` | 已實作，但須加強（見 §4） |
| 還原（目前使用 shutil.copy2 直接覆蓋，非安全） | `backup.py:restore_database` | 部分實作，有安全缺口 |
| 資料庫完整性檢查（PRAGMA integrity_check） | `backup.py:integrity_check` | 已實作 |
| 加密狀態查詢（SQLCipher / 明文 SQLite） | `backup.py:encryption_status` | 已實作 |
| 後端綁定 127.0.0.1（預設） | `config.py:HOST = "127.0.0.1"` | 已實作 |
| HTTP 入口僅 ThreadingHTTPServer（無外部 CDN、無遙測） | `backend/app/main.py` | 已實作 |
| CSP 標頭（無外部腳本、連線限於 self） | `frontend/workbench/index.html` | 已實作 |
| 認證：共用 Bearer Token 或個人操作者帳密 | `auth.py` | 已實作 |
| CSRF、Origin、Same-Origin 檢查 | `bff_session.py` | 已實作 |
| 檔案系統私有權限（目錄 0o700、檔案 0o600） | `filesystem.py` | 已實作 |
| 儲存後端 fail-closed（不支援的提供者不靜默回退 memory） | `factory.py` | 已實作 |
| Supabase Auth 模式失效閉鎖（不回退共用 Token） | `auth.py:authenticate_request` | 已實作 |
| 法律研究 MCP 連線（選用，不阻塞 A–C） | `backend/app/infrastructure/legal_research_http_mcp_adapter.py` | 已實作 |
| 司法院裁判書開放 API（選用，需確認只查公開資料） | `backend/app/infrastructure/judicial_open_data_api.py` | 已實作 |
| 前端案件建立、列表、詳情、分析、人工確認、Q&A、證據、事實、文件下載 | `frontend/workbench/*` | 已實作 |

### 2.2 部分完成（符合 v5 但須加強）

| 項目 | 現況 | 缺口 |
|---|---|---|
| 備份與還原 (S-03) | `backup_database` 使用 SQLite Online Backup API（安全）；`restore_database` 使用 `shutil.copy2` 直接覆蓋目標 | 無備份版本資訊、無還原前完整性檢查、無並存還原（直接覆蓋唯一現存資料）、無 WAL/journal 側檔案處理、無損毀/版本不相容偵測 |
| SQLite 重啟持久化 (S-02) | 有 `test_sqlite_survives_reopen` 測試 | 測試覆蓋可擴充（實際關閉程序、重新啟動、再次讀取） |
| 加密資料庫 | `db_connect.py` 支援 `CASE_DB_PASSPHRASE` + pysqlcipher3 | 預設明文 SQLite；金鑰管理、Windows DPAPI、金鑰與資料庫分離尚未實作 |
| 前端備份/還原 UI | 無 | 需新增按鈕與 API 端點 |
| 備份/還原 API 端點 | 無 | 需新增 `/api/backup/*` 端點 |

### 2.3 尚未完成（v5 要求但現有程式碼無）

| 項目 | v5 要求 | 現況 |
|---|---|---|
| 備份檔版本資訊 | 備份檔具有可辨識的版本資訊 | 無 |
| 還原前備份完整性檢查 | 還原前檢查備份檔完整性 | `restore_database` 僅 `is_file()` 檢查，無 integrity_check |
| 避免覆蓋唯一現存資料 | 還原時不直接覆蓋唯一一份現存資料 | `restore_database` 直接 `shutil.copy2` + `replace` 覆蓋 |
| WAL/journal 備份完整性 | 評估 WAL、journal、暫存檔及附件 | 僅備份主資料庫檔，無側檔案處理 |
| 損毀/格式錯誤/版本不相容備份測試 | 模擬並驗證失敗時原始資料不遺失 | 無相關測試 |
| 本機資料目錄避免自動同步資料夾 | 避免 OneDrive/Dropbox | 文件僅建議，未強制檢查或警示 |
| SQLite 加密金鑰保護 | 金鑰不與資料庫/備份以明文放在同一可讀取目錄 | 預設明文；金鑰管理尚未實作 |
| 前端備份/還原操作 | 使用者可透過 UI 執行備份/還原 | 無 UI |

---

## 3. 現有架構與資料流

### 3.1 架構分層（已符合 v5 本機優先方向）

```
本機瀏覽器 (frontend/workbench/)
   |  http://127.0.0.1:8788/ (CSP: self only, 無外部 CDN)
   v
本機 Python Backend (backend/app/main.py, ThreadingHTTPServer)
   |-- 認證邊界 (auth.py: shared token / personal operator)
   |-- CSRF/Origin 檢查 (bff_session.py)
   |-- Application Services (CaseService, domain/cases/service.py)
   |-- Domain (cases, facts, legal, persons, revisions/stale, statements)
   |-- Infrastructure Adapters (persistence, backup, security)
   v
本機 SQLite (config.DATABASE_PATH, ~/.local/share/judicial-workbench/)
   |-- WAL / journal / 暫存檔 (SQLite 管理)
   |-- 加密備份 (backup_database, 依 CASE_DB_PASSPHRASE)
```

### 3.2 資料流（案件建立 → 分析 → 確認）

1. 前端 `POST /api/cases` → `CaseService.create_case()` → `SqliteCaseStore.create()` → 寫入 `cases` + `case_revisions` + `audit_events`
2. 前端 `POST /api/cases/{id}` (supplement) → `CaseService.update_case()` → 原始 `victim_statement` 不變，新增 `source_records` → 標記下游 Artefact STALE
3. 前端 `POST /api/cases/{id}/analyze` → `Phase3CaseOps.run_legal_analysis()` → 產生 `legal_analyses`（AI 衍生，標示 CANDIDATE_ONLY，不覆蓋原始）
4. 前端 `POST /api/cases/{id}/confirm-analysis` → `Phase3CaseOps.confirm_legal_analysis()` → 人工確認（需理由/操作者/待補事項）→ 狀態機轉移

### 3.3 原始資料與衍生內容分離

- 原始：`victim_statement`（不可覆寫）、`source_records[]`（不可變、有 content_hash）
- 衍生：`legal_analyses[]`（AI/規則產出、review_status 從 PENDING_REVIEW 開始）、`facts[]`（人工整理，可追溯 source_ids）

### 3.4 資料表（SQLite）

| 表 | 用途 |
|---|---|
| `cases` | 目前案件快照（case_id, revision, state, updated_at, display_name, payload, content_hash） |
| `case_revisions` | 不可變修訂歷史（case_id, revision, parent_revision, created_at, actor, reason, content_hash, payload） |
| `audit_events` | 操作軌跡（event_id, case_id, at, actor, action, revision, reason, content_hash, metadata） |

索引：`idx_revisions_case(case_id, revision)`、`idx_audit_case(case_id, at)`  
外鍵：`PRAGMA foreign_keys = ON`（db_connect.py 已啟用，但資料表定義中未顯式聲明外鍵約束）

---

## 4. 與 v5 本機優先架構的差異

### 4.1 已符合 v5（無需變更）

| v5 要求 | 現有實作 | 依據 |
|---|---|---|
| 本機優先、單一使用者 | Python Backend + HTML 前端，單一 CASE_SERVICE | `main.py:48` |
| 不部署雲端、不依賴 Render/Supabase | 無 Render/Supabase Runtime 程式碼；config 預設 sqlite | `config.py` |
| 綁定 127.0.0.1，不監聽 0.0.0.0 | `HOST = os.environ.get("HOST", "127.0.0.1")` | `config.py:32` |
| 無外部 CDN、無遙測、無遠端錯誤回報 | CSP `script-src 'self'`、`connect-src 'self'`；無遙測程式碼 | `index.html:8` |
| A–C 無 MCP/外部法源亦可完成 | 案件管理全在本機 SQLite，MCP 僅選用 | `service.py` 皆不依賴 MCP |
| 原始資料不可被 AI 覆蓋 | `victim_statement` 不可覆寫，僅 supplement | `service.py:437-441` |
| 人工確認狀態機 | PENDING_REVIEW / PROVISIONALLY_ACCEPTED / ACCEPTED / REJECTED / ON_HOLD | `candidate_review.py:11-15` |
| SQLite 持久化是 MVP 必要條件 | `CASE_STORAGE_PROVIDER` 預設 `sqlite`，Memory 僅限開發/測試 | `config.py:47` |
| 備份與還原為硬門檻 | `backup_database` 使用 SQLite Online Backup API | `backup.py:29-78` |
| 測試使用虛構資料 | 測試皆使用「虛構」人物與案件 | 測試檔中多次出現「虛構」 |

### 4.2 差異與必須調整（MVP A–C 硬門檻）

| # | v5 要求 | 現況 | 差異 | 調整方式 |
|---|---|---|---|---|
| D-01 | 備份檔具有可辨識的版本資訊 | `backup_database` 僅產生 `workbench_cases-{timestamp}.sqlite3`，無內嵌版本 | 無版本資訊 | 在備份檔中嵌入 `backup_meta` 表（版本、時間、來源資料庫路徑、SHA-256） |
| D-02 | 還原前檢查備份檔完整性 | `restore_database` 僅檢查 `is_file()`，無 integrity_check | 可能還原損毀備份 | 還原前對備份檔執行 `PRAGMA integrity_check`，失敗則拒絕 |
| D-03 | 還原時避免直接覆蓋唯一現存資料 | `restore_database` 直接 `shutil.copy2` + `tmp.replace(dest)` 覆蓋 | 風險：還原失敗會毀損唯一資料庫 | 改為「並存還原」：寫入副檔案（`.restore-tmp`），驗證後才替換；保留原資料庫作為 `.pre-restore` 備份 |
| D-04 | 評估 WAL/journal/暫存檔/附件備份完整性 | `backup_database` 僅備份主 `.db` 檔，無側檔案 | WAL 未檢查點時遺失資料 | 備份前執行 `PRAGMA wal_checkpoint(TRUNCATE)`，並同步備份 `-wal`、`-shm`、`-journal` 若存在 |
| D-05 | 模擬損毀、格式錯誤、版本不相容備份 | 無相關測試 | 未驗證失敗情境 | 新增測試：損毀備份、格式錯誤、版本不相容，驗證原始資料庫不受影響 |
| D-06 | 備份失敗/還原失敗時原始資料不遺失 | 現有測試未驗證此點 | 未驗證 | 新增測試：備份/還原失敗後，原資料庫仍可正常讀寫 |
| D-07 | SQLite 重啟持久化（關閉程序、重開、再讀取） | 有 `test_sqlite_survives_reopen` 但未測試「關閉後重新啟動程序」 | 測試覆蓋可擴充 | 新增測試：寫入後關閉所有連線、新開 SqliteCaseStore 實例、再次讀取 |
| D-08 | 前端備份/還原 UI | 無 UI | 使用者無法透過 UI 執行備份/還原 | 新增 API 端點 + 前端按鈕 |
| D-09 | 備份/還原 API 端點 | 無端點 | 無程式式觸發 | 新增 `POST /api/backup/create`、`POST /api/backup/restore`、`GET /api/backup/status` |

### 4.3 文件與階段標記衝突

| 文件 | 現行標記 | v5 要求 | 衝突 | 處理方式 |
|---|---|---|---|---|
| `project-management/README.md` | 「目前 Phase：Phase 5」 | v5 Phase 1 = MVP A–C | Phase 標記不一致 | 更新為 Phase 1（MVP A–C），說明與 v5 對齊 |
| `backend/app/main.py:62` | `"message": "Phase 5: quality report + prior phases."` | v5 Phase 1 | 訊息不一致 | 同步為 Phase 1 / MVP A–C |
| `backend/app/infrastructure/config.py:64` | `WORKBENCH_PHASE = "phase-5-quality"` | v5 Phase 1 | 相位漂移 | 同步為 `phase-1-mvp-ac`（需與 `test_health_contract.py` 對齊） |
| `test_health_contract.py` | 相位必須與 `project-management/README.md` 一致 | v5 Phase 1 | 測試會擋下相位漂移 | 同步更新 README 與 config |

---

## 5. 可能造成資料遺失、資料外送或安全問題的地方

| 風險 | 位置 | 說明 | 嚴重度 |
|---|---|---|---|
| 還原直接覆蓋唯一資料庫 | `backup.py:94-96` (`tmp.replace(dest)`) | 還原失敗時原資料庫已被覆蓋，無法復原 | 高 |
| 還原前無完整性檢查 | `backup.py:81-97` | 損毀備份可被還原，導致資料庫不可用 | 高 |
| 備份無版本資訊 | `backup.py:38` (`workbench_cases-{timestamp}.sqlite3`) | 無法辨識備份版本相容性 | 中 |
| WAL 未檢查點直接備份 | `backup.py:44` (`src_conn.backup(dst_conn)`) | WAL 模式下若未 checkpoint，備份可能遺失未寫入主檔的資料 | 中 |
| 無並存還原機制 | `backup.py:restore_database` | 沒有「還原到新路徑再比對」的選項 | 中 |
| 預設明文 SQLite（無 passphrase） | `config.py:30` (`CASE_DB_PASSPHRASE = ""`) | 資料庫為明文，依賴 OS 磁碟加密 | 中（取決於部署環境） |
| 資料庫位於使用者家目錄 | `config.py:_default_database_path()` (`~/.local/share/...`) | 可能位於自動同步資料夾（OneDrive 等） | 中 |
| 測試使用暫存目錄（非自動同步） | `backend/tests/` 使用 `tmp_path` | 測試資料安全，無風險 | 低 |
| 前端 Token 存在 sessionStorage | `frontend/workbench/app.js:8` (`sessionStorage`) | 分頁關閉即清除，相對安全 | 低 |
| 無外部 CDN/遙測 | `index.html` CSP | 無資料外送風險 | 低（已安全） |
| Supabase 相關程式碼僅為失效閉鎖 | `auth.py:75-77` (`raise AuthError`) | 不會靜默連外，安全 | 低（已安全） |

---

## 6. 可沿用的程式碼

以下程式碼已符合 v5，可直接沿用，僅需加上測試與文件：

1. `backend/app/domain/cases/service.py` — CaseService（案件 CRUD、原始保護、STALE、分析、確認）
2. `backend/app/infrastructure/persistence/sqlite_store.py` — SQLite 多案件儲存、Revision、Audit
3. `backend/app/infrastructure/persistence/factory.py` — 儲存後端 fail-closed 工廠
4. `backend/app/infrastructure/persistence/db_connect.py` — SQLite/SQLCipher 連線、私有檔案權限
5. `backend/app/infrastructure/backup.py` — `backup_database`（Online Backup API）、`integrity_check`、`encryption_status`（需加強 restore）
6. `backend/app/domain/legal/candidate_review.py` — 人工確認狀態機
7. `backend/app/domain/legal/candidate_quality.py` — 候選分析品質契約
8. `backend/app/domain/revisions/stale.py` — STALE 標記
9. `backend/app/infrastructure/security/auth.py` — 認證邊界（失效閉鎖）
10. `backend/app/infrastructure/security/bff_session.py` — BFF Session、CSRF、Origin
11. `backend/app/infrastructure/security/filesystem.py` — 檔案系統私有權限
12. `frontend/workbench/index.html`、`app.js`、`review.js`、`styles.css`、`.css` — 前端 UI（CSP 已安全）
13. `backend/tests/` 現有測試 — 217 通過，可作為回歸測試基線

---

## 7. 必須調整的部分

| 調整項目 | 檔案 | 優先級 |
|---|---|---|
| 備份檔嵌入版本資訊（backup_meta 表） | `backup.py` | 高（S-03 硬門檻） |
| 還原前 integrity_check + 版本相容性檢查 | `backup.py` | 高（S-03 硬門檻） |
| 並存還原（不直接覆蓋唯一現存資料） | `backup.py` | 高（S-03 硬門檻） |
| WAL checkpoint 與側檔案（-wal/-shm/-journal）備份 | `backup.py` | 高（S-03 硬門檻） |
| 新增 `/api/backup/*` API 端點 | `main_routes_post.py` / 新增模組 | 高 |
| 前端備份/還原 UI 按鈕 | `frontend/workbench/index.html`、`app.js` | 中 |
| 修復 `test_sqlite_backup_roundtrip_if_available`（destination_dir 誤用） | `backend/tests/test_phase1_ac_core.py` | 高（現有測試錯誤） |
| 新增備份/還原、損毀、版本不相容測試 | `backend/tests/test_backup_restore.py`（新檔） | 高（S-03 硬門檻） |
| 擴充 SQLite 重啟持久化測試 | `backend/tests/test_sqlite_store.py` | 中（S-02 硬門檻） |
| 同步 project-management/README.md Phase 標記 | `project-management/README.md` | 中（文件一致性） |
| 同步 config.py WORKBENCH_PHASE 及 main.py message | `config.py`、`main.py` | 中（文件一致性） |
| README.md 安裝/啟動/資料目錄/備份還原說明 | `README.md` | 中 |
| 新增備份/還原操作手冊與安全限制說明 | `docs/product/`（新檔） | 中 |

---

## 8. 現有測試基線

執行命令：`set PYTHONPATH=. && python3 -m pytest backend/tests -q --ignore=backend/tests/test_postgres_backup.py`

結果：**217 passed, 3 failed**

失敗測試：

| 測試 | 失敗原因 | 與 v5 關聯 |
|---|---|---|
| `test_documents_bridge.py::test_import_path_is_repository_legacy_app_in_clean_subprocess[True]` | 子處理序 import 路徑問題 | 與 v5 本機備份無直接關聯，屬既有問題 |
| `test_http_e2e_flow.py::test_http_public_legal_research_route` | 公開法律研究路由測試失敗 | 與 v5 A–C 無直接關聯（法律研究屬 Phase 3） |
| `test_phase1_ac_core.py::test_sqlite_backup_roundtrip_if_available` | `backup_database(str(db), str(bak))` 將檔案路徑當 destination_dir，導致 `bak` 成為目錄而非檔案，`restore_database` 失敗 | **與 S-03 直接相關，需修復測試並加強備份/還原實作** |

---

## 9. 盤點結論

- MVP A–C 的核心功能（案件管理、原始保護、人工確認、STALE、SQLite 持久化、備份）已大量實作，符合 v5 本機優先方向。
- **備份/還原 (S-03) 是最大缺口**：現有 `restore_database` 直接覆蓋唯一資料庫，無完整性檢查、無版本資訊、無並存還原、無 WAL/journal 處理。這是 MVP 驗收的硬門檻，必須先修復。
- **SQLite 重啟持久化 (S-02)** 已有基礎測試，需擴充為「關閉程序、重新啟動、再次讀取」的完整驗證。
- 文件中存在 Phase 標記衝突（README 說 Phase 5，v5 規定 Phase 1 = MVP A–C），需同步。
- 無外部 CDN、遙測、雲端資料庫依賴，後端預設 127.0.0.1，安全基礎良好。

---

## 10. 下一步（已獲執行授權）

1. 撰寫並執行備份/還原加強實作（`backup.py` + 新 API 端點 + 前端 UI）。
2. 新增並執行備份/還原測試（正常、損毀、格式錯誤、版本不相容、失敗不遺失原資料）。
3. 擴充 SQLite 重啟持久化測試。
4. 修復現有備份測試錯誤。
5. 執行完整 pytest 套件，記錄通過/失敗。
6. 同步文件（README、project-management/README、config、main.py）。
7. 產出最終驗收證據（測試結果、備份還原證據、Git 狀態）。