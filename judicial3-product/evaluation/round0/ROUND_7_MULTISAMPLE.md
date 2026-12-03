# Round 7：多取樣評測管線（票 01 驗證證據）

**日期**：2026-11-11（run UTC 時間戳 `2026-11-10T19-01-26-399Z`～`19-20-48Z`）｜**Run**：`runs/analysis-agnes-agnes-2-5-flash-2026-11-10T19-01-26-399Z/`
**Provider**：agnes（`agnes-2.5-flash`，temperature 0.2，`AGNES_API_KEY`／`AGNES_BASE_URL` 環境變數）
**案例**：`GOLD_CASES_v1.0.json`（未修改）｜**尺規**：`SCORING_LOCK_v1.0.json`（未修改）
**狀態**：管線與阻擋機制已驗證；本文數字為單一 provider、每案 3 次（下限）之實測，仍不作統計推論（尺規 v1.0 `smallSampleRule`）。

## 1. 本票交付的檔案

| 檔案 | 狀態 | 說明 |
| --- | --- | --- |
| `pipeline/run.mjs` | 重寫 | 每案 ≥3 次獨立取樣（`--repeats`，預設 3、`stability` 預設 5）；聚合多數決命中／集合一致性；失敗型態分類；`SINGLE_SAMPLE` 標記；新增離線重算模式 |
| `pipeline/lock-check.mjs` | 新增 | 鎖版／A/B 證據閘門：`SINGLE_SAMPLE`（含舊版無 `sampling` 區塊的 run）一律拒收，exit code 1 |
| `runs/<新目錄>/`＋`REPORT.md` | 新增 | 本次實跑證據（21 次呼叫的 raw 輸出、每案聚合、人可讀報告） |
| 本檔 `ROUND_7_MULTISAMPLE.md` | 新增 | 票 01 驗收證據 |
| `GOLD_CASES_v1.0.json`、`SCORING_LOCK_v1.0.json` | **未動** | `git status` 對兩檔為空；v1.1 升版屬票 03 |
| 舊 rounds 的 `runs/*` | **未動** | 不覆寫、不刪除；離線重算只在新檔名（`.reanalyzed`）或本次新目錄的衍生檔寫入 |

規則單一事實來源（票 02 已接上）：`run.mjs` 開頭 `import { ANALYSIS_RULESET, ANALYSIS_PROMPT_SHA256 } from "./analysis-ruleset.mjs"`，該模組讀取產品端內嵌的同一檔案 `src/Judicial3.Ai/Rules/analysis-prompt.txt`；`summary.json` 新增 `promptSource{path, sha256}` 供溯源。本票只提供該接點（`const ANALYSIS_PROMPT = ANALYSIS_RULESET;`），規則文字本身由票 02 維護。

## 2. 實跑與額度

- 呼叫總數 **23 次**（1 次單案單次探針＋1 次問句契約探針＋21 次 7 案 ×3 多取樣）；全程 **0 次 429／API 失敗**（`apiFailures 0/21`），Agnes free tier 額度足夠，無 `NOT_RUNNABLE`。
- **prompt 版本溯源（規則臂）**：本批 21 次 raw 產生於票 02「單一事實來源」整合之前，當時 `run.mjs` 內嵌基礎規則（規則 1–5）。票 02 已把該段凍結為 `pipeline/arms/analysis-prompt.baseline.txt`，與 git HEAD 版 `pipeline/run.mjs` 的 `ANALYSIS_PROMPT` **逐字節相同**（1053 bytes、sha256 `5b8bfd6699870de1233d539115ee56f69c5ef1061d35f78350c49cd3c04438b2`，已核對），因此本批 raw 以零 API 成本歸屬到 **baseline 臂**：`--reanalyze … --rules baseline --primary` 後 `summary.json.promptSource = {arm:"baseline", sha256:"5b8bfd66…", armSource:"flag", armUnverified:false}`。產品臂（現行 D 組規則全文 `src/Judicial3.Ai/Rules/analysis-prompt.txt`，sha256 前綴 `2a6cd380…`）**尚無多取樣證據**，須以 `--repeats 3` 重跑才可作鎖版／A-B 依據。
- **臂標籤防誤標**：`promptSource` 另記 `armSource`（`flag`／`recorded-summary`／`default`）、`armUnverified`、`recordedArmOverride`；離線重算若未帶 `--rules` 且該 run 無臂記錄，會印出警告並標 `armUnverified:true`，不靜默標成 product 臂。
- 重現指令：
  - 多取樣：`bun evaluation/round0/pipeline/run.mjs --provider agnes --task analysis --repeats 3`
  - 離線重算（零 API）：`bun evaluation/round0/pipeline/run.mjs --task analysis --reanalyze runs/<run 目錄> [--primary]`
  - 鎖版檢查：`bun evaluation/round0/pipeline/lock-check.mjs --evidence runs/<run 目錄>`

