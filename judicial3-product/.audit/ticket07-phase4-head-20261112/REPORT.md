# 票 07：HEAD Phase 4／M0 基線重取報告

- 日期：2026-11-12
- HEAD：`25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`（branch `round1-agnes-provider`）
- 工作區狀態：0 tracked 變更；僅 `.audit/`、`.scratch/` 未追蹤
- 依據：`.scratch/spec-delta-2026-11-12-v3/issues/07-head-baseline-verification.md`
- 本票只讀驗證；**未修改任何產品程式、測試真值或黃金案例**

## 0. 結論摘要

| 項目 | 結果 |
|---|---|
| Phase 4 E2E（無 Key，決定性基線） | **PASS**：30 步中 28 PASS、2 NOT_RUNNABLE、0 FAIL；8/8 驗收項 PASS |
| Phase 4 E2E（有 Key） | **FAIL**（3 次，失敗點各不相同）：keyed 路徑不具可重複性 |
| F-01 破獲條陳可匯出 | **PASS**（無 Key 執行） |
| F-02 三槽位各一 active | **PASS**（Acceptance=1、Solved=1、Transfer=1） |
| F-03 舊條陳／舊問句轉 STALE | **部分 PASS**：條陳與分析草稿 PASS；**問句 F3-1／F3-2／F3-3 FAIL**；F3-6／F3-7 NOT_RUNNABLE |
| M0（複合驗證） | **PASS**：Phase 3 E2E PASS、備份還原 16/16 PASS、測試 190/190 PASS |
| 測試 ID 比對 | 190 / 190，missing 0、extra 0、skip 0 |
| Gate 判定 | **不宣稱 M0 Gate PASS**（見 §8） |

## 1. 執行方式與環境

```
dotnet build src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Debug        # 0 warning / 0 error
dotnet build tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj -c Debug  # 0 warning / 0 error
Judicial3.UiHarness.exe --phase4-e2e --evidence .audit/<dir>                # run1..run4
Judicial3.UiHarness.exe --phase3-e2e --evidence .audit/<dir>/phase3-m0      # M0 旅程
Judicial3.RestoreCheck.exe .audit/<dir>/backup-restore                     # 備份→還原
dotnet test Judicial3.sln -c Debug --nologo                                # 測試真值
dotnet test Judicial3.sln -c Debug --nologo --list-tests                   # 測試 ID
```

每次 Phase 4 E2E 都由 harness 建立全新暫存資料夾（`%TEMP%\judicial3-p4e2e-*`），不共用 DB、不接觸正式案件資料。

AI Key 狀態：執行環境存在 NVIDIA Key（`z-ai/glm-5.3-flash`）。因此：

- run1／run2／run4 走 keyed 路徑，會對外發出真實請求（輸入為虛構 E2E 資料）。
- run3 以 `JUDICIAL3_E2E_AI_KEY`／`J3_API_KEY`／`NVAPI_KEY`／`GEMINI_API_KEY` 清空方式執行，走無 Key 決定性路徑。

## 2. 四次執行（同一 HEAD、同一 harness）

| 執行 | AI | 狀態 | 步數 | PASS | FAIL | NOT_RUNNABLE | 中止點 |
|---|---|---|---|---|---|---|---|
| run1 | 有 Key | FAIL | 21 | 18 | 3 | 0 | `save-solved-brief`（fatal） |
| run2 | 有 Key | FAIL | 8 | 4 | 3 | 1 | `add-participant-victim`（fatal） |
| run3-nokey | 無 Key | **PASS** | 30 | 28 | 0 | 2 | —（完整走完） |
| run4-key | 有 Key | FAIL | 8 | 4 | 4 | 0 | `add-participant-victim`（fatal） |

### 2.1 keyed 失敗簽名（三次互不相同）

| 執行 | 失敗步 | 詳細 |
|---|---|---|
| run1 | `ai-settings-save-key` | `TimeoutException: 等待逾時：AI 連線測試完成` |
| run1 | `ai-regenerate-after-revision` | `TimeoutException: 等待逾時：revision 2 AI 草稿生成未完成` |
| run1 | `save-solved-brief` | `InvalidOperationException: UI 未回應從破獲條陳建立版本`（toast 逾時） |
| run2 | `ai-settings-save-key` | NOT_RUNNABLE：模型輸出非 JSON（`candidates must contain 1 to 4 entries.`，重試 1 次仍失敗） |
| run2 | `ai-generate-analysis-rev1` | `TimeoutException: 等待逾時：AI 草稿生成未完成` → 後續 `confirm-analysis-rev1`、`add-participant-victim` 連鎖失敗 |
| run4 | `ai-generate-analysis-rev1` | 同 run2 連鎖：`confirm-analysis-rev1` 找不到 `#analysis-drafts-container button.btn-secondary` → `add-participant-victim` 逾時 |

