# 可比評測與獨立雙軸審查 — 調查結果（2026-11-15）

## 原則
依 `LEGAL_SKILLS_FIT_GAP.md` 與 `PLAN.md`：未經人工審閱的案例集與自動檢查不等於法律品質驗收；AI 自評不得寫成「法律品質已獲人工驗收」。所有下列發現皆為「工程驗證可執行」，非「法律品質已獲人工驗收」。

## 執行環境限制（與人）
- 本機無 `J3_API_KEY` / `NVAPI_KEY` / `GEMINI_API_KEY`（已逐一確認 env 均為空）。
- NVIDIA 上游供應商先前測試回 HTTP 403（外部依賴，非程式缺陷，標記 NOT_RUNNABLE，不擋收票）。
- 結論：AI 逐次外送與生成步驟在本機僅能以 **mock provider / 離線重算** 驗證；實機 provider 步驟標 NOT_RUNNABLE。

## 已驗證（有原始證據）
| 項目 | 結果 | 證據位置 |
|---|---|---|
| 匿名化還原不靜默損壞（同一人物不同原文拒收） | PASS | `judicial3-product/src/Judicial3.Privacy/Pseudonymizer.cs` + `PseudonymizerTests.DifferentSpellingsOfSameEntityCannotSilentlyCorruptRestoredText` |
| 全單元測試門禁 | 336/336 PASS，0 FAIL | `dotnet test judicial3-product`（Privacy 15、Domain 12、TemplateCheck 6、Ai 113、Storage 181、Architecture 9） |
| Egress 逐次確認門禁（正負例） | PASS | `AiGatewayTests`（缺 Key／供應商不合用／stance 不符／票據不一致皆在 provider 前擋）；`PrivacyGatewayTests`（T01/T02、真實案件無 baseline Block） |
| E2E 虛構詐欺破獲全鏈路 | PASS（aiState=no-key，AI 步驟 NOT_RUNNABLE，不杜撰） | `judicial3-product/.audit/ticket01-shared-contract-20261113/phase4/evidence-phase4-exit.json`（31 步驟 PASS、SQLite 唯讀佐證 21/21） |
| CI 門禁 | pushed commit `d6f33c4` `completed success` | GitHub Actions run 43681961408 |
| 虛構詐欺案件（FC-01～FC-03）對 element-v2 契約離線驗證 | 3/3 PASS；負例（捏造引文／ConfirmedFact 缺引文）正確拒絕 | `judicial3-product/evaluation/round0/pipeline/offline-fraud-validation.mjs` |
| 離線重算既有 Gemini Run（零 API）| SINGLE_SAMPLE（每案 1 次 <3，不得作為鎖版/A/B 證據） | `judicial3-product/evaluation/round0/runs/analysis-gemini-gemini-2-5-flash-2026-11-10T09-34-47-187Z/summary.reanalyzed.json` + `REPORT.reanalyzed.md` |

## 雙軸審查（Standards / Spec）
- **Standards**：C# 元素級分析契約（`AnalysisContract.Validate`、`Parse`）與 JS pipeline `analysis-contract.mjs`（`checkElementAnalysis`）同構；quotes 必須逐字出自原文、ConfirmedFact 需引文、SourceMissing 不得附引文；AI Gateway 為唯一出站邊界（GLOSSARY Privacy Gateway）；ai_operation append-only 稽核（schema v10，v11→v12 僅累增）。
- **Spec**：`SEC-DEC-20261114-01`（預覽→人工確認→一次性票據→ai_operation 稽核＋元素級落庫；失敗則 Discard/Superseded，不寫半批）；`T01` fail-closed（政策路徑需 Formal＋AllowedDataClasses 非空＋未過期）；`T02` participant GUID 實體 ID；`T03` basisQuotes 逐字定位、整批中止。
- 兩軸皆綠於單元層；但 **AI 生成端（provider）在本機不可執行**，故「自動測試通過」不等於「法律品質已獲人工驗收」。

## 尚未驗證（限制，不得掩蓋）
1. AI provider 生成與還原在實機上尚未跑通（無 Key、NVIDIA 403）。
2. 既有所有 Run 皆為 **SINGLE_SAMPLE**（每案 1 次），依 `lock-check.mjs` 必須拒收；`minRepeatsRequired=3` 尚未滿足。
3. `GOLD_CASES_v0.2` 為 APPROVED 草案；`SCORING_LOCK_v1.1.json.caseSet.approvedFile` 仍寫 v1.0，版次未 reconcile（ticket.md 衝突 #5），不得以 v0.2 做全案鎖版比較。
4. 人工法律審查尚未介入（humanReviewStatus 各案 NOT_REVIEWED / APPROVED 草案）。
5. 第三方 `THUYRan/Legal-Skills-Chinese` 僅作方法參考，未採用；其 PRC 法域預設與 CC BY-NC-ND 4.0 授權不得移植入產品。

## 下一步建議
完成 `Core 02`（安全 AI 出站逐次確認）的單元層已達標，其餘待環境提供 Key 或以 mock 繼續；重點應轉向 `Core 04` 候選罪名／要件／法源與 `Core 05` 爭點藍圖的虛構案垂直驗收。
