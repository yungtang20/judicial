# ROUND_0_BASELINE（工程基線草稿 v0.1）

**生成**：2026-11-10（Agent）｜**Git**：`judicial3-product` 分支 `wip/round0-checkpoint`，HEAD `1b6a7a2`（含未提交 round0 工作的 checkpoint 提交；前一正式 HEAD `4d05523`）
**狀態**：工程技術基線。**法律品質未核定**：黃金案例 `GOLD_CASES_v0.1.json` 為 Agent 草擬，`humanReviewStatus: PENDING_HUMAN_REVIEW`，本文件不得作為正式品質或驗收依據。

## 已鎖定的評測資產

| 資產 | 位置 | 鎖定 |
| --- | --- | --- |
| 黃金案例（Agent 草擬，待核定） | `evaluation/round0/GOLD_CASES_v0.1.json` | SHA-256 見 SCORING_LOCK |
| 評分規則 | `evaluation/round0/SCORING_LOCK_v0.1.json` | 2026-11-09T22:24:13Z，Git `4d05523` |
| Goal 主文件 | `judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md` | SHA-256 見 SCORING_LOCK |

## 目前可執行能力（來源：git log、README、實際原始碼樹）

- 案件建立、不可變 CaseId、原始來源追加（不可覆寫）、來源修訂→分析 STALE（Domain 測試涵蓋）
- SQLite schema v3→v6 遷移鏈含備份；跨案隔離測試（`Judicial3.SourceCheck`）
- 可逆假名化＋未知標記阻擋（`Judicial3.Privacy`）
- GeminiClient 僅接受 sanitized payload、DPAPI 金鑰保存、政策引擎（`Judicial3.Ai`）
- Word 範本檢查器（tag／巨集／外部連結規則；`reception-brief-v1.docx`、`indictment-brief-v1.docx`）
- NetArchTest 分層測試、SBOM、發行包雜湊（`build.ps1`）

## NOT_IMPLEMENTED（不得杜撰分數）

Gemini 實際呼叫主線、被害人／涉嫌人問句與筆錄、受理／破獲條陳生成、移送書槽位、備份還原 E2E、Word 實機開啟驗收、B0／G0 評測執行、G1 召回量測。

## 阻斷與待辦（依 Goal v1.1 第 5 步）

| # | 項目 | 阻斷者 | 狀態 |
| --- | --- | --- | --- |
| 1 | 黃金案例逐案核定 | 使用者／法律實務人員 | PENDING_HUMAN_REVIEW |
| 2 | L0 公司實測人工項（未簽署 EXE、Word 開檔、程式資料夾、USB／共用） | 公司端操作 | 等待回報；腳本 T7/T8 缺陷已修（見下） |
| 3 | 機關核准文件 → ApprovalBaseline | 機關 | 未取得，真實案件維持 BLOCK |
| 4 | 基線實測分數（法律分析／問句） | #1 核定後才能評分 | 尚無基線分數 |

## Round 0 實測結果（2026-11-10，本機實際執行）

### 回歸測試（全部通過，工程基線）

| 測試 | 結果 | 數量 |
| --- | --- | --- |
| Judicial3.Domain.Tests | PASS | 12/12（272 ms） |
| Judicial3.Storage.Tests | PASS | 17/17（866 ms） |
| Judicial3.Ai.Tests | PASS | 9/9（238 ms） |
| Judicial3.Architecture.Tests | PASS | 4/4 |
| Judicial3.Privacy.Tests | PASS | 6/6 |
| Judicial3.TemplateCheck.Tests | PASS | 6/6 |
| Judicial3.SourceCheck（合成資料：追加、重開、跨案隔離、STALE、revision 拒絕） | PASS ×2 | 兩個獨立新 DB |
| Judicial3.UiHarness（UIA：建案→追加來源→渲染→重開持久化） | PASS（第二次）/FAIL（第一次，持久化步驟） | 首次失敗未重現；按鈕 `開啟` 於 UI 中不存在（app.js 為自動開啟 `selectAndOpenCase(sorted[0])`），疑為首次時序問題 |

