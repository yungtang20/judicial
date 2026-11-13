# 02: D 組規則入產品＋非 JSON 輸出重試

**What to build:** judicial3 產品本身的 AI 分析 prompt 採用 D 組規則（候選罪名正向列表：「不確定時可列候選但 status 必 unknown」、條號強制、證據缺口分類），評測腳本與產品共用同一份規則定義，不再出現「評測測的 prompt 與產品跑的 prompt 不同」。模型回傳非 JSON 或結構損壞輸出時，產品路徑自動重試 1 次（與既有 429/5xx 退避分開計），兩次皆失敗則回傳明確失敗狀態，不產生半套草稿。

**Blocked by:** None (can start immediately)

**Status:** agent-complete（待主線整合驗證：build／測試／端到端）

- [x] 產品 AI 分析 prompt 含 D 組三項規則，與評測管線引用同一規則來源（單一事實來源）
- [x] 非 JSON／結構損壞輸出自動重試 1 次；重試與 429/5xx 退避互不取代
- [x] 重試耗盡後回傳明確失敗狀態，不寫入損壞草稿，UI 呈現可理解的失敗訊息
- [x] `AnalysisContract.Validate` 既有驗證不鬆綁；契約測試新增「重試後成功」「重試後失敗」兩類反例
- [x] 出站白名單不受影響（僅允許 generativelanguage.googleapis.com 與 integrate.api.nvidia.com）
- [x] 解除 ROUND_6_D.md 的 `PENDING_HUMAN_REVIEW` 前置條件之一：規則已進產品，待票 03 鎖版後重驗

## 實作紀錄（2026-11-11，agent）

單一事實來源＝`src/Judicial3.Ai/Rules/analysis-prompt.txt`（唯一一份規則文字，`{{INPUT_NOTE}}` 為輸入來源說明佔位）：

- 產品：`src/Judicial3.Ai/AnalysisRuleSet.cs`（內嵌資源載入、換行正規化）＋`Judicial3.Ai.csproj`（EmbeddedResource）；`src/Judicial3.Desktop/Program.cs` 分析端改用 `AnalysisRuleSet.AnalysisSystemPrompt`（原本的 prompt 常值已刪除）。
- 評測：`evaluation/round0/pipeline/analysis-ruleset.mjs`（讀同一檔案）；`run.mjs`、`run-ab-group-d.mjs` 改為 import，內嵌規則文字已刪除（A/B/C 組歷史腳本不動）。
- 規則臂（與票 01 協調後新增）：模組提供 `ANALYSIS_ARMS{product|baseline}`＋`resolveArm`／`armPrompt`；`run.mjs` 新增 `--rules <arm>`（預設 product），`summary.promptSource={arm,path,sha256}`、REPORT 表頭列臂。baseline 臂＝凍結歷史基礎 prompt（`pipeline/arms/analysis-prompt.baseline.txt`，sha256 `5b8bfd66…`，與 `HEAD:run.mjs` 內嵌文字逐字相同；雜湊不符即 throw），供同一管線下的 A/B 對照與既有 raw 離線掛臂（零 API）。
- 臂歸屬防呆（票 01 側接手、同檔 additive）：優先序改為「明示 `--rules` ＞ 既有 `summary.json` 記錄的臂 ＞ 預設 product」，`promptSource` 增 `armSource`／`armUnverified`／`recordedArmOverride`，無臂依據時印警告；避免舊 raw 被靜默錯標。
- 尚未取得（非本票範圍）：product（D 組）臂的多取樣證據——ROUND_6 的 14/14 為單次抽樣且被 `lock-check` 拒收，需另跑 `--repeats 3`（21 次呼叫）後才可作任何 prompt 品質或鎖版宣稱。
- 重試：`NvidiaClient`／`GeminiClient` 對 `AiResponseInvalidException`（非 JSON／結構損壞／空內容）以相同 prompt 與輸入重試 1 次，HTTP 失敗（429/5xx）不進入該路徑；重試耗盡拋 `AiResponseInvalidException`（訊息載明已重試 1 次）。Desktop 分派器新增 `catch (AiException)` 將訊息回給 UI，且草稿只在成功後寫入。
- 測試（已寫，未執行）：`tests/Judicial3.Ai.Tests/AnalysisRetryTests.cs`（重試成功×2 provider、重試耗盡、契約不鬆綁、429/503 不重試、白名單 host）、`AnalysisRuleSetTests.cs`（產品 prompt＝共用檔內容、D 組三項規則在內、評測腳本無第二份規則）。
- 決策／待人工複核：規則 14 依 PLAN v8.1 §4「移除『不得列無涉罪名』」採正向列表；`run-ab-group-d.mjs` 內文原本仍保留該負面句（與 ROUND_6_D 敘述不一致），本票以 PLAN 為準。產品 `/ai.test_connection` 的連線探針 prompt 未動（非案情分析路徑）。問句（questions）結構驗證仍在 Desktop，僅分析路徑具 `AnalysisContract` 重試。
