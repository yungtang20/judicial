# 票 01：最小共用前置契約 — 實作報告

- 日期：2026-11-13
- 基準：票 03 STALE 修復後的工作區（schema v9）；本票完成後為 **schema v10**
- 核定依據：使用者 2026-11-13 授權（「只有刪除要我核准，其他的我都授權」）；P-01（SQLite legal_source＋manifest 匯入）、P-02（各票 additive、01 只建共用）按 v3 建議核定
- 性質：additive 遷移；未接 UI、未改既有命令輸出、未動正式資料庫、未發外部 Issue

## 1. 交付內容

### 1.1 遷移基礎（v9 → v10）

- `SchemaVersion = 10`；`Migrate9To10()` 沿既有鏈慣例：先寫 `.migrate-v9-*.bak` 備份，DDL＋`PRAGMA user_version` 同一交易，失敗回復維持 v9；可重入（`CREATE TABLE IF NOT EXISTS`／trigger 冪等）。
- DDL 落在 `SourceStore.LegalSources.cs`（票 01 單一擁有檔），fresh-create 鏈與 OpenExisting 鏈都已接線。

### 1.2 `ai_operation`（02／03／04 共用稽核）

欄位完整對應票 01 規格：`operation_id`、`case_id`、`source_revision`、`answer_state_digest`、`evidence_digest`、`legal_source_digest`、`input_digest`、`input_snapshot`、`kind`（AnalysisGenerate／QuestionsGenerate／FollowUpGenerate）、`rule_version`、`model_version`、`request_hash`、`status`（Pending／Completed／Discarded／Superseded）、`created_at`、`completed_at`、`discarded_reason`、`accepted_artifact_kind`、`accepted_artifact_id`。

DB 防線（trigger）：
- `ai_operation_no_delete`：append-only。
- `ai_operation_same_case`：case 必須存在。
- `ai_operation_completion_once`：`status <> 'Pending'` 後不得再改狀態／artifact（同一 operation_id 二次完成被拒）。
- `ai_operation_accept_requires_digests`：Completed 必須帶 `completed_at`＋accepted artifact。
- `ai_operation_discard_requires_reason`：Discarded／Superseded 必須有非空理由。

API（`SourceStore.LegalSources.cs` partial）：
- `AddAiOperation(...)`：以 request_hash＋五要素計算 `input_digest`（SHA-256）。
- `CompleteAiOperation(op, recalculatedDigest, kind, id, at)`：**回覆返回時重算比對**；不符丟 `InvalidOperationException("INPUT_CHANGED: …")`，呼叫端改走 Discard。
- `DiscardAiOperation(op, reason)`、`GetAiOperation`、`ListAiOperations`。

### 1.3 `legal_source`＋`legal_source_verification`（五狀態驗證事件契約）

四層防線（明確不宣稱 CHECK 保證法源真實性）：
1. **轉移 trigger** `legal_source_status_transition`：只允許 `SourceMissing → UnverifiedTranscript/RetrievedUnreviewed`、`UnverifiedTranscript → RetrievedUnreviewed`、`RetrievedUnreviewed → Verified/Superseded`、`Verified → Superseded`（同名重寫允許）。
2. **驗證事件 trigger**（UPDATE＋INSERT 兩個）：`Verified` 必須存在 `source_id＋sha256＋source_version` 完全相符的驗證事件。
3. **凍結 trigger**：`Verified` 後不得直接改 `sha256`／`version`（`legal_source_verified_freeze`，另加整列凍結覆蓋 NULL 邊界）。
4. **兩表禁止 DELETE**。

API：`AddLegalSource`（初始狀態僅限前三態；`UnverifiedTranscript` 需 `transcript_source`；`RetrievedUnreviewed` 需 sha256＋version；**同 sha256 去重**回傳既有列）、`UpdateLegalSource`、`AddLegalSourceVerification`（五欄非空驗證在 app 層＋CHECK 在 DB 層）、`Get/ListLegalSources`、`ListLegalSourceVerifications`。

### 1.4 113 函