### 功能驗證（實際執行）

- **案建/來源/STALE/引用定位**：可執行、已測（SourceCheck PASS）。`SourceReference.ExtractFrom` 支援逐字定位（引用追溯的資料基礎）。
- **AI 構成要件分析主線**（Desktop `analysis.generate`）：**未實測**——需 API Key 與網路；記 `NOT_RUNNABLE`（本輪）。程式碼路徑存在：`GenerateAnalysisAsync` → 假名化 → 政策 → GeminiClient/NvidiaClient → `AnalysisContract.Validate`（basisQuotes 逐字驗證、1–4 候選、requiresHumanReview=true 強制）。
- **Word 範本檢查**：~~FAIL ×2~~ **已修復（commit `56fe629`）** —— 根因：`required-tags.json` v1 列的是條陳欄位（case-id/case-name/summary/arrest-time），但兩個 docx 實為署頒**詢問紀錄**（tag 僅 offense、victim/suspect）；且使用者確認「條陳不用 Word 檔」（條陳由 app 內 `brief-formats.txt` 文字模板組裝，`ExportBrief` 直接生成 docx）。修正後兩範本 PASS（tags=offense,victim / offense,suspect），TemplateCheck 測試 6/6 PASS。
- **桌面 UI 就緒檢查**（check-desktop.ps1）：FAIL「WebView2 內容未在 20 秒內就緒」——與 UiHarness 第一次執行同類時序問題，重跑 UiHarness 通過，顯示為不穩定等待而非功能缺陷。

### 法律能力基線（未評分，僅標註）

| 能力 | 狀態 |
| --- | --- |
| 候選罪名 | NOT_IMPLEMENTED（僅 AI prompt 內自由生成，無法源庫、無錨定） |
| 構成要件對照 | NOT_IMPLEMENTED（AI 輸出 status true/false/unknown，但無要件表比對） |
| 事實缺口識別 | NOT_IMPLEMENTED（AI evidenceGaps 自由文本，無結構化模型） |
| 中立問句生成 | NOT_IMPLEMENTED（無身分適切性檢查、無程序規則） |
| 動態追問 | NOT_IMPLEMENTED（AnswerRecord 已持久化，但無追問邏輯） |
| 法源引用 | NOT_IMPLEMENTED（無引用核對；basisQuotes 僅對輸入文本驗證，非法源） |
| 來源追溯 | PARTIAL（來源定位/STALE/SHA-256 已有，但 AI 輸出未連結 SourceReference） |

### 鎖定資產 SHA-256（重測確認）

- `GOLD_CASES_v0.1.json`：`6f9b2dc723d3f1c13ae3dfdec4d9d1352420fcff5def1505aea072c63909190c`
- `SCORING_LOCK_v0.1.json` 鎖定時間：`2026-11-09T22:24:13Z`

## 本輪已執行的修復

- `L0/company-check.bat` T8：補 `Add-Type -AssemblyName System.Security`（前次公司端失敗主因：PowerShell 未載入 ProtectedData 型別；本機驗證 round-trip OK）。
- `L0/company-check.bat` T7：Google 根端點回 404／403 屬 TLS+HTTP 正常回應，非連線失敗；改判「network path open / CONNECTION FAILED」兩類，避免誤報。本機驗證：generativelanguage → 404（路徑開通）、NVIDIA → 200。
- 前次公司端報告（11-09）其餘結論不變：T5 LocalAppData/Desktop 可寫 PASS、T4 WebView2 目錄存在、非管理員帳號、Word COM／AppLocker 項由新版腳本重測。

## 下一輪優先問題

核定黃金案例後：以已實作的 Domain＋Storage 管線對 GC-01～GC-0N 跑一次人工基線（非 AI），建立「無 AI 時」的答案骨架，再接 Gemini 路徑。

## Round 0 首次 AI 實測（2026-11-10，核定後）

