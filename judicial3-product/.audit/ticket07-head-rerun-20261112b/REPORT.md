# 票 07：HEAD Phase 4／M0 基線重取報告（第二輪重跑）

- 日期：2026-11-12
- HEAD：`25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`（branch `round1-agnes-provider`）
- 工作區：0 tracked 變更（僅 `.audit/`、`.scratch/` 未追蹤）
- 與前輪 `.audit/ticket07-phase4-head-20261112/` 同一 HEAD；本輪為**獨立重跑**，不引用前輪作為證據（僅作歷史對照）
- 性質：唯讀驗證。**未修改任何產品程式、測試真值或黃金案例**

## 0. 結論摘要

| 項目 | 結果 |
|---|---|
| Phase 4 E2E（無 Key，決定性） | **PASS ×2**：各 30 步中 28 PASS、2 NOT_RUNNABLE、0 FAIL；8/8 驗收項 PASS |
| 可重複性 | **PASS**：run1／run2 各自全新暫存資料夾，結果一致 |
| Phase 3 E2E（M0 旅程，無 Key） | **PASS**：15 步全 PASS；ai-available NOT_RUNNABLE（不杜撰） |
| 備份→還原 | **PASS 16/16**：integrity_check=ok、foreign_key_check 0 列、dump 一致、原目錄零變動、user_version=8 |
| 測試真值 | **190/190 通過、0 失敗、0 略過** |
| 測試 ID 比對 | 190/190 method-level 一致；4 列 InlineData 參數字元差異為**基線檔自身的編碼損壞**（見 §7），非測試變更 |
| F-01 破獲條陳可匯出 | **PASS** |
| F-02 三槽位各一 active | **PASS**（Acceptance=1、Solved=1、Transfer=1） |
| F-03 問句 STALE | **3 FAIL／3 NOT_RUNNABLE／3 PASS**（九列矩陣，見 §4） |
| keyed 路徑 | 本輪**未執行**（避免對外發出真實請求；前輪 3 次 keyed 失敗簽名仍為歷史觀察） |
| Gate 判定 | **不宣稱 M0 Gate PASS**（見 §8） |

## 1. 執行方式與環境

```
dotnet build src/Judicial3.Desktop + tools/Judicial3.UiHarness + tools/Judicial3.RestoreCheck   # 0 warning / 0 error
Judicial3.UiHarness.exe --phase4-e2e --evidence .audit/ticket07-head-rerun-20261112b/run1-nokey
Judicial3.UiHarness.exe --phase4-e2e --evidence .audit/ticket07-head-rerun-20261112b/run2-nokey
Judicial3.UiHarness.exe --phase3-e2e --evidence .audit/ticket07-head-rerun-20261112b/phase3-m0
Judicial3.RestoreCheck.exe .audit/ticket07-head-rerun-20261112b/backup-restore
dotnet test Judicial3.sln -c Debug --nologo                # 190/190
dotnet test Judicial3.sln -c Debug --nologo --list-tests   # ID 比對
dotnet run --project .scratch/v3-probe -- probe-f03.txt    # F-03 隔離探針
```

- 每次 E2E 由 harness 建立全新暫存資料夾（`%TEMP%\judicial3-e2e-*`），不共用 DB、不接觸正式案件資料。
- AI Key：執行環境以 `JUDICIAL3_E2E_AI_KEY`／`J3_API_KEY`／`NVAPI_KEY`／`GEMINI_API_KEY` 清空執行，全部走**無 Key 決定性路徑**；未對外發出真實 AI 請求。
- 本輪未跑 keyed 路徑：前輪已證明 keyed 非決定性（3 次失敗點互不相同），重跑只會對外發請求、不產生新 Gate 資訊。

## 2. Phase 4 E2E（無 Key）兩次執行

| 執行 | 狀態 | PASS | NOT_RUNNABLE | FAIL | 驗收 |
|---|---|---|---|---|---|
| run1-nokey | PASS | 28 | 2 | 0 | 8/8 |
| run2-nokey | PASS | 28 | 2 | 0 | 8/8 |

NOT_RUNNABLE 兩步（正確 fail-closed，無假輸出）：

