# 引用正規化規格（Citation Normalizer）v0.1

- 狀態：**草稿／規格**。尚未實作，未改動產品程式碼。
- 日期：2026-11-18
- 目的：把「人寫的引用」與「判決書裡的引用」轉成可精確比對的結構化物件，讓「不得虛構條號」從 prompt 規則變成可測試的機制。
- 概念參考：`ksliao0314/judicial-search-tool`（MIT）之 `src/pipeline/citation_normalizer.py`、`src/data/law_abbreviations.json`。**本規格為 judicial3 自行設計，不直接移植其程式碼**；若日後移植，須保留 MIT 授權聲明並註記來源。

## 1. 非目標

1. 不做語意比對（「第 184 條」與「侵權行為」不會互相匹配）。
2. 不猜複合引用（`第12、179條`、`同法第179條`、`前條`）。
3. 不判斷引用是否被法院採用（那是 `section_role` 與 claim 綁定的工作）。
4. 不內建法規全文；法名對照表為外部可更新資料檔。

## 2. 輸出物件

```
CitationKey
  lawId           規範化法名（例：勞動基準法）
  lawRaw          原始法名（例：勞基法）
  article         條（整數）
  articleSub      條之N（整數或 null，例：第120條之1 → 1）
  paragraph       項（整數或 null）
  subparagraph    款（整數或 null）
  item            目（整數或 null）
  resolution      EXACT | UNRESOLVED
  unresolvedReason  當 resolution=UNRESOLVED 時的理由碼
```

`resolution=UNRESOLVED` 的引用**不得**進入比對集合，且輸出時標 `[待核]`。

## 3. 正規化管線（依序）

1. **字元正規化**：全形數字→半形、全形標點→半形、去除多餘空白、統一「之」與「-」的等價性。
2. **法名正規化**：以外部 `law_abbreviations.json`（簡稱→全名）比對；表中無此簡稱時保留原字串並記 `lawRaw`，不臆測。
3. **條號解析**：支援下列變體，全部收斂為同一個 `(article)`。
4. **項／款／目**：抽出 `第N項`、`第N款`、`第N目`；未寫者為 `null`（**不是 1**）。
5. **複合引用偵測**：遇到 `、`、`及`、`至`、`同法`、`前條`、`準用` 等，回 `UNRESOLVED` 並記理由碼，交由人工或後續抽取器處理。

## 4. 條號變體（同一條的全部寫法都要收斂）

| 寫法 | 解析結果 |
|---|---|
| `民法第184條` | lawId=民法, article=184 |
| `民法184` | 同上 |
| `民法第一百八十四條` | 同上（中文數字） |
| `民法第１８４條` | 同上（全形數字） |
| `民法第184條之1` / `184-1` / `184之1條` | article=184, articleSub=1 |
| `民法第184條第1項` / `第一項` / `1項` | article=184, paragraph=1 |
| `勞基法179.1` | lawRaw=勞基法, article=179, paragraph=1 |
| `民法第184條第2項後段` | article=184, paragraph=2；「後段」不解析，記 `unresolvedReason=TAIL_POSITION` 僅供顯示 |

中文數字規則（與一般直覺不同，需照做）：

- `十` → 10、`十二` → 12、`一百二十` → 120、`三百二十一` → 321。
- **`十二` 不寫成 `一十二`**（輸出時 n<20 省略前導「一」）。
- `一千〇一` → 1001；`〇`／`○`／`零` 都視為 0。
- 超出 5 位數或含非法字元 → `UNRESOLVED（BAD_NUMBER）`，不得丟例外中斷整批。

## 5. 比對規則：tuple equality，不用字串包含

命中條件：`lawId` 相同 **且** `article` 相同 **且**（若有指定）`paragraph`、`subparagraph`、`item` 相同。

**不得使用 `text.Contains("第7條")`**，原因（實測反例）：

| 判決原文 | 字串包含法 | 正確結果 |
|---|---|---|
| `本件與毒品危害防制條例第7條無關` | ❌ 誤判為「引用了第7條」 | 未引用 |
| `尚難逕以刑法第339條相繩` | ❌ 誤判為「成立第339條」 | 未成立，僅提及 |
| `公訴意旨認涉犯刑法第320條、第321條` | ❌ 只抓到第一條 | 兩條都要（複合引用 → `UNRESOLVED`，交抽取器） |