## 3. 失敗型態分類（契約損壞 vs 內容錯誤分開統計）

| 類別 | 本次（21 次嘗試） | 對照：STABILITY_AGNES_5x5（35 次、舊管線） |
| --- | --- | --- |
| 契約損壞（structure：JSON 無法解析／結構／欄位型別） | **0/21** | 6/35（全部為 JSON 結構損壞） |
| 內容錯誤（content：逐字引用失真、值域外值） | **5/21** | 舊管線歸在同一桶，未區分 |
| API／傳輸失敗 | 0/21 | 0/35 |
| 契約全清 | 16/21 | 29/35 |

本次 5 次內容錯誤全部是 `basisQuote` 非輸入文字逐字片段（GC-02 ×2、GC-03、GC-04、GC-06 各 1），無任何 JSON 結構損壞——舊管線的「JSON 結構損壞」與本類失敗已被分開統計，可直接分辨要修 prompt 還是修管線。

## 4. 每案多數決命中與跨 run 集合一致性

| 案例 | 契約 pass | 結構／內容／API | 多數決命中 strict | 多數決命中 loose | 集合變體 | modal 佔比 | 平均 Jaccard | 非罪候選 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| GC-01 | 3/3 | 0/0/0 | 2/3 | 2/3 | 3 | 33% | 0.13 | 0 |
| GC-02 | 1/3 | 0/2/0 | 1/2 | 1/2 | 3 | 33% | 0.17 | 0 |
| GC-03 | 2/3 | 0/1/0 | 0/1 | 1/1 | 3 | 33% | 0.11 | 0 |
| GC-04 | 2/3 | 0/1/0 | 1/3 | 1/3 | 2 | 67% | 0.50 | 0 |
| GC-05 | 3/3 | 0/0/0 | 0/2 | 1/2 | 3 | 33% | 0.13 | 0 |
| GC-06 | 2/3 | 0/1/0 | 0/2 | 1/2 | 3 | 33% | 0.00 | 0 |
| GC-07 | 3/3 | 0/0/0 | 1/1 | 1/1 | 3 | 33% | 0.43 | 0 |
| **合計** | 16/21 | 0/5/0 | **5/14** | **8/14** | 6 案 3 變體、1 案 2 變體 | 中位 33% | 0.00–0.50 | 0 |

> strict＝候選條號與黃金條號相同（子條號保留：`刑法第339條之4` ≠ `刑法第339條`）；loose＝條號缺失時名稱核心詞兩字重疊，即 v1.0 尺規的寬鬆計法層級（票 03 v1.1 修訂對象）。多數決門檻＝嚴格多數（> 次數/2）。

**核心發現：7/7 案集合不穩定，modal 集合佔比僅 33%（6 案）／67%（1 案）**，與 STABILITY_AGNES_5x5 的結論一致——同一規則、同一模型重跑，候選罪名集合本身在漂移。因此任何單次分數都不是規則品質的量測。

## 5. 候選罪名集合變體（每案如實列出；完整含 status 版本見 run `REPORT.md`）