- `ai-generate-analysis-rev1`：無 Key，「尚未設定 API Key」；`analysis-drafts-container` 為空。
- `ai-regenerate-after-revision`：無 Key，R-12 重新生成步驟如實標記。

關鍵步驟（兩次一致）：`answer-gate-before-confirm` PASS（回答閘門）、`stale-chain-after-revision` PASS（條陳 STALE＋提示；分析因無 Key 無草稿）、`slot-state-after-solved` PASS（三槽位）、`caseid-rename-history` PASS。

## 3. F-01／F-02 判定

| 功能 | 判定 | 證據 |
|---|---|---|
| F-01 破獲條陳可經 UI 匯出、破獲槽位有版本 | **PASS** | `save-solved-brief`、`export-solved-word`（20261112-222945-Solved-v.docx，sha256 ef611c6b…）、`slot-state-after-solved` |
| F-02 受理／破獲／移送各一 active | **PASS** | `activePerSlot={Acceptance:1,Solved:1,Transfer:1}`、`totalActive=3` |

## 4. F-03 九列矩陣（本輪探針重跑，隔離 DB，schema v8）

資料來源：`probe-f03.txt`（SHA-256 `3B2547B4…3B5787`）。三態記錄，不得以條陳 PASS 代替問句判定。

| # | 問句類型 | EXPECTED | ACTUAL | 判定 | 證據 |
|---|---|---|---|---|---|
| F3-1 | 人工、草稿、有來源連結 | `Stale` | `Draft` | **FAIL** | probe A3 |
| F3-2 | 人工、已確認、無回答、有來源連結 | `Stale` | `Confirmed` | **FAIL** | probe A2 |
| F3-3 | 人工、已確認、有回答、有來源連結 | `Stale` | `Confirmed`（回答保留） | **FAIL** | probe A1 |
| F3-4 | 人工、已拒絕、有來源連結 | `Rejected` | `Rejected` | PASS | probe A4 |
| F3-5 | 人工、已確認、無來源連結 | `Confirmed` | `Confirmed` | PASS | probe A10 |
| F3-6 | AI、已確認、有來源連結 | `Stale` | 無法判定 | **NOT_RUNNABLE** | probe A8：`question` 無 `origin`／`source_revision` 欄位 |
| F3-7 | AI、已確認、有回答 | `Stale` | 無法判定 | **NOT_RUNNABLE** | 同上 |
| F3-8 | 已確認分析草稿（對照） | `Stale` | `Stale` | PASS | probe A5 |
| F3-9 | 舊條陳（對照） | `Stale` | `Stale`＋提示 | PASS | run1/run2 `stale-chain-after-revision` |

探針總結：5/9 判定列 PASS（含 A6／A7 trigger 行為）；`Confirmed→Stale` 被 trigger 拒絕（`SQLite Error 19: invalid question review transition`）、`AppendSource` 僅 UPDATE `analysis_draft` 與 `brief`——兩處結構性缺口與前輪一致。修正屬票 03。

## 5. M0 複合驗證（無 `--m0-e2e` 旗標，如實以既有項組合）

| M0 元件 | 執行 | 結果 |
|---|---|---|
| 使用者旅程（Phase 3） | `--phase3-e2e`（無 Key） | **PASS** 15 步；含唯讀 SQLite 鏈、Word SHA 一致、重開讀回 |
| 使用者旅程（Phase 4） | run1＋run2（無 Key） | **PASS**（§2） |
| 備份→還原→讀回 | RestoreCheck | **PASS 16/16**；還原檔 SHA 與備份一致（75C3649C…）、原目錄零變動 |
| 測試旅程 | `dotnet test` | **PASS 190/190**、0 skip |

## 6. 測試 ID 比對

- `test-list.txt`：190 個唯一識別碼（來自 `--list-tests`，CRLF 正規化）
- 基線：`.scratch/spec-delta-2026-11-12-v3/TEST_BASELINE_HEAD.txt`（190 個識別碼）
- 比對結果：**method-level diff = 0**（沒有任何測試被刪除、改名或 Skip）

### 6.1 已知的 4 列字元差異（非測試變更）