> 三次 keyed 執行失敗點不同（run1 為連線/生成逾時＋條陳 toast；run2 為模型輸出結構錯誤；run4 為生成逾時），屬於外部模型服務的非決定性，不是同一條產品路徑的穩定 FAIL。**不得**以任一次 keyed 結果宣稱 F-01／F-02 通過，也不得以 run1 的 `save-solved-brief` 直接斷言產品回歸（無 Key 執行同一步 PASS）。

### 2.2 無 Key 決定性執行（run3）逐步

```
attach-first-run PASS / create-case PASS / append-source-rev1 PASS / set-case-fields PASS
ai-generate-analysis-rev1 NOT_RUNNABLE（無 Key，fail-closed，未產生任何假草稿）
add-participant-victim PASS / add-victim-question PASS / confirm-victim-question PASS
record-victim-answer PASS / save-acceptance-brief PASS / export-acceptance-word PASS
add-participant-suspect PASS / add-suspect-question-neutral PASS / answer-gate-before-confirm PASS
confirm-suspect-question PASS / record-suspect-answer PASS / append-source-rev2 PASS
stale-chain-after-revision PASS / ai-regenerate-after-revision NOT_RUNNABLE（無 Key）
save-solved-brief PASS / rename-to-solved-format PASS / name-pending-probe PASS
export-solved-word PASS / register-transfer-sheet PASS / slot-state-after-solved PASS
attach-second-run PASS / reopen-case-persisted PASS / reopen-readback-chain PASS
no-console-errors PASS / caseid-rename-history PASS
```

驗收項 8/8 PASS（見 `evidence-phase4-exit.json` 的 `acceptance`）：

1. 破獲條陳 E2E PASS（純 UI 驅動）
2. CaseId 不變、名稱可改（`nameOnly=True`、`hasHistory=True`）
3. 問句中立性檢查（prompt 條款 2 條、UI 入口 True）
4. 來源修訂後舊條陳／分析 STALE 與重新生成（R-12）：PASS（AI 重生成 NOT_RUNNABLE）
5. 三槽位（受理／破獲／移送）各一 active、共 3（R-11）
6. 檔名格式與 `NAME_PENDING`（date=1151112、suspect/offense/officer 均符）
7. SQLite 唯讀鏈 21 項 OK、0 項 FAIL
8. 無 Key 時 AI 步驟標 NOT_RUNNABLE、不產生假輸出

## 3. F-01／F-02／F-03 判定

| 功能 | 判定 | 證據 |
|---|---|---|
| F-01 破獲條陳可經 UI 匯出、破獲槽位有版本 | **PASS** | run3 `save-solved-brief`、`export-solved-word`、`slot-state-after-solved` 均 PASS；`Solved v1(active)` |
| F-02 受理／破獲／移送各一 active | **PASS** | `activePerSlot={Acceptance:1,Solved:1,Transfer:1}`、`totalActive=3` |
| F-03 舊條陳轉 STALE | **PASS** | run3 `staleHintVisible=true`；`analysis-drafts-container` 為空（無 Key 無草稿可觀察）；run1（有 Key）`分析草稿 revision 1 已標示 STALE` |
| F-03 舊問句轉 STALE | **FAIL（缺口）** | 見 §4 九列矩陣；UI 於來源 revision 2 後問句仍為「已確認」且回答保留 |

## 4. F-03 九列矩陣（HEAD 實測）

資料來源：

- 問句列：`.audit/ticket07-phase4-head-20261112/probe-f03.txt`（本 HEAD 重跑，隔離暫存檔 DB、schema v8）
- 對照組列：Phase 4 E2E run1／run3 的 UI 觀察 + probe A5
- 「ACTUAL」為實測值，不採信程式碼推測

