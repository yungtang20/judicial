# ROUNDS_1_6_CLOSURE：Round 1–6 正式結案歸檔（停損生效）

**日期**：2026-11-11｜**性質**：結案歸檔（新增文件，不覆寫任何既有紀錄）
**依據**：Goal v1.1「每次執行：1–2 輪最小有效改善／研究規則與停損／研究是否有用：強制 A/B」；`STABILITY_AGNES_5x5.md`；`PLAN_v8.1.md` §0、§2、§7、§11
**對應票**：`.scratch/surgical-refactor/issues/10-stoploss-archive-baseline.md`

## 結案結論（如實記載）

**六輪 prompt 迭代未產生有統計效力的改善；唯一表面改善（D 組 14/14）被 5×5 穩定性測試推翻為單次抽樣噪音。停損依 Goal v1.1 生效，單次抽樣 A/B 不再開輪。**

- 四組候選規則（A／B／C／D）全部只跑「7 案 × 單次」；跨輪比較建立在此單次結果上。
- D 組（以及其後的 Agnes 5×5）同日實測顯示：同一模型、同一 prompt、重跑 5 次即產生 3–5 種不同的候選罪名集合，且無任何一案輸出完全一致——單次「14/14」落在該噪音範圍內。
- 因此 Round 1–6 的 A/B/C 退化或改善結論**皆不具統計效力**，不得作為 prompt 規格鎖版依據；已鎖定的黃金案例／尺規（v1.0）不受影響，仍為正式評分基準。

## 逐輪結論

| 輪次 | 變更（單一變因） | 原始 run | 契約 | 判定 | 處置 |
| --- | --- | --- | --- | --- | --- |
| Round 1 | provider 改 Agnes gateway；system prompt 增 5 條 basisQuotes 逐字複製規則＋禁止 ASCII 引號；429 退避 | `07-53-48-agnes`（5/7）→ `08-01-45`（6/7）→ `08-07-39`（5/7）→ `08-09-03`（7/7）→ `08-12-53`（6/7） | 5/7→7/7→6/7 之間漂移 | 引號類錯誤（3 起）歸零；殘餘為模型隨機改寫（加字）；法律品質未評 | 工程改善有效；**非**規則改善的統計證明 |
| Round 2 | `questions.generate` 產品實作（`e5c44c1`）；評測管線統一 Gemini＋NVIDIA（`06d34b8`，Agnes 腳本刪除）；計分 v1 經獨立 reviewer 判 REJECTED（8 處）後重算 v2 | `analysis-gemini-…09-34-47`（7/7 契約）、`questions-gemini-…11-46-31`（7/7 契約、16/16 角色覆蓋、0 中立性旗標） | 7/7、7/7 | 產品能力落地；A/B/C 計分 INCONCLUSIVE | 管線與產品能力保留；計分標準先於計數 |
| Round 3（A/B） | B 組＝A ＋ status 規則 6–10 ＋ gap 分類 11–14（唯一新增） | `09-16-31-159Z-B`（7/7 契約） | 7/7 | 缺口命中 13→20/21、blocker 2→0；但命中 10→8、引用 9/13→0/11（規則缺漏）⇒ **INCONCLUSIVE** | 不合併；規則 6–8、11–14 留作後續候選 |
| Round 3（C 組補充） | C 組＝A ＋ 規則 6–8＋11–14 ＋條號強制 − 規則 9–10 | `11-34-49-063Z-C`（6/7 契約） | 6/7 | 條號「有無」13/13、blocker 0；命中 8→6、GC-07 輸出 JSON 崩壞 ⇒ **INCONCLUSIVE** | 不合併 |
| Round 4（C 組 A/B） | 同 C 組 run，改以兩層計法複核（有無條號／條號正確） | `11-34-49-063Z-C` | 6/7 | 條號 13/13 有、11/13 正確、blocker 0；缺口 20→15（gap 格式漂移）、GC-07 結構崩壞 ⇒ **INCONCLUSIVE**；新增 DEF-7（結構穩定性）、DEF-8（gap 型別漂移）、DEF-9（§277/§278 近號混淆） | 不合併；缺陷登錄 |
| Round 5 | Gemini 2.5-flash 基線逐案計分＋A/B/C/G 跨輪彙整；預註冊 Round 6 D 組 | `analysis-gemini-…09-34-47`（既存 run）＋ B 組重跑 `12-09-49-448Z-B`（6/7 契約） | 7/7、6/7 | Gemini 基線 7/14 命中、0 錯添、18/21 缺口、2 status blocker、GC-07 gaps 空 | 記錄；同規則兩次 run 契約結果已不同（見佐證二） |
| Round 6（D 組） | D 組＝C 組基礎 ＋ 規則 14 改正向列表（不確定可列候選、status 必 unknown），保留條號強制與 gap 分類 | `12-11-53-653Z-D`（6/7 契約） | 6/7 | 計分 14/14 命中、0 錯添、14/14 條號、0 blocker ⇒ 原判「暫代 ACCEPTED，待人工複核」 | **判定撤回**：同日 5×5 顯示為單次抽樣噪音；`12-28-08-575Z-D` 為部分重跑（無 summary），`analysis-nvidia-z-ai-glm-5-3-flash-…12-24-43` 為 reasoning 模型 WIP（1/7，未完成） |