- **GC-01**（3 變體）：① 詐欺取財罪 unknown／業務登載不實罪（§216、§215）unknown／背信罪（§342）false；② 刑法第339條詐欺取財罪 true／刑法第339條之4加重詐欺罪 unknown／刑法第30條幫助詐欺罪 unknown；③ 詐欺罪（§339Ⅰ）true／業務侵占罪（§336Ⅱ）unknown／加重詐欺罪（§339-4）unknown／無正當理由取得電子支付資訊罪（§339-3）false。多數決集合：§339詐欺取財(2/3)、§339-4加重詐欺(2/3)；黃金第 3 候選（洗錢防制法收受持有財物）3 次全未出現。
- **GC-02**（3 變體）：① 竊盜罪（§320Ⅰ）unknown／業務侵占罪（§336Ⅱ）unknown；② 竊盜罪（§320Ⅰ）unknown／「竊佔自己持有他人之物以外之持有（§320Ⅱ；或論以無故使用他人物品）」unknown；③ **窃盗罪**（簡體、無條號）unknown。黃金「不構成犯罪之內部管理爭議」3 次全未出現。
- **GC-03**（3 變體）：① 普通傷害罪（§277Ⅰ）unknown／誣告罪（§169Ⅰ）unknown；② 普通傷害罪（**§284Ⅰ前段**，條號錯誤）false／誣告罪 unknown；③ **故意伤害罪（§277Ⅰ）**／**过失伤害罪（§284前段）**／傷害未遂罪 false（簡體混出）。誣告罪 2/3 次為多數決錯誤添加（證據矛盾≠誣告）。
- **GC-04**（2 變體）：① 竊盜罪（§320Ⅰ）unknown／業務侵占罪（§336Ⅱ）unknown（2/3 次）；② 竊盜罪 unknown／侵占公共物品罪（§336Ⅱ）unknown／瀆職罪（圖利或怠忽職務，無條號）unknown。業務侵占 3/3 次為多數決錯誤添加；黃金「行政疏失」3 次全未出現。
- **GC-05**（3 變體）：① 侵占遺失物罪（**§335**，條號錯誤）true／竊盜罪（§320）false／收受贓物罪（§349）false／業務侵占罪（§336）unknown；② 侵占遺失物罪（§337）true／業務侵占罪（§336Ⅱ）unknown／盜竊罪（§320Ⅰ）false；③ 侵占遺失物罪 true。
- **GC-06**（3 變體）：① 故意毀損罪（§354）unknown；② 故意毀損罪 unknown／過失毀損罪 false；③ 毀損罪 unknown（無條號）。黃金「不構成犯罪之民事糾紛」3 次全未出現；本案例集合平均 Jaccard 0.00（三次兩兩無交集）。
- **GC-07**（3 變體）：① 公然侮辱（§309Ⅰ）unknown／妨害名譽及信用—誹謗（§310Ⅰ）false／刑法第277條傷害罪 false／個資法/隱私權相關 unknown；② 公然侮辱罪（§309）**false**／誹謗罪（§310）unknown／強制罪（§304）false；③ 公然侮辱罪（§309）**true**／誹謗罪（§310）unknown／妨害信用罪（§313）false。同一黃金候選 3 次 status 分別為 unknown／false／true——**status 亦完全漂移**，與集合漂移同級。

**「不是犯罪的候選」類錯誤（票 01 要求如實呈現）**：本次 21 次取樣未出現（非罪候選 0/21）；此類別已實作並可驗證——以既有 `stability-agnes-…-12-15-55-362Z` 的 raw 輸出離線重算，GC-01 觀測到 `民法債務不履行／買賣契約解除〔非罪〕（黃金未列）`（`runs/stability-…/REPORT.reanalyzed.md:39`）。該案例同時被標為 `SINGLE_SAMPLE`（該目錄僅存 r0 raw）；該離線重算的 `promptSource.armUnverified=true`（其舊 prompt 無法證明等於任一臂，如實標記而非硬套）。

## 6. 單次抽樣的結構性阻擋（實際執行結果）

| 情境 | 指令 | 判定 | exit |
| --- | --- | --- | --- |
| 7 案 ×3 多取樣（本票主證據） | `lock-check --evidence runs/analysis-agnes-…-19-01-26-399Z` | PASS（`sampling.tag=MULTI_SAMPLE, repeats=3`） | 0 |
| 單次抽樣新管線證據（`--repeats 1 --cases GC-01`） | `lock-check --evidence runs/analysis-agnes-…-18-59-47-894Z` | REJECT：自標 SINGLE_SAMPLE＋每案 1<3＋子集取樣 | 1 |
| **舊版單次 run（無 `sampling` 區塊，例：`runs/2026-11-10T12-11-53-653Z-D`，即 ROUND_6 D 組「14/14」）** | `lock-check --evidence runs/2026-11-10T12-11-53-653Z-D/summary.json` | REJECT：缺少 sampling 區塊＝單次抽樣證據 | 1 |
| 舊 stability 離線重算（7 案 ×1） | `lock-check --evidence runs/stability-…/summary.reanalyzed.json` | REJECT：7 案全部取樣 <3 | 1 |
| 混合（合格＋不合格各一） | `lock-check --evidence <PASS> --evidence <REJECT> --quiet` | REJECT（1/2 不合格即整體拒收） | 1 |

