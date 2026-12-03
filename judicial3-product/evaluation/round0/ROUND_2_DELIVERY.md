# Round 2 交付（v1）

**日期**：2026-11-10 UTC｜**分支**：`round1-agnes-provider`｜**HEAD**：`3d2077d`
**性質**：問句生成能力落地＋雙 provider 評測切換＋A/B/C 比較。法律品質判定全部 `PENDING_HUMAN_REVIEW`。

## 1. 問題與原因

Round 2 起點的三個缺口：
1. **問句生成 NOT_IMPLEMENTED**——問句類四指標（覆蓋/中立性等）無法評測。
2. **Provider 混亂**——Agnes hub 為免費層（429 頻繁）、NVIDIA 帳號大部分模型 404/EOL，正式評測需要穩定且機關核准路徑的 provider。
3. **Round 2 計分未定案**——v1 計分被獨立 reviewer 找出 8 處錯誤。

## 2. 修改

### 2a. `questions.generate` 產品實作（commit `e5c44c1`）
- Desktop 命令：`questions.generate`（caseId＋revision＋text），照 `analysis.generate` 模式：假名化→政策→provider→契約驗證→存 DB（Draft 狀態，須人工 review）。
- `NvidiaClient`／`GeminiClient` 新增 `GenerateQuestionsAsync`（questions 路徑不跑 analysis 契約）。
- 契約（`ParseQuestionDraft`）：targetId 白名單（非本案參與者即拒）、purpose 列舉（釐清事實/矛盾/反證/證據取得）、basisQuotes 逐字、≤12 題、≥1 題、text ≤500 字。
- 系統提示詞內建程序規則（依已核定 `PROCEDURAL_RULES_v1.0.md`）：被害人不得誘導指認、涉嫌人不得預設犯罪成立、無涉嫌人不得產生嫌疑問句、證人區分目擊/聽聞/推測。
- 測試：`QuestionsPathTests`（client 不誤跑 analysis 契約）；全套 60 測試 PASS。

### 2b. 評測管線統一為 Gemini＋NVIDIA（commit `06d34b8`）
- `pipeline/run.mjs` 為唯一入口：`--provider gemini|nvidia --task analysis|questions|stability`；host 白名單與 C# client 相同；429/5xx 指數退避（≤5 次）。
- **Agnes 腳本全數刪除**（`run-baseline*.mjs`、`stability.mjs`、`questions.mjs`）。
- Key 經環境變數：`GEMINI_API_KEY`／`NVAPI_KEY`。

### 2c. 計分定案（ROUND_2_SCORED.md，經獨立 reviewer 修正 8 處）
A 組基線（agnes-2.5-flash，v2 prompt）：**罪名命中 8/14、錯添 7、要件 16/29、缺口 13/21、引用 9/13＋2 缺定位、blocker 2 案（GC-02、GC-05）**。

## 3. 改善前後對照（A/B/C，同案例同模型同尺規）

| 指標 | A（基線） | B（+status/gap 規則） | **C（+條號強制）** | 判定 |
| --- | --- | --- | --- | --- |
| Blocker 級 status 錯誤 | 2 案 | 0 | **0** | ✅ B/C 修復 |
| 缺口命中 | 13/21 | 20/21 | 結構同 B（未逐條評） | ✅ B 修復 |
| 候選有條號 | 11/13＋2 缺 | 0/11 | **13/13** | ✅ C 修復 G2 |
| 罪名命中 | 8/14 | 8/14 | **6/14** | ❌ C 惡化 G1 |
| 錯誤添加 | 7 | 3 | 7 | ❌ C 回退 |
| 契約驗證 | 6/7 | 7/7 | 6/7（GC-07 JSON 損壞） | ⚠️ |

**A/B 判定**：INCONCLUSIVE（B 修 blocker/缺口，但引用崩落）→ 拆解規則。
**A/C 判定**：INCONCLUSIVE（C 修復條號與 blocker，但罪名命中 8→6、GC-07 格式損壞）→ **不合併**；規則 6–8＋gap 分類保留為 Round 4 候選，改用正向列表取代「不得列無涉罪名」。

### 雙 provider 重跑（Gemini＋NVIDIA 切換後）

| Run | 結果 |
| --- | --- |
| **Gemini `gemini-2.5-flash` analysis** | **7/7 契約通過**（`runs/analysis-gemini-…09-34-47`；未做黃金計分——Round 4 待辦） |
| **Gemini questions** | **7/7 契約通過、16/16 角色覆蓋、0 中立性旗標**（`runs/questions-gemini-…11-46-31`）。抽樣：GC-04（無涉嫌人案）8 題全為調查方向，無嫌疑問句；GC-05 對庚中性措辭 |
| Gemini stability 5×5 | **被 quota 阻斷**（`AQ.Ab8…` key 額度耗盡，429 quota exceeded） |
| NVIDIA analysis | step-5-preview 為 reasoning 模型，極慢且回應常 reasoning-only；nemotron/mistral/granite/jamba 全 404——**NVIDIA 帳號可用模型過少，僅 step-5-preview 可用且不適合評測主力** |

## 4. 原始證據

- 全部 run 目錄：`evaluation/round0/runs/`（input/raw/result/summary＋SHA-256）
- 計分標準與 v1→v2 修正：`ROUND_2_SCORED.md`
- A/B 預註冊與判定：`ROUND_3_AB.md`；C 組：`ROUND_3_GROUP_C.md`
- 程式與測試：commit `e5c44c1`、`06d34b8`

## 5. Reviewer 結果

- 計分 v1 被 reviewer subagent 判 REJECTED（8 處錯誤），v2 依修正清單重算——標準先於計數。
- A/B/C 三輪判定皆 INCONCLUSIVE、不合併——依 EVALUATION_v1.0 §4「無實質退化」門檻執行。
- 未宣稱法律品質：全部 `PENDING_HUMAN_REVIEW`。

## 6. 下一輪優先問題（Round 4）

1. **Gemini run 計分**：`analysis-gemini-…09-34-47` 已有 7/7 契約通過的原始輸出，先做黃金計分再決定 A/B/C 規則是否在 Gemini 上重驗。
2. **Key 額度**：Gemini key quota 已盡（429 quota exceeded）；需要使用者換 key 或升級方案。**NVIDIA 帳號模型可用性過差，建議評測主力定為 Gemini，NVIDIA 僅作 gate/相容性測試。**
3. **規則重設計**：C 組規則 14 改正向列表；GC-04 類「職務持有 vs 事實持有」提示。
4. **穩定性**：換 key 後補 Gemini 5×5；單次運行的隨機變異仍未量化。
