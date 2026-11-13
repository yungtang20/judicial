# 本機現況與 F-03 判定（LOCAL_STATE_AUDIT_v3）

- 基準：HEAD `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`、分支 `round1-agnes-provider`
- 性質：唯讀＋隔離探針；未改產品程式、未碰正式 DB

---

## 1. 工作區

| 路徑 | Git | 角色 |
|---|---|---|
| `D:\工作用\judicial\judicial3-product` | 是（唯一權威） | 程式／測試／`.scratch`／`.audit` |
| `D:\工作用\judicial` | 否 | 上層資料夾 |
| `D:\徐玉蘭\judicial` | 否 | 文件交付目錄 |

- `git status --porcelain=v1`：只有未追蹤的 `.scratch/spec-delta-2026-11-12/`、`-v2/`、`-v3/`、`.scratch/v3-probe/`、`.audit/v3-probe-20261112/`。
- 已追蹤檔案變更：0。
- 單一 worktree。

---

## 2. 程式落點（v3 需要的證據）

| 主題 | 檔案／位置 | 事實 |
|---|---|---|
| schema 版本 | `SourceStore.cs:12` | `SchemaVersion = 8` |
| 問句表 | `SourceStore.cs:65-72` | 欄位只有 `id,case_id,participant_id,content,purpose,review`；無 `source_revision`、無 `origin` |
| 問句 trigger | `SourceStore.cs:88-92` | `Draft → Confirmed/Rejected/Stale`；**Confirmed 不可轉 Stale** |
| 來源 append | `SourceStore.cs:385-400` | 只 UPDATE `analysis_draft` 與 `brief`，**未 UPDATE `question`** |
| 問句新增 | `ContentStore.cs:118` | 寫入 `review='Draft'`；無來源版本欄位 |
| 問句確認 | `ContentStore.cs:154` | 只允許 `review='Draft'` 更新 |
| 回答閘門 | `ContentStore.cs:201`；`CaseContent.cs:105` | 只有 `Confirmed` 問句可回答 |
| 條陳 STALE | `SourceStore.cs:391-400` | `Confirmed` 且 `source_revision < 新 revision` 的 brief 轉 Stale |
| 分析 STALE | `SourceStore.cs:385-390` | 全部 `Draft/Confirmed` 轉 Stale |
| 階段推導 | `Program.cs:303-306` | 檔名關鍵字；不得當程序完成證明 |
| 案件階段 P-03 | `SPEC_DELTA_v2 §4.7` | 建議 `case_stage_event`，未核定 |
| 法源 | `surgical-refactor/09` manifest | 資產存在，產品未消費 |
| 113 函 | 外部文件 | 只有二手轉錄，無官方原件 |

---

## 3. F-03 矛盾：判定與證據

### 3.1 兩份文件的說法

- `LOCAL_STATE_AUDIT.md`（v2）：「來源修訂後，已產生問句**不會**轉 STALE。」
- `07-head-baseline-verification.md`（v2）：「F-03：來源修訂後，舊條陳與舊問句轉 STALE。」

這兩句不是同一層次：前者描述**現況**，後者描述**需求**。v3 不猜哪一份對，直接用隔離探針判定。

### 3.2 探針設定

- 專案：`.scratch/v3-probe/Probe.csproj`（未追蹤，不在 solution）
- 資料庫：`Path.GetTempPath()/j3-v3-probe-<guid>/probe.db`，以 `SourceStore.CreateNew` 建立
- 未使用正式案件 DB；未呼叫 AI；未改產品程式
- 執行：`dotnet run --project .scratch/v3-probe/Probe.csproj -c Debug -- .audit/v3-probe-20261112/probe-console.txt`

### 3.3 結果