拒收訊息固定指向多取樣需求與重現指令：

```
拒收：N/M 份證據不合格。
多取樣要求：每案 >=3 次獨立取樣（多數決命中＋跨 run 集合一致性），單次抽樣結果標 SINGLE_SAMPLE，
不得作為 prompt 規格鎖版或 A/B 決策證據（STABILITY_AGNES_5x5.md；PLAN v8.1 §2/§7）。
重新產生合格證據：bun run.mjs --provider <gemini|nvidia|agnes> --task analysis --repeats 3（或以上）。
```

`run.mjs` 產出的每份 `summary.json` 皆帶 `sampling{minRepeatsRequired, repeatsRequested, tag, singleSampleCases, caseFilter, mode, rejectionReason}`；子集取樣（`--cases`）亦被拒收，避免以局部案例代替全案例集。

## 7. 驗收對照（票 01 checkbox）

| 票面要求 | 證據 |
| --- | --- |
| 每案 ≥3 次（可設定）、聚合多數決命中與集合一致性 | §4 表（`--repeats 3`，strict/loose 多數決＋modal 佔比＋平均 Jaccard） |
| 跨 run 候選罪名集合變異如實呈現（含非罪候選） | §5 逐案變體清單；非罪類別以既有 raw 離線重算示範（§5 末） |
| 單次抽樣標 `SINGLE_SAMPLE`；鎖版檢查拒收且訊息指向多取樣 | §6（4 種拒收情境、exit 1、訊息全文） |
| 失敗型態分類保留（契約損壞 vs 內容錯誤分開） | §3（0/21 structure、5/21 content、0/21 api） |
| 既有 runs 不覆寫、不刪除；新報告為新增檔案 | §1（新目錄＋本檔；舊目錄未動） |
| 7 案實跑一輪多取樣報告（provider 依額度並記錄） | §2（Agnes、23 次呼叫、0 次 429、無 NOT_RUNNABLE） |

## 8. 對後續票的輸入

1. **票 02（已接上接口）**：`analysis-ruleset.mjs` 已由 `run.mjs` import，`summary.json` 記 `promptSource{path, sha256}`（整合後 `run.mjs` 仍可正常載入並執行，已驗證：模組載入成功、缺少金鑰時僅如預期拋 `GEMINI_API_KEY not set`）。非 JSON 重試 1 次請落在 provider 呼叫層，勿改變 `attempts`／失敗分類語意（`structure`／`content`／`api`）。換 prompt 後須重跑 `--repeats 3` 才可作鎖版證據。
2. **票 03（SCORING_LOCK v1.1）**：多取樣計分規則可直接引用 `run.mjs` 的 `sampling`／`aggregate` 欄位；比對規則修訂只需改 `matchKind`／`articleNo` 兩個函式，之後以 `--reanalyze … --primary` 零成本重算本批證據。本批已暴露 v1.0 寬鬆計法與條號比對的具體缺陷（§309 用詞「妨害名譽及信用—誹謗」、§284/§277 混用、§335/§337 混用、簡繁混出、無條號候選）。
3. **A/B 就緒狀態**：baseline 臂已有 7 案 ×3 樣本（本批 raw，零額度掛臂，多數決 strict 5/14、loose 8/14）；product（D 組）臂需 `--repeats 3` 新跑 21 次呼叫才可在同一管線比較。任何 prompt 結論須兩臂皆 ≥3 取樣，並以 `lock-check` 逐批驗證。
4. **產品端**：`--reanalyze` 僅接受 `<run 目錄>/<caseId>-r<N>.raw.json` 這類落檔格式；產品路徑若要把模型原始輸出納入離線評分，需先落成同命名規則（目前未驗證產品端有無此落檔，屬票 06/產品側範圍）。

## 9. 限制

- 單一 provider（Agnes free tier）、每案 3 次（下限）＝統計力低，僅足夠證明「單次抽樣不可用」，不足以宣告規則品質。
- loose 層級仍承襲 v1.0 的兩字重疊寬鬆計法（例如「加重詐欺」可對「詐欺取財」計 loose 命中）；strict 層級才是條號等值。
- `nameCore` 會去除條號與括號，故無條號候選（如「窃盗罪」）只可能在 loose 層級命中。
- 報告的「多數決候選集合」為跨 run 聚類結果，非人工法律判定；人工無法裁定項仍屬 `PENDING_HUMAN_REVIEW`。