| # | 問句類型 | EXPECTED | ACTUAL | 判定 | 證據 |
|---|---|---|---|---|---|
| F3-1 | 人工建立、草稿、有來源連結 | `Stale` | `Draft` | **FAIL** | probe A3 |
| F3-2 | 人工建立、已確認、無回答、有來源連結 | `Stale` | `Confirmed` | **FAIL** | probe A2 |
| F3-3 | 人工建立、已確認、有回答、有來源連結 | `Stale` | `Confirmed`（回答仍保留） | **FAIL** | probe A1；run3 `questionsText` 顯示「已確認」＋原回答 |
| F3-4 | 人工建立、已拒絕、有來源連結 | `Rejected` | `Rejected` | PASS | probe A4 |
| F3-5 | 人工建立、已確認、無來源連結 | `Confirmed` | `Confirmed` | PASS | probe A10 |
| F3-6 | AI 產生、已確認、有來源連結 | `Stale` | 無法判定 | **NOT_RUNNABLE** | probe A8：`question` 無 `origin`／`source_revision` 欄位（欄位僅 `id,case_id,participant_id,content,purpose,review`） |
| F3-7 | AI 產生、已確認、有回答 | `Stale` | 無法判定 | **NOT_RUNNABLE** | 同上（無 `origin` 可區分 AI／人工） |
| F3-8 | 已確認分析草稿（對照組） | `Stale` | `Stale` | PASS | probe A5；run1 UI「分析草稿 revision 1 已標示 STALE」 |
| F3-9 | 舊條陳（對照組） | `Stale` | `Stale`＋提示 | PASS | run3 `stale-chain-after-revision` PASS、`staleHintVisible=true` |

### 4.1 伴隨的結構性證據（供票 03 使用，不列為 F-03 驗收列）

| 檢查 | EXPECTED | ACTUAL | 判定 |
|---|---|---|---|
| A6 `Confirmed→Stale` 直接 SQL | REJECT（現行） | `SQLite Error 19: invalid question review transition` | 證實現行 trigger 禁止此轉換 |
| A7 `Draft→Stale` 直接 SQL | ALLOW | ALLOW | 通過 |
| D1 | 問句應能判定來源修訂影響 | 無 `source_revision`，來源修訂後不會 STALE | 缺口 |
| D2 | 已確認問句可轉 Stale | trigger 只允許 Draft→Confirmed/Rejected/Stale | 缺口 |
| D3 | `AppendSource` 應連動問句 | 僅 UPDATE `analysis_draft` 與 `brief` | 缺口 |

> 票 07 只記錄，**未**修產品程式。修正指向票 03（問句 STALE 契約）與票 04（依賴連鎖）。

## 5. 可重複性判定

| 比較 | 結果 |
|---|---|
| 同一 keyed 路徑連續執行 | **不一致**（run1／run2／run4 失敗點不同） |
| 無 Key 決定性路徑 | run3 完整 30 步 PASS；本票以 run3 作為 Gate 基線 |
| 歷次無 Key 執行（前次 `.audit/phase4-exit-e2e-20261112`） | 同為 30 步 PASS、8/8 驗收 PASS（僅作歷史對照，不當 HEAD 證據） |

結論：**可重複性只在無 Key 決定性路徑成立**；keyed 路徑應以「外部服務不穩定」另行記錄，不得混入 Gate 判定。

## 6. M0 複合驗證（無 `--m0-e2e` 旗標）

`tools/Judicial3.UiHarness` 僅提供 `--phase3-e2e` 與 `--phase4-e2e`；**沒有** `--m0-e2e`。依票規如實以既有可執行項目組合驗證：

| M0 元件 | 執行 | 結果 |
|---|---|---|
| 使用者旅程端到端（Phase 3） | `--phase3-e2e`（無 Key） | **PASS**：15 步全 PASS，含建立案件→來源→問句→回答→條陳→Word→重開讀回→唯讀鏈 |
| 使用者旅程端到端（Phase 4） | run3（無 Key） | **PASS**（見 §2.2） |
| 備份→還原→讀回 | `Judicial3.RestoreCheck` | **PASS 16/16**：`integrity_check=ok`、`foreign_key_check` 0 列、DB SHA-256 相同、原目錄零變動、`user_version=8` |
| 測試旅程 | `dotnet test Judicial3.sln` | **PASS 190/190**、0 失敗、0 略過 |

Phase 3 證據：`phase3-m0/evidence-ai-unavailable.json`（`status=PASS`；`ai-generate-analysis` 為 NOT_RUNNABLE 且不產生假草稿）。
備份還原證據：`backup-restore/restore-evidence.json`、`backup-restore.log`。

## 7. 測試 ID 比對（190 不得少、不得 Skip）

```
current=190 baseline=190
missing=0 extra=0
diff_lines=0
```

- `test-list.txt`：190 個唯一識別碼（Ai 21 / Architecture 5 / Domain 16 / Privacy 6 / Storage 136 / TemplateCheck 6）
- `test-run.txt`：各組 `失敗 0、略過 0`，合計 190
- `test-baseline-diff.txt`：0 bytes（無差異）