## 停損依據

1. **Goal v1.1 文字**：「連續兩輪沒有可證明改善、遇授權／法律核定阻斷或達本次 1–2 輪上限即停，留下可恢復的狀態」；A/B 契約：「**B 未證明實質改善，或引入重大錯誤／程序退化時，拒絕納入該研究衍生變更**」「小樣本只支持除錯與回歸，不作普遍準確率宣稱」。Round 1–6 六輪全部落在「無可證明改善」與「小樣本」的定義內。
2. **主證據 `STABILITY_AGNES_5x5.md`**（run `stability-agnes-agnes-2-5-flash-2026-11-10T12-15-55-362Z`）：7 案 × 5 次、temperature 0.2、D 組規則；契約 29/35（83%）；**7 案全部不穩定**，每案 5 次產生 3–5 種候選罪名集合；GC-01 出現「民法債務不履行」等**不是犯罪**的候選；GC-03 契約 2/5。結論：單次運行的計分受隨機變異主導，D 組「14/14」應視為單次抽樣而非規則改善的證明。
3. **佐證一（本次歸檔時由原始 runs 讀出）**：更早的 `stability-2026-11-10T09-09-44-403Z`（Agnes 5×5）契約 26/35，同樣 7 案全變異（GC-01 5 變體、GC-02 4、GC-03 3、GC-04 3、GC-05 4、GC-06 5、GC-07 4）。同一結論在兩次獨立 5×5 重現。
4. **佐證二（本次歸檔時由原始 runs 讀出）**：同一 B 組規則兩次 run 的契約結果不同（`09-16-31-159Z-B` 7/7 vs `12-09-49-448Z-B` 6/7）——連「契約通過數」這種結構性指標在單次抽樣下亦不穩定。
5. **Round 1 的契約漂移**（5/7→6/7→5/7→7/7→6/7，同規則族內）亦顯示單次契約計數的抖動。

## 停損後生效的規則（結構性阻擋）

- 單次抽樣結果**不得**作為 prompt 規格鎖版或 A/B 決策證據；報告須標 `SINGLE_SAMPLE`，鎖版檢查遇 `SINGLE_SAMPLE` 即拒收（票 01 落地）。
- 任何 prompt 候選（含 D 組規則）進入產品鎖版前，需：每案 ≥3 次多取樣計分（票 01）＋人工複核（票 02/03 之待決點）。
- 口頭回報不得升級 PASS（`PLAN_v8.1.md` §2；公司端操作需附畫面／輸出／檔案時間戳）。
- B0 關卡的工作內容由「prompt 微調迭代」改為「評測方法債修復＋產品落地」；不再開單輪 prompt 微調的 A/B 輪。

## runs 原始資料保留聲明

- 本歸檔**只新增文件**：不覆寫、不刪除、不重新計分 `evaluation/round0/runs/` 內任何位元組（票 01 亦明文要求「既有 rounds 的原始 run 紀錄不覆寫、不刪除」）。
- 位置：`evaluation/round0/runs/`，共 20 個 run 目錄；每案含 `*.input.txt`／`*.raw.json`／`*.result.json`，另有 `summary.json`；stability run 為 `<case>-r<n>.raw.json` ＋ summary；計分暫存為 `2026-11-10T08-12-53-930Z/scores-provisional.json`。資料完整性欄位（pipeline 產生時寫入的 SHA-256）原樣保留，本檔不重算。
- 未完成／部分 run 原狀保留（不清理）：`2026-11-10T12-28-08-575Z-D`、`analysis-gemini-gemini-2-5-flash-lite-2026-11-10T12-08-57-219Z`、`questions-2026-11-10T09-20-07-647Z`（三者無 summary.json）。