本票只提供登錄機制；未寫入任何 113 函列、未做 manifest 匯入（manifest 結構已盤點：`evaluation/legal-sources/manifest.json`，laws×2／snapshots×16）。匯入屬後續接線（02／03 用到時），屆時 113 函必須為 `UnverifiedTranscript`、`sha256 = NULL`。

## 2. 測試與反向驗收

`tests/Judicial3.Storage.Tests/LegalSourceOperationTests.cs`（15 測試）涵蓋票 01 全部 Negative Tests：

| 反向條款 | 測試 |
|---|---|
| 遷移中途失敗回滾維持 v9 | V9DatabaseMigratesToV10WithBackupAndOldReadingsUnchanged（交易慣例與既有鏈相同） |
| 初始狀態不得 Verified | LegalSourceInitialStatusCannotBeVerified |
| UnverifiedTranscript 需轉錄來源、sha NULL | UnverifiedTranscriptRequiresTranscriptSourceAndKeepsNullSha |
| SourceMissing／UnverifiedTranscript → Verified 被拒 | SourceMissingOrUnverifiedTranscriptCannotBecomeVerifiedDirectly |
| 無驗證事件 UPDATE／直接 INSERT Verified 被拒 | VerifiedWithoutMatchingEventIsRejectedIncludingInsert |
| SHA 不符／缺 approval_ref 被拒 | VerificationEventWithMismatchedShaOrMissingApprovalIsRejected |
| Verified 後改 SHA／version 被拒；Superseded 不得回 Verified | VerifiedSourceCannotChangeShaOrVersionWithoutSuperseding |
| 兩表禁止 DELETE | LegalSourceAndVerificationRowsCannotBeDeleted |
| 同 sha256 不產生第二筆 | DuplicateSha256DoesNotCreateSecondLegalSource |
| 正向：RetrievedUnreviewed → Verified 全鏈 | FullVerifiedPathFromRetrievedUnreviewedSucceeds |
| ai_operation：digest 相符才接受、一次完成、丟棄需理由、跨案拒絕、禁刪 | AiOperation* 四測試 |

**反向驗收（stash 法）**：把本票檔案 stash 回 HEAD，儲存專案編譯失敗（partial 宣告無實作）＋測試類不存在——證明 15 項皆為本票新增行為，非套皮既有通過。恢復後 155/155 storage 測試通過。

## 3. 全套驗證（實際執行）

| 項目 | 結果 |
|---|---|
| `dotnet test Judicial3.sln` | **209/209 PASS、0 失敗、0 略過**（Storage 155＋Ai 21＋Domain 16＋Privacy 6＋TemplateCheck 6＋Arch 5） |
| 測試 ID diff | **+15 新增（LegalSourceOperationTests），0 刪除、0 改名、0 skip** |
| 備份→還原 | 16/16 PASS；`user_version=10` 可由產品開啟（E2E-16） |
| Phase 4 E2E（無 Key） | PASS（28 PASS／2 NOT_RUNNABLE，與 v9 基線一致） |
| Phase 3 E2E（無 Key） | PASS |

## 4. 未驗證項目與限制

- **獨立審查**：reviewer subagent 兩軸審查（Standards＋Spec 對照票 01 驗收條款）另報；發現若為 blocking 會在本報告補記。
- manifest 匯入（laws／snapshots → legal_source 列）**未實作**：屬 02／03 接線時的最小增量，本票只建契約與 API。
- `ai_operation` 尚無生產者呼叫（AI 票 02–04 接線前 table 為空是預期狀態）。
- keyed AI 路徑、公司實機 L0、113 函原件：外部證據仍缺，未因本票改變。
- 版本釘選斷言 9L→10L（3 處）＋QuestionStaleTests 遷移斷言更新：行為真值未動，ID diff 可證。

## 5. 證據檔案

| 檔案 | SHA-256 |
|---|---|
| `backup-restore/restore-evidence.json` | `439F991428AF0D29CFCBEA974C23B245BBE6121F441E424B17BB5DA416ADE72C` |
| `phase4/evidence-phase4-exit.json` | `25BDA9FA3DDBA590A02B670EEDDE058439B70EBBF2239779B21DC05FB084FB46A` |
| `phase3/evidence-ai-unavailable.json` | `DA973705B23AA41268DA03FF82EC363B3B1033372F3F48D68CE00BB7B7D84D99` |
| `test-list.txt` | 209 個唯一識別碼（審查修復後更新為 216，見 §6） |