即「有提到」不等於「有引用」。`section_role` 與否定語境由抽取器處理，Normalizer 只保證**不把它們算成命中**。

## 6. 失敗模式（fail closed）

| 情況 | 行為 |
|---|---|
| 法名不在對照表 | `UNRESOLVED(LawNotInTable)`，保留 `lawRaw`，輸出標 `[待核]` |
| 數字無法解析 | `UNRESOLVED(BadNumber)` |
| 複合／相對引用 | `UNRESOLVED(CompoundReference)` |
| 只有「本法」「同法」 | `UNRESOLVED(RelativeReference)` |
| 批次中單筆失敗 | 該筆 UNRESOLVED，其餘照常；**不得整批中止** |

## 7. 測試向量（實作時直接變成 fixture）

```json
[
  { "in": "民法第184條",              "out": { "lawId": "民法", "article": 184, "resolution": "EXACT" } },
  { "in": "民法第一百八十四條",        "out": { "lawId": "民法", "article": 184, "resolution": "EXACT" } },
  { "in": "民法第１８４條",            "out": { "lawId": "民法", "article": 184, "resolution": "EXACT" } },
  { "in": "民法第184條第1項",          "out": { "lawId": "民法", "article": 184, "paragraph": 1, "resolution": "EXACT" } },
  { "in": "民法第184條第一項",         "out": { "lawId": "民法", "article": 184, "paragraph": 1, "resolution": "EXACT" } },
  { "in": "刑法第184條之1",            "out": { "lawId": "刑法", "article": 184, "articleSub": 1, "resolution": "EXACT" } },
  { "in": "勞基法179.1",               "out": { "lawId": "勞動基準法", "article": 179, "paragraph": 1, "resolution": "EXACT" } },
  { "in": "民法第三百二十一條",         "out": { "lawId": "民法", "article": 321, "resolution": "EXACT" } },
  { "in": "第12、179條",               "out": { "resolution": "UNRESOLVED", "unresolvedReason": "CompoundReference" } },
  { "in": "同法第179條",               "out": { "resolution": "UNRESOLVED", "unresolvedReason": "RelativeReference" } },
  { "in": "某辦法第99999條",           "out": { "resolution": "UNRESOLVED", "unresolvedReason": "BadNumber" } },
  { "in": "本件與毒品危害防制條例第7條無關", "out": { "citationFound": false } }
]
```

最後一列是**否定句**：Normalizer 不負責語境，但比對層若要支援「引用偵測」，必須驗證：`第7條` 命中的 citation 不得計入「已引用」集合，除非所在 `section_role` 為法院理由且語境非否定。

## 8. 與 evaluation/ 的接法

1. 上述 fixture 存為 `evaluation/fixtures/citation_normalizer.json`（新檔）。
2. 每列一個測試案例；`UNRESOLVED` 也是**通過**（重點是不猜）。
3. 回歸門檻：所有 `EXACT` 列必須完全相等；不允許「差不多」。
4. 之後接 `citation_extractor`（判決書端）時，同一份 fixture 加上「判決書段落 → 抽取結果」對照，避免兩邊規則漂移。

## 9. 未決事項

1. 法名對照表初版要放幾個？（建議先 20 個核心：刑法、刑事訴訟法、民法、民事訴訟法、行政程序法、毒品危害防制條例、槍砲彈藥刀械管制條例、貪污治罪條例、組織犯罪防制條例、洗錢防制法、詐欺犯罪危害防制條例、個人資料保護法、勞動基準法、道路交通管理處罰條例、社會秩序維護法、家庭暴力防治法、性侵害犯罪防治法、兒童及少年福利與權益保障法、國家賠償法、憲法。）
2. 「條之N」上限？（法規實務少見 >5，上限定 20，超過視為 `BadNumber`。）
3. `勞基法179.1` 這種「小數點」寫法是否只在查詢端支援、抽取端不支援？建議是：查詢端寬鬆、抽取端嚴格。