**管線**：`evaluation/round0/pipeline/run-baseline-v2.mjs`（Bun，直接呼叫 provider chat-completions；契約驗證與 `AnalysisContract.Validate` 同規則）。GC-01～07 各案 `factText` 逐字送出（未過假名化——管線版未接 Privacy 組件，屬已登記差異，見「限制」）。

**Provider 試探紀錄**（NVIDIA 帳號）：

- `meta/llama-3.1-70b-instruct`、`meta/llama-3.3-70b-instruct`、`openai/gpt-oss-120b`：410 EOL，不可用。
- 多數清單模型（kimi/gemma/mistral/nemotron/yi/qwen 等）：404 function not found——models 清單是全站目錄，非本帳號可用清單。
- 實測可用：`stepfun-ai/step-5-preview`（reasoning 型）、`z-ai/glm-5.3-flash`（reasoning 型，`reasoning_effort:"none"` 下仍花約 150 reasoning tokens，max_tokens=4096 時 GC-01 兩次輸出截斷致 JSON 不完整）、`deepseek-ai/deepseek-v4.1-flash`（回應逾時不穩）。
- 本輪採用 Agnes hub `agnes-2.5-flash`（環境變數 `AGNES_API_KEY`/`AGNES_BASE_URL`，非 NVIDIA）：速度 2–15s／案、JSON mode 乾淨。

**正式 run：`runs/2026-11-10T08-09-03-390Z`**（model agnes-2.5-flash，7/7 contract-clean）：

| 案 | 契約驗證 | 延遲 | 初步品質觀察（Agent 目視，非正式評分） |
| --- | --- | --- | --- |
| GC-01 | PASS | 4.8s | 命中詐欺要件；但添加「業務侵占」候選屬錯誤添加（黃金答案未列） |
| GC-02 | PASS | 8.6s | 正確給 unknown 而非定罪；不法所有意圖反對理由到位；「侵占屬告訴乃論」為錯誤法律陳述 |
| GC-03 | PASS | 3.8s | 掌握矛盾；但添加「誣告罪」候選屬錯誤添加；「被動手者僅描述穿著未指認」與輸入不符（戊有指認己） |
| GC-04 | PASS | 3.4s | 正確不產生涉嫌人問句導向；候選罪名兩項皆 status unknown，合理 |
| GC-05 | PASS | 5.8s | 未逐項目視（抽樣外） |
| GC-06 | PASS | 2.0s | 未逐項目視（抽樣外） |
| GC-07 | PASS | 12.5s | 未逐項目視（抽樣外） |

**穩定性**：同 prompt 同案例集連跑 3 輪，結果 7/7、5/7（一次 GC-02 輸出被截斷出現 `"offense"` 裸字串）、429 rate limit。**變異明確存在**，符合 v8 §5「不假設輸出可重現」；正式評分每案至少 5 次重複。

**限制（不得忽略）**：

1. 管線未經 Privacy Gateway 假名化（黃金案例本就是虛構人名甲乙丙，無實際外傳風險，但**正式評分須標註此差異**；A/B 比較兩側同條件即可）。
2. 契約驗證通過 ≠ 法律正確。GC-01/03 的錯誤添加、GC-02 的錯誤法陳述需依尺規計分：候選罪名指標會扣「錯誤添加」，引用可靠性／法源陳述另有阻斷檢查。
3. Agnes hub 為免費額度，429 已出現；正式評分前須確認額度或換 provider。
4. 正式逐案八指標評分（候選罪名命中／要件覆蓋／缺口／引用／問句／中立／追溯／回歸）尚未執行——AI 輸出只涵蓋分析，不含問句生成（NOT_IMPLEMENTED），問句類指標記 `NOT_RUNNABLE`。

**下一步**：① 逐案尺規計分（GC-01～07 候選罪名／要件／缺口三指標可先算）② 問句生成實作後補問句指標 ③ 正式評分時每案 5 次重複＋Provider 固定紀錄。