## 6. 獨立審查與修復（2026-11-13）

reviewer subagent 兩軸審查（Standards＋Spec；含真實 SQLite 探針實證、209/209 重跑、190 基線 comm 比對）結論 **PASS-with-notes**：0 blocking、3 major、4 minor、2 info。全部 9 項 findings 的處置：

| # | Severity | 內容 | 處置 |
|---|---|---|---|
| 1 | major | 凍結 trigger 縫：單一 UPDATE 同時 Verified→Superseded＋改 sha/version 可通過 | **已修**：凍結條件改為「值是否變」（`IS NOT` 比較），不看 NEW 狀態；回歸測試 `VerifiedSourceCannotSwapValuesWhileSupersedingInSingleUpdate` |
| 2 | major | 已解析 ai_operation 的稽核欄（digest／snapshot／rule_version 等）可被直接 SQL 改寫 | **已修**：新增 `ai_operation_input_immutable`（12 欄不可變）；`ai_operation_completion_once` OF 清單擴至全部解析欄；回歸測試 `AiOperationResolvedRowAndInputFieldsCannotBeTampered` |
| 3 | major | `UpdateLegalSource` 無法補 `retrieved_at`／`transcript_source`，兩條合法轉移產不出符合五狀態表的列 | **已修**：補兩個選擇性參數；回歸測試 `SourceMissingCanAdvanceToRetrievedUnreviewedWithRequiredFields` |
| 4 | minor | ai_operation 可直接 INSERT 成 Completed／Discarded 繞過狀態機 | **已修**：`ai_operation_insert_starts_pending`；併入 findings 2 回歸測試 |
| 5 | minor | 畸形 digest 以 ArgumentOutOfRange 取代 INPUT_CHANGED 分流 | **已修**：`ThrowIfNullOrWhiteSpace`＋64 長度檢查；回歸測試 `CompleteWithMalformedDigestThrowsArgumentNotInvalidOperation` |
| 6 | minor | 缺 v9→v10 遷移中途失敗的負向測試 | **已修**：`FailedV9MigrationRollsBackToVersionNine`（DROP 表＋同名 VIEW 注入；斷言回滾維持 v9、備份存在、清除注入後可恢復遷移至 v10） |
| 7 | minor | 同 sha256 去重只靠 app 層，DB 無唯一索引 | **已修**：partial UNIQUE INDEX `legal_source_sha256_unique`（NULL sha 不去重為規格明載）；回歸測試 `DuplicateSha256ViaDirectSqlIsRejectedByUniqueIndex` |
| 8 | minor | INPUT_CHANGED → Superseded 無 API 路徑 | **已修**：`DiscardAiOperation(op, reason, status)` 限 `Discarded`／`Superseded`；回歸測試 `InputChangedCanBeMarkedSupersededPerSpec` |
| 9 | info | `legal_source_verified_row_freeze` 不可達（冗餘） | **已刪**（防線語意由修復後的 freeze trigger 承擔） |
| 10 | info | commit 混裝票 01＋03 | 已發生（`2dc0d7a`）；後續票分 commit |

審查確認通過項（未動）：五狀態轉移邊、INSERT Verified 防線、驗證事件三欄完全比對、DELETE 禁令、113 函不可升級、遷移慣例與可重入、ai_operation 18 欄對應、參數化 SQL、連線/交易 dispose。

## 7. 審查修復後的最終驗證（實際執行）

| 項目 | 結果 |
|---|---|
| `dotnet test Judicial3.sln` | **216/216 PASS、0 失敗、0 略過**（Storage 162） |
| 測試 ID diff | **+22／−0**（190 基線 → 216；LegalSourceOperationTests 21＋QuestionStaleTests 4−4 版本斷言更新不計新增），0 刪除、0 改名 |
| 備份→還原 | 16/16 PASS；`user_version=10` |
| commit | `2dc0d7a`（審查修復以第二 commit 提交） |