| # | 情境 | EXPECTED | ACTUAL | 判定 |
|---|---|---|---|---|
| A1 | 人工＋已確認＋有回答＋來源連結 | Stale | Confirmed | **FAIL** |
| A2 | 人工＋已確認＋無回答＋來源連結 | Stale | Confirmed | **FAIL** |
| A3 | 人工＋草稿＋來源連結 | Stale | Draft | **FAIL** |
| A4 | 人工＋已拒絕＋來源連結 | Rejected | Rejected | PASS |
| A10 | 人工＋已確認＋無來源連結 | Confirmed | Confirmed | PASS |
| A5 | 已確認分析草稿（對照） | Stale | Stale | PASS |
| A6 | 直接 SQL `Confirmed→Stale` | REJECT | REJECT | PASS |
| A7 | 直接 SQL `Draft→Stale` | ALLOW | ALLOW | PASS |
| A8 | 問句有 AI／人工來源欄位 | 有 | 無 | **FAIL** |

### 3.4 結論

1. 現行 HEAD 對「已確認／有回答」的問句**不會**在來源修訂後轉 Stale；連草稿問句也不會。
2. 原因有兩個：
   - `AppendSource` 沒有更新 `question`；
   - `question_review_transition` 不允許 `Confirmed→Stale`。
3. AI 產生與人工產生的問句目前**無法區分**，因為沒有 `origin` 欄位。
4. 因此票 07 不得把 F-03 寫成必然 PASS；必須逐列記錄三態。
5. 修正責任：
   - 問句生命週期、`source_revision`、`origin`、`Confirmed→Stale` → 票 03。
   - 回答更正後的依賴閉包與連鎖 → 票 04。
6. 不得修改既有測試真值來讓 F-03 通過。

### 3.5 已回答問句的處理

- 標 `Stale` 只改 `question.review`，不刪 `answer_record`。
- UI 必須顯示「問句已過期，回答仍保留」。
- 若承辦人要繼續，建立新問句／新場次；不得原地改已確認問句。

---

## 4. 測試基線（本輪實跑）

| 項目 | 結果 |
|---|---|
| 指令 | `dotnet test Judicial3.sln -c Debug --nologo` |
| 總計 | 190（Ai 21／Architecture 5／Domain 16／Privacy 6／Storage 136／TemplateCheck 6） |
| 失敗 | 0 |
| 略過 | 0 |
| ID 比對 | 190 vs 190；方法名 116 vs 116；diff 0 |
| 證據 | `.audit/v3-probe-20261112/test-run.txt`、`test-list.txt`、`test-baseline-diff.txt` |

> 這是既有測試的實跑，不是新功能驗收；不得用來宣稱增量功能完成。

---

## 5. 未取得／未驗證

| 項目 | 狀態 | 影響 |
|---|---|---|
| 113 函官方原件 | 未取得 | 只能 `UnverifiedTranscript` |
| 公司實機 L0 | 未完成 | 08／06 不得標公司通過 |
| 真實 Gemini／G0 出站 | 未驗證（無 Key） | 02／03／04 的 AI 驗收 `NOT_RUNNABLE` |
| G1 真實文字評估 | 未開始 | 不得處理真實案件 |
| B0 人類評分 | 未執行 | 02／03 品質未證 |
| DOCX L2 忠實預覽 | 未測 | 06 維持 `BLOCKED` |
| 實際空白正式範本 | 未取得 | 08 記 `TEMPLATE_NOT_AVAILABLE` |
| P-03／P-04 | 未核定 | 09 不得 READY |

---

## 6. 與 v2 的差異

| 項目 | v2 | v3 |
|---|---|---|
| F-03 描述 | 兩份文件衝突 | 以探針判定現況，票 07 改矩陣 |
| 問句 STALE | 只列驗收 | 定位到 `AppendSource` 與 trigger，指派 03 |
| AI／人工區分 | 未處理 | 新增 `origin` 欄位要求 |
| 測試證據 | 只記 190 passed | 附實跑、ID diff、skip=0 |
| 法源 | 三狀態 | 五狀態＋驗證事件 |