`WebMessageTrustBoundaryTests` 的 4 個 InlineData 參數含中文字串，本輪實測輸出正確顯示「移送書」等字，基線檔內同位置為亂碼（`蝘駁…`／PUA 字元）。以 method-level（去除 InlineData 參數）比對完全一致；測試原始碼（`WebMessageTrustBoundaryTests.cs:210-226`）自 HEAD 未變。判定為**基線檔案當初產出時的編碼損壞**，記錄為證據瑕疵，不影響 190/190 結論。原始 diff 保存於 `test-baseline-diff.txt`。

## 7. 可重複性判定

| 比較 | 結果 |
|---|---|
| 無 Key 決定性路徑連續兩次 | **一致**（run1＝run2：28 PASS／2 NOT_RUNNABLE／8/8 驗收） |
| keyed 路徑 | 本輪未執行（§1）；非決定性結論沿用前輪歷史觀察，不混入 Gate 判定 |

## 8. Gate 判定與限制

- Phase 4 功能基線（無 Key）：**PASS**；F-01／F-02 通過。
- **F-03 問句 STALE：FAIL**（3 列）＋ NOT_RUNNABLE（2 列）；票 03／04 完成前 M0 不得宣稱完整 PASS。
- **不宣稱 M0 Gate PASS**：本票只重取可執行基線；L0／G1／B0 之人工作業與公司實機證據不在範圍。
- 證據限制：harness 未輸出截圖檔，UI 觀察以 DOM 文字快照與 console 記錄保存。
- 前輪 keyed 觀察（3 次失敗簽名互不相同）為歷史對照，非本輪證據。

## 9. 證據檔案與 SHA-256

| 檔案 | SHA-256 |
|---|---|
| `run1-nokey/evidence-phase4-exit.json` | `F80BF79F6D0D99B95B7B35B94F18B7000C5002F939BABCC2921BE1A3A259105E` |
| `run2-nokey/evidence-phase4-exit.json` | `259E616309045181F80EE211087DED6E916E6591E1504A79CC9A8AF1025A3211` |
| `phase3-m0/evidence-ai-unavailable.json` | `AABDD4B94B15CD85C08D1E4EBACFF9D88CF5AE1F205634D7757C95E77B81B7CC` |
| `backup-restore/restore-evidence.json` | `1C2BD3C3BD7B43061D08DFF04C4F0DD8F3FC32DF61804B295D24FC884D8B912A` |
| `probe-f03.txt` | `3B2547B44DED9FB6A161502963D0FB5CF8BB0C354C45799055F9691C853B5787` |
| `test-list.txt` | `B6CC4EFF9B7FD75563D0D96E6CAD0BAA9AB748E1E3991B4CBD39DF998DFA2C95` |
| `baseline-ids.txt` | `6013BF0810DF443C073C00C361680CBB98C2A9995B09D0231BE03F8A1E70D5C0` |
| `test-baseline-diff.txt` | `07E74F893BB149206B5B2E5487D94CC4C67F3C6A193091E90C805E86D174FC9D` |
| `test-run.txt` | 本票產出（測試真值摘要） |
| `run-console.txt` | 本票產出（執行摘要） |

## 10. 反向驗收自檢

| 反向條件 | 本票處置 |
|---|---|
| 把 NOT_RUNNABLE 記成 PASS | 未發生：AI 步驟兩次皆記 NOT_RUNNABLE |
| 只跑一次就宣稱可重複 | 未發生：兩次全新暫存資料夾 |
| 以舊報告代替 HEAD 實測 | 未發生：全部證據產於本目錄 |
| 測試 ID 少於 190 或含 Skip | 未發生：190/190、0 skip；4 列字元差異已查明為基線檔編碼損壞（§6.1） |
| AI 無 Key 卻產生假輸出 | 未發生：`analysis-drafts-container` 為空 |
| 已確認且有回答的問句直接記 PASS | 未發生：F3-3 以探針實測記 FAIL |
| 以修改測試真值讓 F-03 通過 | 未發生：未改任何測試 |

## 11. 後續指向

- 票 03：`question.source_revision`／`origin`、放寬 `Confirmed → Stale`、`AppendSource` 標記受影響問句（使用者已指示優先處理）。
- 票 04：依賴連鎖與重新生成。
- 票 08 另案（同日執行，見 `.audit/ticket08-docx-preview-20261112b/`）。