| run 目錄 | 模型 | 契約（ok/7） | 用途 |
| --- | --- | --- | --- |
| `2026-11-10T07-53-48-agnes` | agnes-2.5-flash | 5 | Round 1 v1（原始 prompt） |
| `2026-11-10T08-01-45-707Z` | agnes-2.5-flash | 6 | Round 1 v2（＋5 條複製規則） |
| `2026-11-10T08-07-39-452Z` | agnes-2.5-flash | 5 | Round 1 迭代 |
| `2026-11-10T08-09-03-390Z` | agnes-2.5-flash | 7 | Round 1 迭代（全通過） |
| `2026-11-10T08-12-53-930Z` | agnes-2.5-flash | 6 | A 組基線（含 `scores-provisional.json`） |
| `2026-11-10T09-16-31-159Z-B` | agnes-2.5-flash | 7 | Round 3 B 組（預註冊 A/B） |
| `2026-11-10T11-34-49-063Z-C` | agnes-2.5-flash | 6 | Round 3/4 C 組 |
| `2026-11-10T12-09-49-448Z-B` | agnes-2.5-flash | 6 | B 組重跑（佐證二） |
| `2026-11-10T12-11-53-653Z-D` | agnes-2.5-flash | 6 | Round 6 D 組（14/14 之單次 run） |
| `2026-11-10T12-28-08-575Z-D` | agnes-2.5-flash | 無 summary | D 組部分重跑（未完成） |
| `analysis-gemini-gemini-2-5-flash-2026-11-10T09-34-47-187Z` | gemini-2.5-flash | 7/7 | Round 2/5 Gemini 基線 |
| `analysis-gemini-gemini-2-5-flash-lite-2026-11-10T12-08-57-219Z` | gemini-2.5-flash-lite | 無 summary | provider 相容性探測（未完成） |
| `analysis-nvidia-z-ai-glm-5-3-flash-2026-11-10T12-24-43-499Z` | z-ai/glm-5.3-flash | 1/7 | reasoning 模型 WIP（未完成） |
| `questions-2026-11-10T09-16-26-085Z` | agnes-2.5-flash | 2 | 問句管線早期迭代 |
| `questions-2026-11-10T09-20-07-647Z` | — | 無 summary | 問句管線早期迭代（未完成） |
| `questions-2026-11-10T09-28-28-402Z` | agnes-2.5-flash | 5 | 問句管線迭代 |
| `questions-2026-11-10T09-35-15-452Z` | agnes-2.5-flash | 3 | 問句管線迭代 |
| `questions-gemini-gemini-2-5-flash-2026-11-10T11-46-31-260Z` | gemini-2.5-flash | 7 | 問句 Gemini（16/16 角色覆蓋） |
| `stability-2026-11-10T09-09-44-403Z` | agnes-2.5-flash | 26/35 | Agnes 5×5（佐證一） |
| `stability-agnes-agnes-2-5-flash-2026-11-10T12-15-55-362Z` | agnes-2.5-flash | 29/35 | Agnes 5×5（主證據） |

- 摘要文件同樣保留原狀：`ROUND_0_BASELINE.md`、`ROUND_1_DELIVERY.md`、`ROUND_2_*`、`ROUND_3_*`、`ROUND_4_AB_C.md`、`ROUND_5_GEMINI.md`、`ROUND_6_D.md`、`STABILITY_AGNES_5x5.md`；`ROUND_2_SCORED.md` 的計法勘誤以文件內註記呈現，不覆寫。

## 未宣稱 / 仍待人工

- 全部法律品質判定維持 `PENDING_HUMAN_REVIEW`：GC-02／GC-05 status 立場分歧、缺口語意判定寬嚴、GC-04 命中計法（D 組 3 條是否屬實）、GC-03 分母異常（2 命中／黃金 1 條）。
- 不得宣稱：prompt 改善、準確率、任何基於單次抽樣的品質結論。
- 未驗證：真實案件偵測召回率（G1）、Gemini 假名化後品質盲評、法源庫自動核對（DEF-9 之解方）。