## 8. Gate 判定與限制

- **Phase 4 功能基線（無 Key）：PASS**；F-01／F-02 通過。
- **F-03 問句 STALE：FAIL**，不得以條陳 PASS 代替；票 03／04 未完成前，M0 不得宣稱完整 PASS。
- **不宣稱 M0 Gate PASS**：本票只重取 Phase 4／M0 的**可執行基線**；L0／G1／B0 之人工作業與公司實機證據不在本票範圍，且未有新證據。
- keyed 路徑非決定性，僅作觀察記錄。
- 證據限制：harness 未輸出截圖檔，UI 觀察以 DOM 文字快照（`questionsText`、`staleUiObservation`、toast、`slotSummary`）保存；此為本票已知限制。

## 9. 證據檔案與 SHA-256

| 檔案 | bytes | SHA-256 |
|---|---|---|
| `../ticket07-phase4-head-20261112-run1/evidence-phase4-exit.json` | 8767 | `A39A0075A058407DDD9384C777309997936BD662F23B13DAC986DDF8E876E594` |
| `../ticket07-phase4-head-20261112-run1/run-console.txt` | 4095 | `48E666A7EA59E86A6FFA697E05F877CE9B3D04DE4EA8A45DAC3D27436A65DE8C` |
| `../ticket07-phase4-head-20261112-run2/evidence-phase4-exit.json` | 2891 | `CB72CB946F166391E8F61B2499E9D74B308EE00FB569AE7B00D112385489C547` |
| `../ticket07-phase4-head-20261112-run3-nokey/evidence-phase4-exit.json` | 24841 | `011FD2990382C7C9EA82C11425CD6577CE34BD17F0A2FACE493749BA31331F47` |
| `../ticket07-phase4-head-20261112-run3-nokey/run-console.txt` | 5055 | `B2D64B1CF1069652C0764E584210DA538D54A4CA25B7EFB5151F1FDA07274047` |
| `../ticket07-phase4-head-20261112-run4-key/evidence-phase4-exit.json` | 2775 | `D134EBF073C72B84C154083264622823EAA9B295DE600CB766B1A434E63967D8` |
| `probe-f03.txt` | 4697 | `98EE1127117F43BABD09CA4E6AB7A14E89C4C1E4ED9AA6214FDC5C609AC12B95` |
| `backup-restore/restore-evidence.json` | 10270 | `2C63A914AE84B753E91AD711A71C2C1BEEBEE613C6B66422E6BCD3EB30F460CF` |
| `backup-restore.log` | 3213 | `FAE814CDFA016DBD1F648E0EADC166C931DF0A6EEBF66EF40217FFE2F556AD3D` |
| `phase3-m0/evidence-ai-unavailable.json` | 9802 | `3B41573FA3FBCE4DFB6893DA7F1AEBC5ADC36B0A8F0EB055159DE0C1A1184773` |
| `test-run.txt` | 8436 | `88CBAD2A3ED505C31BEAFFCD39948E23EDDF2A0205B006B2D8536911A329A70B` |
| `test-list.txt` | 19463 | `6F99C3E9FCF8C0067AB89E81C55F4B23FC19D9A20B3D944AA18B595DD9BF23F9` |
| `test-baseline-diff.txt` | 0 | `E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855` |

## 10. 反向驗收自檢（票規 Negative Tests）

| 反向條件 | 本票處置 |
|---|---|
| 把 NOT_RUNNABLE 記成 PASS | 未發生：run3 的 2 個 AI 步明確記 NOT_RUNNABLE，驗收項 4 亦標註 |
| 只跑一次就宣稱可重複 | 未發生：共 4 次（3 keyed + 1 無 Key） |
| 以舊報告代替 HEAD 實測 | 未發生：全部證據產於本目錄；舊 `.audit/phase4-exit-e2e-20261112/` 僅作歷史對照 |
| 測試 ID 少於 190 或含 Skip | 未發生：190/190、0 skip |
| AI 無 Key 卻產生假輸出 | 未發生：無 Key 時 `analysis-drafts-container=''` |
| 已確認且有回答的問句直接記 PASS | 未發生：F3-3 以 probe 實測記 FAIL |
| 以修改測試真值讓 F-03 通過 | 未發生：未改測試 |

## 11. 後續指向

- 票 03：新增 `question.source_revision`／`origin`、放寬 `question_review_transition` 允許 `Confirmed → Stale`、`AppendSource` 標記受影響問句。
- 票 04：修補來源修訂後的依賴連鎖與重新生成。
- Ticket 08 另案執行；07 不涉及 DOCX 模板。
